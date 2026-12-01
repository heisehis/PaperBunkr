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

public sealed class AniListMetadataProvider : IMetadataProvider, ITrackerSearchProvider, IRelationsProvider
{
    private const string Endpoint = "https://graphql.anilist.co";

    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromSeconds(60.0 / 30);

    private const string SearchQuery = """
        query ($search: String, $perPage: Int) {
          Page(page: 1, perPage: $perPage) {
            media(search: $search, type: MANGA) {
              id
              title { romaji english }
              siteUrl
            }
          }
        }
        """;

    private const string GetByIdQuery = """
        query ($id: Int) {
          Media(id: $id) {
            id
            title { romaji english native }
            siteUrl
            description(asHtml: false)
            status
            chapters
            volumes
            genres
            coverImage { large }
            staff { edges { role node { name { full } } } }
            startDate { year month day }
            endDate { year month day }
            popularity
            synonyms
            averageScore
            isAdult
            idMal
            format
            countryOfOrigin
            tags { name rank category isMediaSpoiler }
            relations { edges { relationType node { id title { romaji english } siteUrl } } }
          }
        }
        """;

    private readonly HttpClient _httpClient;
    private readonly object _rateLimitLock = new();
    private DateTime _nextAllowedRequestUtc = DateTime.MinValue;

    public AniListMetadataProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public ExternalMetadataProvider ProviderKey => ExternalMetadataProvider.AniList;

    TrackingService ITrackerSearchProvider.Service => TrackingService.AniList;

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var response = await SendAsync(SearchQuery, new { search = query, perPage = 10 }, cancellationToken)
            .ConfigureAwait(false);

        if (response is null)
        {
            throw new MetadataProviderUnavailableException();
        }

        var mediaList = response.Data?.Page?.Media ?? new List<AniListMediaDto>();
        return mediaList.Select(AniListNormalizer.ToSearchResult).ToList();
    }

    public async Task<ExternalMediaMetadata?> GetAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(externalId, out int id))
        {
            return null;
        }

        var response = await SendAsync(GetByIdQuery, new { id }, cancellationToken).ConfigureAwait(false);
        var media = response?.Data?.Media;
        return media is null ? null : AniListNormalizer.ToMediaMetadata(media);
    }

    public async Task<IReadOnlyList<ProviderRelation>> GetRelationsAsync(string externalId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(externalId, out int id))
        {
            return Array.Empty<ProviderRelation>();
        }

        var response = await SendAsync(GetByIdQuery, new { id }, cancellationToken).ConfigureAwait(false);
        var edges = response?.Data?.Media?.Relations?.Edges;
        if (edges is null)
        {
            return Array.Empty<ProviderRelation>();
        }

        return edges
            .Where(e => e.Node is not null)
            .Select(e => new ProviderRelation(
                TargetExternalId: e.Node!.Id.ToString(CultureInfo.InvariantCulture),
                TargetTitle: e.Node.Title?.English ?? e.Node.Title?.Romaji ?? "Untitled",
                TargetUrl: e.Node.SiteUrl,
                Type: ProviderRelationTypeMapper.MapAniList(e.RelationType)))
            .ToList();
    }

    private async Task<AniListGraphQlResponse?> SendAsync(string query, object variables, CancellationToken cancellationToken)
    {
        await WaitForRateLimitAsync(cancellationToken).ConfigureAwait(false);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient
                .PostAsJsonAsync(Endpoint, new { query, variables }, cancellationToken)
                .ConfigureAwait(false);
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
            ObserveRateLimitHeaders(response);

            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                ObserveRetryAfter(response);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            AniListGraphQlResponse? parsed;
            try
            {
                parsed = await response.Content
                    .ReadFromJsonAsync<AniListGraphQlResponse>(cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return null;
            }

            if (parsed?.Errors is { Count: > 0 })
            {
                return null;
            }

            return parsed;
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

    private void ObserveRateLimitHeaders(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var remainingValues)
            && int.TryParse(remainingValues.FirstOrDefault(), out int remaining)
            && remaining <= 0)
        {
            lock (_rateLimitLock)
            {
                DateTime candidate = DateTime.UtcNow + MinRequestInterval;
                if (candidate > _nextAllowedRequestUtc)
                {
                    _nextAllowedRequestUtc = candidate;
                }
            }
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

internal sealed class AniListGraphQlResponse
{
    [JsonPropertyName("data")]
    public AniListData? Data { get; set; }

    [JsonPropertyName("errors")]
    public List<AniListGraphQlError>? Errors { get; set; }
}

internal sealed class AniListGraphQlError
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

internal sealed class AniListData
{
    [JsonPropertyName("Page")]
    public AniListPage? Page { get; set; }

    [JsonPropertyName("Media")]
    public AniListMediaDto? Media { get; set; }
}

internal sealed class AniListPage
{
    [JsonPropertyName("media")]
    public List<AniListMediaDto>? Media { get; set; }
}

internal sealed class AniListMediaDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public AniListTitleDto? Title { get; set; }

    [JsonPropertyName("siteUrl")]
    public string? SiteUrl { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("chapters")]
    public int? Chapters { get; set; }

    [JsonPropertyName("volumes")]
    public int? Volumes { get; set; }

    [JsonPropertyName("genres")]
    public List<string>? Genres { get; set; }

    [JsonPropertyName("coverImage")]
    public AniListCoverImageDto? CoverImage { get; set; }

    [JsonPropertyName("staff")]
    public AniListStaffConnectionDto? Staff { get; set; }

    [JsonPropertyName("startDate")]
    public AniListFuzzyDateDto? StartDate { get; set; }

    [JsonPropertyName("endDate")]
    public AniListFuzzyDateDto? EndDate { get; set; }

    [JsonPropertyName("popularity")]
    public int? Popularity { get; set; }

    [JsonPropertyName("format")]
    public string? Format { get; set; }

    [JsonPropertyName("countryOfOrigin")]
    public string? CountryOfOrigin { get; set; }

    [JsonPropertyName("tags")]
    public List<AniListTagDto>? Tags { get; set; }

    [JsonPropertyName("synonyms")]
    public List<string>? Synonyms { get; set; }

    [JsonPropertyName("averageScore")]
    public int? AverageScore { get; set; }

    [JsonPropertyName("isAdult")]
    public bool IsAdult { get; set; }

    [JsonPropertyName("idMal")]
    public int? IdMal { get; set; }

    [JsonPropertyName("relations")]
    public AniListRelationConnectionDto? Relations { get; set; }
}

internal sealed class AniListCoverImageDto
{
    [JsonPropertyName("large")]
    public string? Large { get; set; }
}

internal sealed class AniListStaffConnectionDto
{
    [JsonPropertyName("edges")]
    public List<AniListStaffEdgeDto>? Edges { get; set; }
}

internal sealed class AniListStaffEdgeDto
{
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("node")]
    public AniListStaffNodeDto? Node { get; set; }
}

internal sealed class AniListStaffNodeDto
{
    [JsonPropertyName("name")]
    public AniListStaffNameDto? Name { get; set; }
}

internal sealed class AniListStaffNameDto
{
    [JsonPropertyName("full")]
    public string? Full { get; set; }
}

internal sealed class AniListFuzzyDateDto
{
    [JsonPropertyName("year")]
    public int? Year { get; set; }

    [JsonPropertyName("month")]
    public int? Month { get; set; }

    [JsonPropertyName("day")]
    public int? Day { get; set; }
}

internal sealed class AniListTagDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("rank")]
    public int? Rank { get; set; }

    [JsonPropertyName("isMediaSpoiler")]
    public bool IsMediaSpoiler { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }
}

internal sealed class AniListRelationConnectionDto
{
    [JsonPropertyName("edges")]
    public List<AniListRelationEdgeDto>? Edges { get; set; }
}

internal sealed class AniListRelationEdgeDto
{
    [JsonPropertyName("relationType")]
    public string? RelationType { get; set; }

    [JsonPropertyName("node")]
    public AniListRelationNodeDto? Node { get; set; }
}

internal sealed class AniListRelationNodeDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public AniListTitleDto? Title { get; set; }

    [JsonPropertyName("siteUrl")]
    public string? SiteUrl { get; set; }
}

internal sealed class AniListTitleDto
{
    [JsonPropertyName("romaji")]
    public string? Romaji { get; set; }

    [JsonPropertyName("english")]
    public string? English { get; set; }

    [JsonPropertyName("native")]
    public string? Native { get; set; }
}

public static class AniListHttpClient
{
    public static readonly HttpClient Shared = new() { Timeout = TimeSpan.FromSeconds(15) };
}
