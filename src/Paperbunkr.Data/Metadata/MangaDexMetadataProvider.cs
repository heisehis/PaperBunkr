using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed class MangaDexMetadataProvider : IMetadataProvider
{
    private const string BaseUrl = "https://api.mangadex.org/";

    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromMilliseconds(400);

    private readonly HttpClient _httpClient;
    private readonly object _rateLimitLock = new();
    private DateTime _nextAllowedRequestUtc = DateTime.MinValue;

    public MangaDexMetadataProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public static readonly MangaDexMetadataProvider Shared = new(MangaDexHttpClient.Shared);

    public ExternalMetadataProvider ProviderKey => ExternalMetadataProvider.MangaDex;

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<MetadataSearchResult>();
        }

        var response = await FetchAsync<MangaDexSearchResponse>(
            $"manga?title={Uri.EscapeDataString(query)}&limit=10", cancellationToken).ConfigureAwait(false);

        if (response is null)
        {
            throw new MetadataProviderUnavailableException();
        }

        var results = response.Data ?? new List<MangaDexMangaDto>();
        return results.Select(MangaDexNormalizer.ToSearchResult).ToList();
    }

    public async Task<ExternalMediaMetadata?> GetAsync(string externalId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(externalId))
        {
            return null;
        }

        var response = await FetchAsync<MangaDexGetResponse>(
            $"manga/{Uri.EscapeDataString(externalId)}?includes[]=cover_art&includes[]=author&includes[]=artist", cancellationToken).ConfigureAwait(false);
        if (response?.Data is null)
        {
            return null;
        }

        var metadata = MangaDexNormalizer.ToMediaMetadata(response.Data);

        var stats = await FetchAsync<MangaDexStatisticsResponse>($"statistics/manga/{Uri.EscapeDataString(externalId)}", cancellationToken).ConfigureAwait(false);
        MangaDexRatingDto? rating = stats?.Statistics is { } map && map.TryGetValue(response.Data.Id, out var entry) ? entry.Rating : null;
        double? bayesian = rating?.Bayesian;
        int? votes = rating?.Distribution is { Count: > 0 } distribution ? distribution.Values.Sum() : null;
        return bayesian is > 0 ? metadata with { Rating = Math.Round(bayesian.Value * 10, 1), RatingVoteCount = votes is > 0 ? votes : null } : metadata;
    }

    private async Task<T?> FetchAsync<T>(string relativeUrl, CancellationToken cancellationToken) where T : class
    {
        await WaitForRateLimitAsync(cancellationToken).ConfigureAwait(false);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.GetAsync(BaseUrl + relativeUrl, cancellationToken).ConfigureAwait(false);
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
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                ObserveRetryAfter(response);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            try
            {
                return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    private async Task WaitForRateLimitAsync(CancellationToken cancellationToken)
    {
        TimeSpan delay;
        lock (_rateLimitLock)
        {
            delay = _nextAllowedRequestUtc - DateTime.UtcNow;
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }

        lock (_rateLimitLock)
        {
            _nextAllowedRequestUtc = DateTime.UtcNow + MinRequestInterval;
        }
    }

    private void ObserveRetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Retry-After", out var retryAfterValues)
            && int.TryParse(retryAfterValues.FirstOrDefault(), out int retryAfterSeconds))
        {
            lock (_rateLimitLock)
            {
                DateTime candidate = DateTime.UtcNow + TimeSpan.FromSeconds(retryAfterSeconds);
                if (candidate > _nextAllowedRequestUtc)
                {
                    _nextAllowedRequestUtc = candidate;
                }
            }
        }
    }
}

internal sealed class MangaDexSearchResponse
{
    [JsonPropertyName("data")]
    public List<MangaDexMangaDto>? Data { get; set; }
}

internal sealed class MangaDexStatisticsResponse
{
    [JsonPropertyName("statistics")]
    public Dictionary<string, MangaDexStatisticsEntry>? Statistics { get; set; }
}

internal sealed class MangaDexStatisticsEntry
{
    [JsonPropertyName("rating")]
    public MangaDexRatingDto? Rating { get; set; }
}

internal sealed class MangaDexRatingDto
{
    [JsonPropertyName("bayesian")]
    public double? Bayesian { get; set; }

    [JsonPropertyName("distribution")]
    public Dictionary<string, int>? Distribution { get; set; }
}

internal sealed class MangaDexGetResponse
{
    [JsonPropertyName("data")]
    public MangaDexMangaDto? Data { get; set; }
}

internal sealed class MangaDexMangaDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("attributes")]
    public MangaDexAttributesDto? Attributes { get; set; }

    [JsonPropertyName("relationships")]
    public List<MangaDexRelationshipDto>? Relationships { get; set; }
}

internal sealed class MangaDexRelationshipDto
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("attributes")]
    public MangaDexRelationshipAttributesDto? Attributes { get; set; }
}

internal sealed class MangaDexRelationshipAttributesDto
{
    [JsonPropertyName("fileName")]
    public string? FileName { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

internal sealed class MangaDexAttributesDto
{
    [JsonPropertyName("title")]
    public Dictionary<string, string>? Title { get; set; }

    [JsonPropertyName("altTitles")]
    public List<Dictionary<string, string>>? AltTitles { get; set; }

    [JsonPropertyName("description")]
    public Dictionary<string, string>? Description { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("tags")]
    public List<MangaDexTagDto>? Tags { get; set; }

    [JsonPropertyName("year")]
    public int? Year { get; set; }

    [JsonPropertyName("publicationDemographic")]
    public string? PublicationDemographic { get; set; }

    [JsonPropertyName("originalLanguage")]
    public string? OriginalLanguage { get; set; }

    [JsonPropertyName("contentRating")]
    public string? ContentRating { get; set; }

    [JsonPropertyName("lastChapter")]
    public string? LastChapter { get; set; }

    [JsonPropertyName("lastVolume")]
    public string? LastVolume { get; set; }

    [JsonPropertyName("links")]
    public Dictionary<string, string>? Links { get; set; }
}

internal sealed class MangaDexTagDto
{
    [JsonPropertyName("attributes")]
    public MangaDexTagAttributesDto? Attributes { get; set; }
}

internal sealed class MangaDexTagAttributesDto
{
    [JsonPropertyName("name")]
    public Dictionary<string, string>? Name { get; set; }

    [JsonPropertyName("group")]
    public string? Group { get; set; }
}

internal static class MangaDexNormalizer
{
    public static MetadataSearchResult ToSearchResult(MangaDexMangaDto dto) =>
        new(dto.Id, ResolveDisplayTitle(dto), $"https://mangadex.org/title/{dto.Id}");

    public static ExternalMediaMetadata ToMediaMetadata(MangaDexMangaDto dto) => new(
        dto.Id,
        ResolveDisplayTitle(dto),
        $"https://mangadex.org/title/{dto.Id}",
        FindLocalized(dto.Attributes?.Description, "en"),
        dto.Attributes?.Status,
        ChapterCount: null,
        VolumeCount: null,
        TitleEnglish: FindTitle(dto, "en"),
        TitleRomaji: FindTitle(dto, "ja-ro"),
        TitleNative: FindTitle(dto, "ja"),
        Genre: ResolveGenre(dto),
        CoverImageUrl: ResolveCoverImageUrl(dto),
        Creator: ResolveCreator(dto),
        PublicationYear: dto.Attributes?.Year,
        Demographic: dto.Attributes?.PublicationDemographic,
        CrossReferences: ResolveCrossReferences(dto),
        GenreTags: ResolveGenreTags(dto),
        OtherTags: ResolveOtherTags(dto),
        OriginalLanguage: dto.Attributes?.OriginalLanguage,
        WeightedTags: ResolveWeightedTags(dto),
        Authors: RelatedNames(dto, "author"),
        Artists: RelatedNames(dto, "artist"),
        ContentRating: dto.Attributes?.ContentRating,
        AlternateTitles: ResolveAlternateTitles(dto))
    {
        ChapterCount = ParseCount(dto.Attributes?.LastChapter),
        VolumeCount = ParseCount(dto.Attributes?.LastVolume),
    };

    private static int? ParseCount(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && n >= 1 ? (int)Math.Floor(n) : null;

    private static IReadOnlyList<ProviderTag>? ResolveWeightedTags(MangaDexMangaDto dto)
    {
        var tags = dto.Attributes?.Tags?
            .Select(t => (Name: FindLocalized(t.Attributes?.Name, "en"), Group: t.Attributes?.Group))
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => new ProviderTag(t.Name!, string.Equals(t.Group, "genre", StringComparison.OrdinalIgnoreCase) ? "Genre" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(t.Group ?? "uncategorized"), IssueTagWeight.Unset, string.Equals(t.Group, "genre", StringComparison.OrdinalIgnoreCase), false))
            .ToList();
        return tags is { Count: > 0 } ? tags : null;
    }

    private static IReadOnlyList<string>? RelatedNames(MangaDexMangaDto dto, string type)
    {
        var names = dto.Relationships?.Where(r => r.Type == type).Select(r => r.Attributes?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return names is { Count: > 0 } ? names : null;
    }

    private static IReadOnlyList<string>? ResolveAlternateTitles(MangaDexMangaDto dto)
    {
        var titles = (dto.Attributes?.AltTitles ?? []).SelectMany(t => t.Values).Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return titles.Count > 0 ? titles : null;
    }

    private static string ResolveDisplayTitle(MangaDexMangaDto dto) =>
        FindTitle(dto, "en")
        ?? dto.Attributes?.Title?.Values.FirstOrDefault()
        ?? dto.Attributes?.AltTitles?.SelectMany(t => t.Values).FirstOrDefault()
        ?? "Untitled";

    private static string? FindTitle(MangaDexMangaDto dto, string languageCode) =>
        FindLocalized(dto.Attributes?.Title, languageCode)
        ?? dto.Attributes?.AltTitles?
            .Select(t => FindLocalized(t, languageCode))
            .FirstOrDefault(v => v is not null);

    private static string? FindLocalized(Dictionary<string, string>? map, string languageCode) =>
        map is not null && map.TryGetValue(languageCode, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static string? ResolveGenre(MangaDexMangaDto dto)
    {
        var genreNames = GenreTagNames(dto);
        return genreNames is { Count: > 0 } ? string.Join(", ", genreNames) : null;
    }

    private static List<string>? GenreTagNames(MangaDexMangaDto dto) =>
        dto.Attributes?.Tags?
            .Where(t => string.Equals(t.Attributes?.Group, "genre", StringComparison.OrdinalIgnoreCase))
            .Select(t => FindLocalized(t.Attributes?.Name, "en"))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToList();

    private static IReadOnlyList<string>? ResolveGenreTags(MangaDexMangaDto dto)
    {
        var names = GenreTagNames(dto);
        return names is { Count: > 0 } ? names : null;
    }

    private static IReadOnlyList<(string Value, string Category)>? ResolveOtherTags(MangaDexMangaDto dto)
    {
        var values = dto.Attributes?.Tags?
            .Where(t => !string.Equals(t.Attributes?.Group, "genre", StringComparison.OrdinalIgnoreCase))
            .Select(t => (Name: FindLocalized(t.Attributes?.Name, "en"), Group: t.Attributes?.Group))
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => (t.Name!, CultureInfo.InvariantCulture.TextInfo.ToTitleCase(t.Group ?? "uncategorized")))
            .ToList();

        return values is { Count: > 0 } ? values : null;
    }

    private static string? ResolveCoverImageUrl(MangaDexMangaDto dto)
    {
        string? fileName = dto.Relationships?
            .FirstOrDefault(r => r.Type == "cover_art")?
            .Attributes?.FileName;

        return fileName is null ? null : $"https://uploads.mangadex.org/covers/{dto.Id}/{fileName}";
    }

    private static string? ResolveCreator(MangaDexMangaDto dto)
    {
        var names = dto.Relationships?
            .Where(r => r.Type == "author" || r.Type == "artist")
            .Select(r => r.Attributes?.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return names is { Count: > 0 } ? string.Join(", ", names) : null;
    }

    private static readonly Dictionary<string, ExternalMetadataProvider> CrossReferenceProviderKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["al"] = ExternalMetadataProvider.AniList,
        ["mal"] = ExternalMetadataProvider.MyAnimeList,
        ["mu"] = ExternalMetadataProvider.MangaUpdates,
        ["kt"] = ExternalMetadataProvider.Kitsu,
    };

    private static IReadOnlyList<(ExternalMetadataProvider Provider, string ExternalId)>? ResolveCrossReferences(MangaDexMangaDto dto)
    {
        if (dto.Attributes?.Links is not { Count: > 0 } links)
        {
            return null;
        }

        var result = links
            .Where(kv => CrossReferenceProviderKeys.ContainsKey(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .Select(kv => (CrossReferenceProviderKeys[kv.Key], kv.Value))
            .ToList();

        return result.Count > 0 ? result : null;
    }
}

public static class MangaDexHttpClient
{
    public static readonly HttpClient Shared = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Paperbunkr/1.0 (+https://github.com/paperbunkr/paperbunkr)");
        return client;
    }
}
