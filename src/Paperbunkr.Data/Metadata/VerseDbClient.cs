using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed class VerseDbClient
{
    public const string ApiBase = "https://versedb.com/api/v1/";
    public const string CredentialProvider = "VerseDB";
    public const int MaxSendAttempts = 2;

    private readonly HttpClient _httpClient;
    private readonly string _token;
    private static readonly ConcurrentDictionary<string, CachedVerseDbResponse> Cache = new(StringComparer.Ordinal);
    private sealed record CachedVerseDbResponse(JsonObject? Body, VerseDbResponseCacheMetadata CacheMetadata);

    public VerseDbClient(HttpClient httpClient, string token)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _token = SanitizeToken(token);
        if (_token.Length == 0)
        {
            throw new ArgumentException("A VerseDB token is required.", nameof(token));
        }
    }

    public static VerseDbClient? FromContext(PaperbunkrDbContext context) =>
        CredentialStore.Get(context, CredentialProvider, CredentialKind.ApiToken) is { Length: > 0 } token
            ? new VerseDbClient(VerseDbHttpClient.Shared, token)
            : null;

    public async Task<JsonObject?> GetAsync(string relativePath, CancellationToken cancellationToken = default) =>
        (await GetResponseAsync(relativePath, cancellationToken).ConfigureAwait(false)).Body;

    public Task<VerseDbResponse> GetResponseAsync(string relativePath, CancellationToken cancellationToken = default) =>
        SendGetAsync(relativePath, cancellationToken);

    public Task<JsonObject?> SearchSeriesAsync(string query, CancellationToken cancellationToken = default) =>
        SearchSeriesAsync(query, page: 1, limit: 20, cancellationToken: cancellationToken);

    public Task<JsonObject?> SearchSeriesAsync(string query, int page, int limit = 20, CancellationToken cancellationToken = default) =>
        GetAsync($"series?q={Uri.EscapeDataString(query.Trim())}&page={Math.Max(1, page)}&limit={Math.Clamp(limit, 1, 50)}", cancellationToken);

    public Task<JsonObject?> SearchSeriesIssuesAsync(int seriesId, string? query = null, int page = 1, int limit = 50, CancellationToken cancellationToken = default)
    {
        string search = string.IsNullOrWhiteSpace(query) ? string.Empty : $"&q={Uri.EscapeDataString(query.Trim())}";
        return GetAsync($"series/{seriesId}/issues?page={Math.Max(1, page)}&limit={Math.Clamp(limit, 1, 100)}&sort=issue_number&direction=asc{search}", cancellationToken);
    }

    public Task<JsonObject?> SearchIssuesAsync(string query, int? seriesId = null, int page = 1, int limit = 50, CancellationToken cancellationToken = default)
    {
        string search = string.IsNullOrWhiteSpace(query) ? string.Empty : $"q={Uri.EscapeDataString(query.Trim())}&";
        string series = seriesId is > 0 ? $"series_id={seriesId.Value}&" : string.Empty;
        return GetAsync($"issues?{search}{series}page={Math.Max(1, page)}&limit={Math.Clamp(limit, 1, 100)}&include=series", cancellationToken);
    }

    public Task<JsonObject?> GetSeriesAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync($"series/{EscapeId(id)}", cancellationToken);

    public Task<JsonObject?> GetIssueAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync($"issues/{EscapeId(id)}", cancellationToken);

    public Task<JsonObject?> SearchCharactersAsync(string query, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(query)
            ? Task.FromResult<JsonObject?>(null)
            : GetAsync($"characters?q={Uri.EscapeDataString(query.Trim())}&page=1&limit=20", cancellationToken);

    public Task<JsonObject?> GetCharacterAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync($"characters/{EscapeId(id)}", cancellationToken);

    public Task<JsonObject?> SearchEntitiesAsync(ComicMetadataEntityKind kind, string query, int page = 1,
        int limit = 20, CancellationToken cancellationToken = default)
    {
        string? collection = CollectionFor(kind);
        if (collection is null || string.IsNullOrWhiteSpace(query)) return Task.FromResult<JsonObject?>(null);
        return GetAsync($"{collection}?q={Uri.EscapeDataString(query.Trim())}&page={Math.Max(1, page)}&limit={Math.Clamp(limit, 1, 50)}", cancellationToken);
    }

    public Task<VerseDbResponse> GetEntityResponseAsync(ComicMetadataEntityKind kind, string id,
        CancellationToken cancellationToken = default)
    {
        string? collection = CollectionFor(kind);
        return collection is null
            ? Task.FromResult(new VerseDbResponse(null, EmptyMetadata()))
            : GetResponseAsync($"{collection}/{EscapeId(id)}", cancellationToken);
    }

    public Task<VerseDbResponse> GetRelatedResponseAsync(ComicMetadataEntityKind kind, string externalId,
        EntityRelationKind relation, int page = 1, int limit = 50, CancellationToken cancellationToken = default)
    {
        string id = EscapeId(externalId);
        int safePage = Math.Max(1, page);
        int safeLimit = Math.Clamp(limit, 1, 50);
        string? path = (kind, relation) switch
        {
            (ComicMetadataEntityKind.Character, EntityRelationKind.Teams) => $"characters/{id}/teams",
            (ComicMetadataEntityKind.Team, EntityRelationKind.Characters) => $"teams/{id}/characters",
            (ComicMetadataEntityKind.Team, EntityRelationKind.Series) => $"teams/{id}/series",
            (ComicMetadataEntityKind.Creator, EntityRelationKind.Credits) => $"creators/{id}/issues",
            (ComicMetadataEntityKind.Creator, EntityRelationKind.Series) => $"creators/{id}/series",
            (ComicMetadataEntityKind.Publisher, EntityRelationKind.Series) => $"series?publisher_id={id}",
            (ComicMetadataEntityKind.Publisher, EntityRelationKind.Characters) => $"publishers/{id}/characters",
            _ => null,
        };
        return path is null
            ? Task.FromResult(new VerseDbResponse(null, EmptyMetadata()))
            : GetResponseAsync($"{path}{(path.Contains('?') ? '&' : '?')}page={safePage}&limit={safeLimit}", cancellationToken);
    }

    public Task<JsonObject?> SearchStoryArcsAsync(string query, CancellationToken cancellationToken = default) =>
        GetAsync($"story-arcs?q={Uri.EscapeDataString(query)}&limit=20", cancellationToken);

    public Task<JsonObject?> GetStoryArcAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync($"story-arcs/{EscapeId(id)}", cancellationToken);

    public async Task<VerseDbLookupResponse> LookupUpcAsync(string upc, CancellationToken cancellationToken = default) =>
        await LookupAsync($"lookup/upc/{EscapeId(upc)}", cancellationToken).ConfigureAwait(false);

    public async Task<VerseDbLookupResponse> LookupIsbnAsync(string isbn, CancellationToken cancellationToken = default) =>
        await LookupAsync($"lookup/isbn/{EscapeId(isbn)}", cancellationToken).ConfigureAwait(false);

    public Task<JsonObject?> SearchListsAsync(string query, int page = 1, CancellationToken cancellationToken = default) =>
        GetAsync($"lists?q={Uri.EscapeDataString(query)}&page={Math.Max(1, page)}&limit=100", cancellationToken);

    public Task<JsonObject?> GetListAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync($"lists/{EscapeId(id)}", cancellationToken);

    private async Task<VerseDbResponse> SendGetAsync(string relativePath, CancellationToken cancellationToken)
    {
        var uri = new Uri(new Uri(ApiBase, UriKind.Absolute), relativePath.TrimStart('/'));
        string cacheKey = CacheKey(uri);
        Cache.TryGetValue(cacheKey, out var cached);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (cached?.CacheMetadata.FreshUntil is { } freshUntil && freshUntil > now)
        {
            return new VerseDbResponse(cached.Body?.DeepClone() as JsonObject, cached.CacheMetadata);
        }

        HttpResponseMessage response;
        for (int attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (cached?.CacheMetadata.ETag is { Length: > 0 } etag)
            {
                request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(etag));
            }

            try
            {
                response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                break;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new VerseDbApiException("VerseDB did not respond before the request timed out.");
            }
            catch (HttpRequestException ex)
            {
                if (attempt >= MaxSendAttempts)
                {
                    throw new VerseDbApiException("VerseDB could not be reached.", innerException: ex);
                }
            }
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotModified && cached is not null)
            {
                VerseDbResponseCacheMetadata cacheMetadata = MergeNotModifiedMetadata(cached.CacheMetadata, response, DateTimeOffset.UtcNow);
                if (cacheMetadata.NoStore)
                {
                    Cache.TryRemove(cacheKey, out _);
                }
                else
                {
                    Cache[cacheKey] = cached with { CacheMetadata = cacheMetadata };
                    TrimCache();
                }

                return new VerseDbResponse(cached.Body?.DeepClone() as JsonObject, cacheMetadata);
            }

            JsonObject? body = await ReadObjectAsync(response, cancellationToken).ConfigureAwait(false);
            VerseDbResponseCacheMetadata metadata = CreateCacheMetadata(response, DateTimeOffset.UtcNow);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                Cache.TryRemove(cacheKey, out _);
                return new VerseDbResponse(null, metadata);
            }

            if (!response.IsSuccessStatusCode)
            {
                TimeSpan? retryAfter = response.Headers.RetryAfter?.Delta;
                throw new VerseDbApiException(ToUserMessage(response.StatusCode, retryAfter), response.StatusCode, retryAfter, body);
            }

            if (metadata.NoStore)
            {
                Cache.TryRemove(cacheKey, out _);
            }
            else if (CanRetain(response))
            {
                Cache[cacheKey] = new CachedVerseDbResponse(body?.DeepClone() as JsonObject, metadata);
                TrimCache();
            }

            return new VerseDbResponse(body, metadata);
        }
    }

    private string CacheKey(Uri uri)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(_token));
        return Convert.ToHexString(hash.AsSpan(0, 8)) + ":" + uri.AbsoluteUri;
    }

    private static string? CollectionFor(ComicMetadataEntityKind kind) => kind switch
    {
        ComicMetadataEntityKind.Character => "characters",
        ComicMetadataEntityKind.Team => "teams",
        ComicMetadataEntityKind.Creator => "creators",
        ComicMetadataEntityKind.Publisher => "publishers",
        _ => null,
    };

    private static VerseDbResponseCacheMetadata EmptyMetadata() => new(
        0, null, null, null, null, null, null, DateTimeOffset.UtcNow, null, false, false, false);

    private static bool CanRetain(HttpResponseMessage response) =>
        response.Headers.CacheControl?.NoStore != true
        && (response.Headers.CacheControl?.Public == true
            || response.Headers.CacheControl?.MaxAge is not null
            || response.Headers.ETag is not null
            || response.Content.Headers.Expires is not null
            || response.Headers.CacheControl?.NoCache == true);

    private static VerseDbResponseCacheMetadata CreateCacheMetadata(HttpResponseMessage response, DateTimeOffset fetchedAt)
    {
        response.Headers.TryGetValues("Cache-Control", out var cacheControlValues);
        string? cacheControl = cacheControlValues is null ? null : string.Join(", ", cacheControlValues);
        TimeSpan? age = response.Headers.Age;
        TimeSpan? maxAge = response.Headers.CacheControl?.MaxAge;
        DateTimeOffset? expires = response.Content.Headers.Expires;
        DateTimeOffset? freshUntil = FreshUntil(response.Headers.CacheControl, expires, age, response.Headers.Date, fetchedAt);

        return new VerseDbResponseCacheMetadata(
            (int)response.StatusCode,
            response.Headers.ETag?.ToString(),
            cacheControl,
            response.Headers.Date,
            expires,
            age,
            maxAge,
            fetchedAt,
            freshUntil,
            response.Headers.CacheControl?.NoStore == true,
            response.Headers.CacheControl?.NoCache == true,
            response.Headers.CacheControl?.MustRevalidate == true);
    }

    private static VerseDbResponseCacheMetadata MergeNotModifiedMetadata(
        VerseDbResponseCacheMetadata cached, HttpResponseMessage response, DateTimeOffset fetchedAt)
    {
        VerseDbResponseCacheMetadata current = CreateCacheMetadata(response, fetchedAt);
        bool hasCacheControl = response.Headers.CacheControl is not null;
        string? cacheControl = hasCacheControl ? current.CacheControl : cached.CacheControl;
        TimeSpan? maxAge = hasCacheControl ? current.MaxAge : cached.MaxAge;
        TimeSpan? age = current.Age ?? TimeSpan.Zero;
        DateTimeOffset? expires = current.ExpiresAt ?? cached.ExpiresAt;
        bool noStore = hasCacheControl ? current.NoStore : cached.NoStore;
        bool noCache = hasCacheControl ? current.NoCache : cached.NoCache;
        bool mustRevalidate = hasCacheControl ? current.MustRevalidate : cached.MustRevalidate;
        DateTimeOffset? responseDate = current.Date ?? cached.Date;
        DateTimeOffset? freshUntil = FreshUntil(response.Headers.CacheControl ?? ParseCacheControl(cacheControl), expires, age, responseDate, fetchedAt);

        return new VerseDbResponseCacheMetadata(
            (int)response.StatusCode,
            current.ETag ?? cached.ETag,
            cacheControl,
            current.Date ?? cached.Date,
            expires,
            age,
            maxAge,
            fetchedAt,
            noStore || noCache ? fetchedAt : freshUntil,
            noStore,
            noCache,
            mustRevalidate);
    }

    private static CacheControlHeaderValue? ParseCacheControl(string? value) =>
        CacheControlHeaderValue.TryParse(value, out var parsed) ? parsed : null;

    private static DateTimeOffset? FreshUntil(
        CacheControlHeaderValue? cacheControl,
        DateTimeOffset? expires,
        TimeSpan? age,
        DateTimeOffset? responseDate,
        DateTimeOffset now)
    {
        if (cacheControl?.NoStore == true || cacheControl?.NoCache == true)
        {
            return now;
        }

        TimeSpan apparentAge = responseDate is { } date && now > date ? now - date : TimeSpan.Zero;
        TimeSpan elapsed = age is { } ageValue && ageValue > apparentAge ? ageValue : apparentAge;
        if (cacheControl?.MaxAge is { } maxAge)
        {
            double seconds = Math.Max(0, maxAge.TotalSeconds - elapsed.TotalSeconds);
            return now.AddSeconds(Math.Min(seconds, 315360000));
        }

        if (expires is { } expiration)
        {
            return expiration - elapsed;
        }

        return null;
    }

    private static void TrimCache()
    {
        if (Cache.Count <= 256) return;
        foreach (string key in Cache.Where(entry => entry.Value.CacheMetadata.FreshUntil is not { } freshUntil || freshUntil <= DateTimeOffset.UtcNow)
            .Select(entry => entry.Key).Take(Cache.Count - 192))
            Cache.TryRemove(key, out _);
    }

    private async Task<VerseDbLookupResponse> LookupAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            JsonObject? body = await GetAsync(path, cancellationToken).ConfigureAwait(false);
            return body is null
                ? new VerseDbLookupResponse(VerseDbLookupStatus.NotFound, null)
                : new VerseDbLookupResponse(VerseDbLookupStatus.Matched, body);
        }
        catch (VerseDbApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            return new VerseDbLookupResponse(VerseDbLookupStatus.MultipleMatches, ex.ResponseBody);
        }
    }

    private static async Task<JsonObject?> ReadObjectAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength == 0)
        {
            return null;
        }

        try
        {
            return await System.Text.Json.JsonSerializer.DeserializeAsync<JsonObject>(
                await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false),
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new VerseDbApiException("VerseDB returned an unreadable response.", response.StatusCode, innerException: ex);
        }
    }

    private static string ToUserMessage(HttpStatusCode statusCode, TimeSpan? retryAfter) => statusCode switch
    {
        HttpStatusCode.Unauthorized => "VerseDB rejected the saved token. Check or replace it in Preferences → Connections.",
        HttpStatusCode.Forbidden => "The VerseDB token is missing a required ability. Enable read:public and, for barcode lookup, lookup:barcode.",
        HttpStatusCode.Conflict => "VerseDB found more than one possible barcode match.",
        (HttpStatusCode)429 => retryAfter is { } delay
            ? $"VerseDB rate limit reached. Try again in {Math.Ceiling(delay.TotalSeconds):0} seconds."
            : "VerseDB rate limit reached. Try again later.",
        >= HttpStatusCode.InternalServerError => "VerseDB is temporarily unavailable. Try again later.",
        _ => $"VerseDB request failed ({(int)statusCode}).",
    };

    private static string SanitizeToken(string token)
    {
        var value = token.Trim();
        return value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? value[7..].Trim() : value;
    }

    private static string EscapeId(string value) => Uri.EscapeDataString(value.Trim());
}

public enum VerseDbLookupStatus { Matched, MultipleMatches, NotFound }

public sealed record VerseDbLookupResponse(VerseDbLookupStatus Status, JsonObject? Body);

public sealed record VerseDbResponse(JsonObject? Body, VerseDbResponseCacheMetadata CacheMetadata);

public sealed record VerseDbResponseCacheMetadata(
    int StatusCode,
    string? ETag,
    string? CacheControl,
    DateTimeOffset? Date,
    DateTimeOffset? ExpiresAt,
    TimeSpan? Age,
    TimeSpan? MaxAge,
    DateTimeOffset FetchedAt,
    DateTimeOffset? FreshUntil,
    bool NoStore,
    bool NoCache,
    bool MustRevalidate);

public sealed class VerseDbApiException : Exception
{
    public VerseDbApiException(string message, HttpStatusCode? statusCode = null, TimeSpan? retryAfter = null,
        JsonObject? responseBody = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        RetryAfter = retryAfter;
        ResponseBody = responseBody;
    }

    public HttpStatusCode? StatusCode { get; }
    public TimeSpan? RetryAfter { get; }
    public JsonObject? ResponseBody { get; }
}
