using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Tracking;

namespace Paperbunkr.Data.Metadata;

public sealed class MangaBakaMetadataProvider : IMetadataProvider, ITrackerSearchProvider, IMultiCoverProvider, IRelationsProvider
{
    private const string BaseUrl = "https://api.mangabaka.org/v1/";

    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromMinutes(1.0 / 30);

    private readonly HttpClient _httpClient;
    private readonly object _rateLimitLock = new();
    private DateTime _nextAllowedRequestUtc = DateTime.MinValue;

    public MangaBakaMetadataProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public static readonly MangaBakaMetadataProvider Shared = new(MangaBakaHttpClient.Shared);

    public ExternalMetadataProvider ProviderKey => ExternalMetadataProvider.MangaBaka;

    TrackingService ITrackerSearchProvider.Service => TrackingService.MangaBaka;

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var response = await FetchAsync<MangaBakaSearchResponse>(
            $"series/search?q={Uri.EscapeDataString(query)}", cancellationToken).ConfigureAwait(false);

        var results = response?.Data;
        if (results is null)
        {
            return Array.Empty<MetadataSearchResult>();
        }

        return results.Select(MangaBakaNormalizer.ToSearchResult).ToList();
    }

    public async Task<ExternalMediaMetadata?> GetAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(externalId, out int id))
        {
            return null;
        }

        var response = await FetchAsync<MangaBakaGetResponse>($"series/{id}", cancellationToken).ConfigureAwait(false);
        return response?.Data is null ? null : MangaBakaNormalizer.ToMediaMetadata(response.Data);
    }

    public async Task<IReadOnlyList<CoverCandidate>> GetCoverCandidatesAsync(string externalId, CancellationToken cancellationToken)
    {
        var response = await FetchAsync<MangaBakaImagesResponse>($"series/{Uri.EscapeDataString(externalId)}/images?page=1", cancellationToken).ConfigureAwait(false);
        var items = response?.Data;
        if (items is null)
        {
            return Array.Empty<CoverCandidate>();
        }

        return items
            .Where(i => i.Image?.Raw?.Url is not null)
            .Select(i => new CoverCandidate(
                ThumbnailUrl: i.Image!.X150?.X1 ?? i.Image.Raw!.Url!,
                FullUrl: i.Image.Raw!.Url!,
                Type: i.Type ?? "other",
                Source: i.Note))
            .ToList();
    }

    public async Task<IReadOnlyList<ProviderRelation>> GetRelationsAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(externalId, out int id))
        {
            return Array.Empty<ProviderRelation>();
        }

        var response = await FetchAsync<MangaBakaGetResponse>($"series/{id}", cancellationToken).ConfigureAwait(false);
        var relationships = response?.Data?.RelationshipsV2;
        if (relationships is null)
        {
            return Array.Empty<ProviderRelation>();
        }

        var results = new List<ProviderRelation>();
        foreach (var relationship in relationships)
        {
            var target = await GetAsync(relationship.ToSeriesId.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
            if (target is null)
            {
                continue;
            }

            results.Add(new ProviderRelation(
                TargetExternalId: target.ExternalId,
                TargetTitle: target.Title,
                TargetUrl: target.Url,
                Type: ProviderRelationTypeMapper.MapMangaBaka(relationship.RelationType)));
        }

        return results;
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
}

internal sealed class MangaBakaSearchResponse
{
    [JsonPropertyName("data")]
    public List<MangaBakaSeriesDto>? Data { get; set; }
}

internal sealed class MangaBakaGetResponse
{
    [JsonPropertyName("data")]
    public MangaBakaSeriesDto? Data { get; set; }
}

internal sealed class MangaBakaSeriesDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("native_title")]
    public string? NativeTitle { get; set; }

    [JsonPropertyName("romanized_title")]
    public string? RomanizedTitle { get; set; }

    [JsonPropertyName("titles")]
    public List<MangaBakaTitleDto>? Titles { get; set; }

    [JsonPropertyName("canonical_url")]
    public string? CanonicalUrl { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("year")]
    public int? Year { get; set; }

    [JsonPropertyName("total_chapters")]
    public string? TotalChapters { get; set; }

    [JsonPropertyName("final_volume")]
    public string? FinalVolume { get; set; }

    [JsonPropertyName("authors")]
    public List<string>? Authors { get; set; }

    [JsonPropertyName("artists")]
    public List<string>? Artists { get; set; }

    [JsonPropertyName("genres")]
    public List<string>? Genres { get; set; }

    [JsonPropertyName("tags_v2")]
    public List<MangaBakaTagV2Dto>? TagsV2 { get; set; }

    [JsonPropertyName("content_rating")]
    public string? ContentRating { get; set; }

    [JsonPropertyName("original_language")]
    public string? OriginalLanguage { get; set; }

    [JsonPropertyName("rating")]
    public double? Rating { get; set; }

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("merged_with")]
    public JsonElement MergedWith { get; set; }

    [JsonPropertyName("publishers")]
    public List<MangaBakaPublisherDto>? Publishers { get; set; }

    [JsonPropertyName("relationships_v2")]
    public List<MangaBakaRelationshipV2Dto>? RelationshipsV2 { get; set; }

    [JsonPropertyName("source")]
    public MangaBakaSourceDto? Source { get; set; }

    [JsonPropertyName("cover")]
    public MangaBakaCoverDto? Cover { get; set; }
}

internal sealed class MangaBakaTitleDto
{
    [JsonPropertyName("language")]
    public string? Language { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("traits")]
    public List<string>? Traits { get; set; }

    [JsonPropertyName("is_primary")]
    public bool IsPrimary { get; set; }
}

internal sealed class MangaBakaPublisherDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("language")]
    public string? Language { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

internal sealed class MangaBakaTagV2Dto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("name_path")]
    public string? NamePath { get; set; }

    [JsonPropertyName("is_genre")]
    public bool IsGenre { get; set; }

    [JsonPropertyName("weight")]
    public string? Weight { get; set; }

    [JsonPropertyName("is_spoiler")]
    public bool IsSpoiler { get; set; }
}

internal sealed class MangaBakaRelationshipV2Dto
{
    [JsonPropertyName("to_series_id")]
    public int ToSeriesId { get; set; }

    [JsonPropertyName("relation_type")]
    public string? RelationType { get; set; }
}

internal sealed class MangaBakaSourceDto
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalSources { get; set; }

    [JsonPropertyName("anilist")]
    public MangaBakaSourceEntryDto? AniList { get; set; }

    [JsonPropertyName("kitsu")]
    public MangaBakaSourceEntryDto? Kitsu { get; set; }

    [JsonPropertyName("manga_updates")]
    public MangaBakaSourceEntryDto? MangaUpdates { get; set; }

    [JsonPropertyName("my_anime_list")]
    public MangaBakaSourceEntryDto? MyAnimeList { get; set; }

    [JsonPropertyName("anime_planet")]
    public MangaBakaSourceEntryDto? AnimePlanet { get; set; }

    [JsonPropertyName("shikimori")]
    public MangaBakaSourceEntryDto? Shikimori { get; set; }
}

internal sealed class MangaBakaSourceEntryDto
{
    [JsonPropertyName("id")]
    public JsonElement Id { get; set; }
}

internal sealed class MangaBakaCoverDto
{
    [JsonPropertyName("raw")]
    public MangaBakaCoverVariantDto? Raw { get; set; }
}

internal sealed class MangaBakaCoverVariantDto
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

internal sealed class MangaBakaImagesResponse
{
    [JsonPropertyName("data")]
    public List<MangaBakaImageDto>? Data { get; set; }
}

internal sealed class MangaBakaImageDto
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("image")]
    public MangaBakaImageVariantsDto? Image { get; set; }
}

internal sealed class MangaBakaImageVariantsDto
{
    [JsonPropertyName("raw")]
    public MangaBakaCoverVariantDto? Raw { get; set; }

    [JsonPropertyName("x150")]
    public MangaBakaImageSizeDto? X150 { get; set; }
}

internal sealed class MangaBakaImageSizeDto
{
    [JsonPropertyName("x1")]
    public string? X1 { get; set; }
}

internal static class MangaBakaNormalizer
{
    public static MetadataSearchResult ToSearchResult(MangaBakaSeriesDto dto) =>
        new(dto.Id.ToString(CultureInfo.InvariantCulture), ResolveDisplayTitle(dto), dto.CanonicalUrl);

    public static ExternalMediaMetadata ToMediaMetadata(MangaBakaSeriesDto dto) => new(
        dto.Id.ToString(CultureInfo.InvariantCulture),
        ResolveDisplayTitle(dto),
        dto.CanonicalUrl,
        dto.Description,
        dto.Status,
        ParseIntOrNull(dto.TotalChapters),
        ParseIntOrNull(dto.FinalVolume),
        TitleEnglish: FindTitle(dto, t => t.Language == "en"),
        TitleRomaji: dto.RomanizedTitle ?? FindTitle(dto, t => t.Language == "ja-Latn"),
        TitleNative: dto.NativeTitle ?? FindTitle(dto, t => t.Language == "ja" && t.Traits?.Contains("native") == true),
        Genre: dto.Genres is { Count: > 0 } genres ? string.Join(", ", genres) : null,
        CoverImageUrl: dto.Cover?.Raw?.Url,
        Creator: ResolveCreator(dto),
        PublicationYear: dto.Year,
        PublicationFormat: dto.Type,
        Demographic: null,
        CrossReferences: ResolveCrossReferences(dto.Source),
        GenreTags: dto.Genres is { Count: > 0 } genreTags ? genreTags : null,
        OtherTags: ResolveOtherTags(dto.TagsV2),
        CountryOfOrigin: null,
        OriginalLanguage: dto.OriginalLanguage,
        WeightedTags: ResolveWeightedTags(dto.TagsV2),
        Authors: CleanNames(dto.Authors),
        Artists: CleanNames(dto.Artists),
        Publishers: ResolvePublishers(dto.Publishers),
        ContentRating: dto.ContentRating,
        Rating: dto.Rating,
        AlternateTitles: ResolveAlternateTitles(dto),
        MergedWithId: ResolveMergedWith(dto),
        AdditionalIdentifiers: ResolveAdditionalIdentifiers(dto.Source));

    private static IReadOnlyDictionary<string, string>? ResolveAdditionalIdentifiers(MangaBakaSourceDto? source)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in source?.AdditionalSources ?? [])
        {
            if (entry.Value.ValueKind != JsonValueKind.Object || !entry.Value.TryGetProperty("id", out var id)) continue;
            string? value = id.ValueKind switch
            {
                JsonValueKind.String => id.GetString(),
                JsonValueKind.Number => id.GetRawText(),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(value)) result[entry.Key] = value;
        }
        return result.Count == 0 ? null : result;
    }

    private static IReadOnlyList<string>? CleanNames(List<string>? names)
    {
        var cleaned = names?.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return cleaned is { Count: > 0 } ? cleaned : null;
    }

    private static IReadOnlyList<ProviderPublisher>? ResolvePublishers(List<MangaBakaPublisherDto>? publishers)
    {
        var rows = publishers?.Where(p => !string.IsNullOrWhiteSpace(p.Name)).Select(p => new ProviderPublisher(p.Name!.Trim(), p.Language, p.Type)).ToList();
        return rows is { Count: > 0 } ? rows : null;
    }

    private static IReadOnlyList<ProviderTag>? ResolveWeightedTags(List<MangaBakaTagV2Dto>? tagsV2)
    {
        var rows = tagsV2?
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => new ProviderTag(t.Name!.Trim(), CategoryFromNamePath(t.NamePath), WeightFrom(t.Weight), t.IsGenre, t.IsSpoiler))
            .ToList();
        return rows is { Count: > 0 } ? rows : null;
    }

    private static IssueTagWeight WeightFrom(string? weight) => weight?.Trim().ToLowerInvariant() switch
    {
        "core" => IssueTagWeight.Core,
        "defining" => IssueTagWeight.Defining,
        "recurrent" => IssueTagWeight.Recurrent,
        "incidental" => IssueTagWeight.Incidental,
        _ => IssueTagWeight.Unset,
    };

    private static IReadOnlyList<string>? ResolveAlternateTitles(MangaBakaSeriesDto dto)
    {
        var main = new HashSet<string>(new[] { ResolveDisplayTitle(dto), dto.Title, dto.NativeTitle, dto.RomanizedTitle }.Where(t => !string.IsNullOrWhiteSpace(t))!, StringComparer.OrdinalIgnoreCase);
        var alternates = dto.Titles?
            .Select(t => t.Title)
            .Where(t => !string.IsNullOrWhiteSpace(t) && !main.Contains(t!.Trim()))
            .Select(t => t!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return alternates is { Count: > 0 } ? alternates : null;
    }

    private static string? ResolveMergedWith(MangaBakaSeriesDto dto) => dto.MergedWith.ValueKind switch
    {
        JsonValueKind.Number => dto.MergedWith.GetRawText(),
        JsonValueKind.String => dto.MergedWith.GetString(),
        _ => null,
    };

    private static string ResolveDisplayTitle(MangaBakaSeriesDto dto) =>
        FindTitle(dto, t => t.Language == "en")
        ?? dto.Title
        ?? FindTitle(dto, t => t.IsPrimary)
        ?? dto.Titles?.FirstOrDefault()?.Title
        ?? "Untitled";

    private static string? FindTitle(MangaBakaSeriesDto dto, Func<MangaBakaTitleDto, bool> predicate) =>
        dto.Titles?.FirstOrDefault(predicate)?.Title;

    private static int? ParseIntOrNull(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;

    private static string? ResolveCreator(MangaBakaSeriesDto dto)
    {
        var names = (dto.Authors ?? new List<string>())
            .Concat(dto.Artists ?? new List<string>())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return names.Count > 0 ? string.Join(", ", names) : null;
    }

    private static IReadOnlyList<(string Value, string Category)>? ResolveOtherTags(List<MangaBakaTagV2Dto>? tagsV2)
    {
        var values = tagsV2?
            .Where(t => !t.IsGenre && !t.IsSpoiler && !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => (t.Name!, CategoryFromNamePath(t.NamePath)))
            .ToList();

        return values is { Count: > 0 } ? values : null;
    }

    private static string CategoryFromNamePath(string? namePath)
    {
        if (string.IsNullOrWhiteSpace(namePath))
        {
            return "Uncategorized";
        }

        int separatorIndex = namePath.IndexOf('>');
        return separatorIndex > 0 ? namePath[..separatorIndex].Trim() : namePath.Trim();
    }

    private static IReadOnlyList<(ExternalMetadataProvider Provider, string ExternalId)>? ResolveCrossReferences(MangaBakaSourceDto? source)
    {
        if (source is null)
        {
            return null;
        }

        var result = new List<(ExternalMetadataProvider, string)>();
        AddIfPresent(result, ExternalMetadataProvider.AniList, source.AniList);
        AddIfPresent(result, ExternalMetadataProvider.Kitsu, source.Kitsu);
        AddIfPresent(result, ExternalMetadataProvider.MangaUpdates, source.MangaUpdates);
        AddIfPresent(result, ExternalMetadataProvider.MyAnimeList, source.MyAnimeList);
        AddIfPresent(result, ExternalMetadataProvider.AnimePlanet, source.AnimePlanet);
        AddIfPresent(result, ExternalMetadataProvider.Shikimori, source.Shikimori);

        return result.Count > 0 ? result : null;
    }

    private static void AddIfPresent(List<(ExternalMetadataProvider, string)> result, ExternalMetadataProvider provider, MangaBakaSourceEntryDto? entry)
    {
        if (entry is null)
        {
            return;
        }

        string? id = entry.Id.ValueKind switch
        {
            JsonValueKind.String => entry.Id.GetString(),
            JsonValueKind.Number => entry.Id.GetRawText(),
            _ => null,
        };

        if (!string.IsNullOrWhiteSpace(id))
        {
            result.Add((provider, id));
        }
    }
}

public static class MangaBakaHttpClient
{
    public static readonly HttpClient Shared = new() { Timeout = TimeSpan.FromSeconds(30) };
}
