using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tracking.Adapters;

public sealed class KitsuTrackerAdapter : ITrackerSearchProvider, ITrackerAdapter, ITrackerDetailedPush
{
    private const string GraphQlEndpoint = "https://kitsu.app/api/graphql";
    private const string LoginEndpoint = "https://kitsu.app/api/oauth/token";

    private const string ClientId = "dd031b32d2f56c990b1425efe6c42ad847e7fe3ab46bf1299f05ecd856bdb7dd";
    private const string ClientSecret = "54d7307928f63414defd96399fc31ba847961ceaecef3a5fd93144e960c0e151";

    private readonly HttpClient _httpClient;
    private readonly string? _accessToken;

    public KitsuTrackerAdapter(HttpClient httpClient, string? accessToken)
    {
        _httpClient = httpClient;
        _accessToken = accessToken;
    }

    public TrackingService Service => TrackingService.Kitsu;

    public async Task<bool> CompleteConnectAsync(PaperbunkrDbContext context, string username, string password, CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = username,
            ["password"] = password,
            ["client_id"] = ClientId,
            ["client_secret"] = ClientSecret,
        };

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(LoginEndpoint, new FormUrlEncodedContent(form), cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return false;
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            KitsuOAuthResponse? token;
            try
            {
                token = await response.Content.ReadFromJsonAsync<KitsuOAuthResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return false;
            }

            if (string.IsNullOrEmpty(token?.AccessToken))
            {
                return false;
            }

            CredentialStore.Set(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken, token.AccessToken);
            if (!string.IsNullOrEmpty(token.RefreshToken))
            {
                CredentialStore.Set(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthRefreshToken, token.RefreshToken);
            }

            return true;
        }
    }

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_accessToken) || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<MetadataSearchResult>();
        }

        const string searchQuery = """
            query Query($query: String!) {
              searchMangaByTitle(title: $query, first: 20) {
                nodes { id titles { preferred } slug }
              }
            }
            """;

        var envelope = await SendGraphQlAsync<KitsuSearchData>(searchQuery, new { query }, _accessToken, cancellationToken).ConfigureAwait(false);
        if (envelope is null || HasTransportErrors(envelope))
        {
            throw new MetadataProviderUnavailableException();
        }

        var nodes = envelope.Data?.SearchMangaByTitle?.Nodes ?? new List<KitsuMangaDto>();
        return nodes.Select(KitsuNormalizer.ToSearchResult).ToList();
    }

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token))
        {
            return (false, "Not connected - no access token saved.");
        }

        string status = KitsuStatusMapper.ToStatus(payload.Status);
        int progress = payload.ChapterProgress ?? 0;
        bool touchesScoreOrDate = payload.UpdateScore || payload.UpdateFinishDate;

        var existingEntry = await FindExistingLibraryEntryAsync(token, link.ExternalId, cancellationToken).ConfigureAwait(false);

        string? libraryEntryId = existingEntry?.Id;
        if (libraryEntryId is null)
        {
            var (created, createError) = await CreateLibraryEntryAsync(token, link.ExternalId, status, progress, cancellationToken).ConfigureAwait(false);
            if (!created)
            {
                return (false, createError);
            }

            if (!touchesScoreOrDate)
            {
                return (true, null);
            }

            var refetched = await FindExistingLibraryEntryAsync(token, link.ExternalId, cancellationToken).ConfigureAwait(false);
            libraryEntryId = refetched?.Id;
            if (libraryEntryId is null)
            {
                return (false, "Entry created, but score/finish date could not be saved. Retry the update.");
            }
        }

        int? rating = payload.Score is decimal localScore and > 0 ? Math.Clamp((int)Math.Round((double)localScore * 4), 2, 20) : null;
        string? finishedAt = payload.FinishDate?.ToString("yyyy-MM-dd");
        return await UpdateLibraryEntryAsync(token, libraryEntryId, status, progress, rating, payload.UpdateScore, finishedAt, payload.UpdateFinishDate, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var entry = await FindExistingLibraryEntryAsync(token, link.ExternalId, cancellationToken).ConfigureAwait(false);
        if (entry is null)
        {
            return null;
        }

        decimal? score = entry.Rating is long rating and > 0 ? rating / 4m : null;
        DateOnly? finishDate = DateOnly.TryParse(entry.FinishedAt, out var parsedDate) ? parsedDate : null;
        return new TrackerRemoteEntry(KitsuStatusMapper.FromStatus(entry.Status), (int?)entry.Progress, score, finishDate);
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token)) return TrackerOperationResult<TrackerRemoteEntry>.Permanent("Kitsu is not connected.");
        const string query = """
            query Query($id: ID!) {
              findMangaById(id: $id) { myLibraryEntry { id status progress rating finishedAt } }
            }
            """;
        var request = new HttpRequestMessage(HttpMethod.Post, GraphQlEndpoint)
        {
            Content = JsonContent.Create(new { query, variables = new { id = link.ExternalId } }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        HttpResponseMessage response;
        try { response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false); }
        catch (HttpRequestException ex) { return TrackerOperationClassifier.FromNetworkFailure<TrackerRemoteEntry>(ex); }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { return TrackerOperationClassifier.Timeout<TrackerRemoteEntry>(); }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return TrackerOperationClassifier.FromHttpFailure<TrackerRemoteEntry>(response, body);
            }
            KitsuGraphQlEnvelope<KitsuFindByIdData>? envelope;
            try { envelope = await response.Content.ReadFromJsonAsync<KitsuGraphQlEnvelope<KitsuFindByIdData>>(cancellationToken: cancellationToken).ConfigureAwait(false); }
            catch (JsonException) { return TrackerOperationResult<TrackerRemoteEntry>.Permanent("Kitsu returned an invalid lookup response."); }
            if (envelope is null || HasTransportErrors(envelope))
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("Kitsu rejected the tracker lookup.");
            var entry = envelope.Data?.FindMangaById?.MyLibraryEntry;
            if (entry is null) return TrackerOperationResult<TrackerRemoteEntry>.Missing();
            decimal? score = entry.Rating is long rating and > 0 ? rating / 4m : null;
            DateOnly? finishDate = DateOnly.TryParse(entry.FinishedAt, out var parsedDate) ? parsedDate : null;
            return TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(KitsuStatusMapper.FromStatus(entry.Status), (int?)entry.Progress, score, finishDate));
        }
    }

    private async Task<KitsuLibraryEntryRefDto?> FindExistingLibraryEntryAsync(string token, string mangaId, CancellationToken cancellationToken)
    {
        const string query = """
            query Query($id: ID!) {
              findMangaById(id: $id) {
                myLibraryEntry { id status progress rating finishedAt }
              }
            }
            """;

        var envelope = await SendGraphQlAsync<KitsuFindByIdData>(query, new { id = mangaId }, token, cancellationToken).ConfigureAwait(false);
        if (envelope is null || HasTransportErrors(envelope))
        {
            return null;
        }

        return envelope.Data?.FindMangaById?.MyLibraryEntry;
    }

    private async Task<(bool Success, string? ErrorDetail)> CreateLibraryEntryAsync(string token, string mangaId, string status, int progress, CancellationToken cancellationToken)
    {
        const string mutation = """
            mutation AddManga($media_id: ID!, $status: LibraryEntryStatusEnum!, $progress: Int!) {
              libraryEntry {
                create(input: { mediaId: $media_id, mediaType: MANGA, status: $status, progress: $progress, private: false }) {
                  errors { message }
                  libraryEntry { id }
                }
              }
            }
            """;

        var envelope = await SendGraphQlAsync<KitsuMutationData>(
            mutation, new { media_id = mangaId, status, progress }, token, cancellationToken).ConfigureAwait(false);

        return DetailedMutationResult(envelope, envelope?.Data?.LibraryEntry?.Create);
    }

    private async Task<(bool Success, string? ErrorDetail)> UpdateLibraryEntryAsync(string token, string libraryEntryId, string status, int progress, int? rating, bool includeRating, string? finishedAt, bool includeFinishedAt, CancellationToken cancellationToken)
    {
        const string mutation = """
            mutation UpdateManga($library_id: ID!, $status: LibraryEntryStatusEnum!, $progress: Int!, $rating: Int, $finishedAt: ISO8601DateTime) {
              libraryEntry {
                update(input: { id: $library_id, status: $status, progress: $progress, rating: $rating, finishedAt: $finishedAt }) {
                  errors { message }
                  libraryEntry { id }
                }
              }
            }
            """;

        var variables = new Dictionary<string, object?> { ["library_id"] = libraryEntryId, ["status"] = status, ["progress"] = progress };
        if (includeRating)
        {
            variables["rating"] = rating;
        }

        if (includeFinishedAt)
        {
            variables["finishedAt"] = finishedAt;
        }

        var envelope = await SendGraphQlAsync<KitsuMutationData>(mutation, variables, token, cancellationToken).ConfigureAwait(false);

        return DetailedMutationResult(envelope, envelope?.Data?.LibraryEntry?.Update);
    }

    private static (bool Success, string? ErrorDetail) DetailedMutationResult(KitsuGraphQlEnvelope<KitsuMutationData>? envelope, KitsuLibraryEntryMutationResult? result)
    {
        bool ok = MutationSucceeded(envelope, result);
        if (ok)
        {
            return (true, null);
        }

        string? detail = envelope?.Error?.Message
            ?? envelope?.Errors?.FirstOrDefault()?.Message
            ?? result?.Errors?.FirstOrDefault()?.Message
            ?? "Unknown error";
        return (false, detail);
    }

    private static bool MutationSucceeded(KitsuGraphQlEnvelope<KitsuMutationData>? envelope, KitsuLibraryEntryMutationResult? result)
    {
        if (envelope is null || HasTransportErrors(envelope))
        {
            return false;
        }

        return result is { Errors: null or { Count: 0 }, LibraryEntry.Id: not null };
    }

    private static bool HasTransportErrors<T>(KitsuGraphQlEnvelope<T> envelope) =>
        envelope.Error is not null || envelope.Errors is { Count: > 0 };

    private async Task<KitsuGraphQlEnvelope<T>?> SendGraphQlAsync<T>(string query, object variables, string token, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, GraphQlEndpoint)
        {
            Content = JsonContent.Create(new { query, variables }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            try
            {
                return await response.Content.ReadFromJsonAsync<KitsuGraphQlEnvelope<T>>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}

public static class KitsuStatusMapper
{
    public static string ToStatus(ReadingStatus status) => status switch
    {
        ReadingStatus.Reading => "CURRENT",
        ReadingStatus.Planned => "PLANNED",
        ReadingStatus.Completed => "COMPLETED",
        ReadingStatus.Paused => "ON_HOLD",
        ReadingStatus.Dropped => "DROPPED",
        ReadingStatus.ReReading => "CURRENT",
        _ => "PLANNED",
    };

    public static ReadingStatus FromStatus(string? status) => status switch
    {
        "CURRENT" => ReadingStatus.Reading,
        "PLANNED" => ReadingStatus.Planned,
        "COMPLETED" => ReadingStatus.Completed,
        "ON_HOLD" => ReadingStatus.Paused,
        "DROPPED" => ReadingStatus.Dropped,
        _ => ReadingStatus.Unknown,
    };
}

internal static class KitsuNormalizer
{
    public static MetadataSearchResult ToSearchResult(KitsuMangaDto dto) => new(
        dto.Id,
        dto.Titles?.Preferred ?? string.Empty,
        string.IsNullOrEmpty(dto.Slug) ? null : $"https://kitsu.app/manga/{dto.Slug}");
}

internal sealed class KitsuOAuthResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; set; }
}

internal sealed class KitsuGraphQlEnvelope<T>
{
    [JsonPropertyName("data")]
    public T? Data { get; set; }

    [JsonPropertyName("errors")]
    public List<KitsuGraphQlError>? Errors { get; set; }

    [JsonPropertyName("error")]
    public KitsuGraphQlError? Error { get; set; }
}

internal sealed class KitsuGraphQlError
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

internal sealed class KitsuSearchData
{
    [JsonPropertyName("searchMangaByTitle")]
    public KitsuSearchNodes? SearchMangaByTitle { get; set; }
}

internal sealed class KitsuSearchNodes
{
    [JsonPropertyName("nodes")]
    public List<KitsuMangaDto>? Nodes { get; set; }
}

internal sealed class KitsuMangaDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("titles")]
    public KitsuTitlesDto? Titles { get; set; }

    [JsonPropertyName("slug")]
    public string? Slug { get; set; }
}

internal sealed class KitsuTitlesDto
{
    [JsonPropertyName("preferred")]
    public string? Preferred { get; set; }
}

internal sealed class KitsuFindByIdData
{
    [JsonPropertyName("findMangaById")]
    public KitsuMangaWithEntryDto? FindMangaById { get; set; }
}

internal sealed class KitsuMangaWithEntryDto
{
    [JsonPropertyName("myLibraryEntry")]
    public KitsuLibraryEntryRefDto? MyLibraryEntry { get; set; }
}

internal sealed class KitsuLibraryEntryRefDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("progress")]
    public long? Progress { get; set; }

    [JsonPropertyName("rating")]
    public long? Rating { get; set; }

    [JsonPropertyName("finishedAt")]
    public string? FinishedAt { get; set; }
}

internal sealed class KitsuMutationData
{
    [JsonPropertyName("libraryEntry")]
    public KitsuLibraryEntryMutationWrapper? LibraryEntry { get; set; }
}

internal sealed class KitsuLibraryEntryMutationWrapper
{
    [JsonPropertyName("create")]
    public KitsuLibraryEntryMutationResult? Create { get; set; }

    [JsonPropertyName("update")]
    public KitsuLibraryEntryMutationResult? Update { get; set; }
}

internal sealed class KitsuLibraryEntryMutationResult
{
    [JsonPropertyName("errors")]
    public List<KitsuGraphQlError>? Errors { get; set; }

    [JsonPropertyName("libraryEntry")]
    public KitsuLibraryEntryRefDto? LibraryEntry { get; set; }
}
