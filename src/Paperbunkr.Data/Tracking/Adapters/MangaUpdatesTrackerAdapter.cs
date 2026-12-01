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

public sealed class MangaUpdatesTrackerAdapter : ITrackerSearchProvider, ITrackerAdapter, ITrackerDetailedPush
{
    private const string ApiBase = "https://api.mangaupdates.com/v1";

    private readonly HttpClient _httpClient;

    public MangaUpdatesTrackerAdapter(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public TrackingService Service => TrackingService.MangaUpdates;

    public async Task<bool> CompleteConnectAsync(PaperbunkrDbContext context, string username, string password, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PutAsync(
                $"{ApiBase}/account/login",
                JsonContent.Create(new { username, password }),
                cancellationToken).ConfigureAwait(false);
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

            MangaUpdatesLoginResponse? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<MangaUpdatesLoginResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return false;
            }

            string? sessionToken = parsed?.Context?.SessionToken;
            if (string.IsNullOrEmpty(sessionToken))
            {
                return false;
            }

            CredentialStore.Set(context, nameof(TrackingService.MangaUpdates), CredentialKind.OAuthAccessToken, sessionToken);
            return true;
        }
    }

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<MetadataSearchResult>();
        }

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(
                $"{ApiBase}/series/search",
                JsonContent.Create(new { search = query }),
                cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            throw new MetadataProviderUnavailableException();
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new MetadataProviderUnavailableException();
            }

            MangaUpdatesSearchResponse? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<MangaUpdatesSearchResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                throw new MetadataProviderUnavailableException();
            }

            var results = parsed?.Results ?? throw new MetadataProviderUnavailableException();

            return results
                .Select(r => r.Record)
                .Where(r => r is not null)
                .Select(r => new MetadataSearchResult(r!.SeriesId.ToString(), r.Title ?? string.Empty, r.Url))
                .ToList();
        }
    }

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.MangaUpdates), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token))
        {
            return (false, "Not connected - no session token saved.");
        }

        if (!long.TryParse(link.ExternalId, out long seriesId))
        {
            return (false, $"Invalid MangaUpdates series id: {link.ExternalId}");
        }

        long listId = MangaUpdatesListMapper.ToListId(payload.Status);

        var existingEntry = await FindListEntryAsync(token, seriesId, cancellationToken).ConfigureAwait(false);
        if (existingEntry is null)
        {
            var (added, addError) = await SendListRequestDetailedAsync(
                $"{ApiBase}/lists/series",
                token,
                new[] { new { series = new { id = seriesId }, list_id = listId } },
                cancellationToken).ConfigureAwait(false);
            if (!added)
            {
                return (false, addError);
            }
        }

        var (updated, updateError) = await SendListRequestDetailedAsync(
            $"{ApiBase}/lists/series/update",
            token,
            new[] { new { series = new { id = seriesId }, list_id = listId, status = MangaUpdatesStatus(payload) } },
            cancellationToken).ConfigureAwait(false);
        if (!updated)
        {
            return (false, updateError);
        }

        if (!payload.UpdateScore)
        {
            return (true, null);
        }

        var (ratingOk, ratingError) = await PushRatingAsync(seriesId, payload.Score, token, cancellationToken).ConfigureAwait(false);
        return ratingOk ? (true, null) : (false, ratingError);
    }

    private async Task<(bool Success, string? ErrorDetail)> PushRatingAsync(long seriesId, decimal? localScore, string token, CancellationToken cancellationToken)
    {
        bool hasScore = localScore is decimal s and > 0;
        var request = hasScore
            ? new HttpRequestMessage(HttpMethod.Put, $"{ApiBase}/series/{seriesId}/rating")
              {
                  Content = JsonContent.Create(new { rating = Math.Round((double)localScore!.Value * 2, 1) }),
              }
            : new HttpRequestMessage(HttpMethod.Delete, $"{ApiBase}/series/{seriesId}/rating");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"Network error: {ex.Message}");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return (true, null);
            }

            string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return (false, $"{(int)response.StatusCode}: {rawBody}");
        }
    }

    public async Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        var outcome = await GetEntryOutcomeAsync(context, link, cancellationToken).ConfigureAwait(false);
        return outcome.Succeeded ? outcome.Value : null;
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.MangaUpdates), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token) || !long.TryParse(link.ExternalId, out long seriesId))
        {
            return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaUpdates is not connected or the series id is invalid.");
        }

        var entryResult = await FindListEntryOutcomeAsync(token, seriesId, cancellationToken).ConfigureAwait(false);
        if (!entryResult.Succeeded || entryResult.Value?.ListId is not long listId)
        {
            if (entryResult.Succeeded) return TrackerOperationResult<TrackerRemoteEntry>.Missing();
            return new TrackerOperationResult<TrackerRemoteEntry>(entryResult.Kind, default, entryResult.ErrorDetail, entryResult.RetryAfterUtc);
        }

        decimal? score = await FetchRatingAsync(seriesId, token, cancellationToken).ConfigureAwait(false);
        return TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(MangaUpdatesListMapper.FromListId(listId), entryResult.Value.Status?.Chapter, score));
    }

    private async Task<TrackerOperationResult<MangaUpdatesListItemDto>> FindListEntryOutcomeAsync(string token, long seriesId, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/lists/series/{seriesId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return TrackerOperationClassifier.FromHttpFailure<MangaUpdatesListItemDto>(response, body, notFoundMeansMissing: true);
            }
            var item = await response.Content.ReadFromJsonAsync<MangaUpdatesListItemDto>(cancellationToken: cancellationToken).ConfigureAwait(false);
            return item is null
                ? TrackerOperationResult<MangaUpdatesListItemDto>.Missing()
                : TrackerOperationResult<MangaUpdatesListItemDto>.Success(item);
        }
        catch (HttpRequestException ex) { return TrackerOperationClassifier.FromNetworkFailure<MangaUpdatesListItemDto>(ex); }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { return TrackerOperationClassifier.Timeout<MangaUpdatesListItemDto>(); }
        catch (JsonException) { return TrackerOperationResult<MangaUpdatesListItemDto>.Permanent("MangaUpdates returned an invalid tracker entry response."); }
    }

    private async Task<decimal?> FetchRatingAsync(long seriesId, string token, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/series/{seriesId}/rating");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var parsed = await response.Content.ReadFromJsonAsync<MangaUpdatesRatingDto>(cancellationToken: cancellationToken).ConfigureAwait(false);
            return parsed?.Rating is double rating and > 0 ? (decimal)(rating / 2) : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<MangaUpdatesListItemDto?> FindListEntryAsync(string token, long seriesId, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/lists/series/{seriesId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<MangaUpdatesListItemDto>(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<(bool Success, string? ErrorDetail)> SendListRequestDetailedAsync(string url, string token, object body, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"Network error: {ex.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, "Request timed out.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return (true, null);
            }

            string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return (false, $"{(int)response.StatusCode}: {rawBody}");
        }
    }

    internal static Dictionary<string, object?> MangaUpdatesStatus(TrackerPushPayload payload)
    {
        var status = new Dictionary<string, object?> { ["chapter"] = payload.ChapterProgress };
        if (payload.VolumeProgress is int volumes)
        {
            status["volume"] = volumes;
        }

        return status;
    }
}

public static class MangaUpdatesListMapper
{
    public static long ToListId(ReadingStatus status) => status switch
    {
        ReadingStatus.Reading => 0L,
        ReadingStatus.Planned => 1L,
        ReadingStatus.Completed => 2L,
        ReadingStatus.Dropped => 3L,
        ReadingStatus.Paused => 4L,
        ReadingStatus.ReReading => 0L,
        _ => 1L,
    };

    public static ReadingStatus FromListId(long listId) => listId switch
    {
        0L => ReadingStatus.Reading,
        1L => ReadingStatus.Planned,
        2L => ReadingStatus.Completed,
        3L => ReadingStatus.Dropped,
        4L => ReadingStatus.Paused,
        _ => ReadingStatus.Unknown,
    };
}

internal sealed class MangaUpdatesListItemDto
{
    [JsonPropertyName("list_id")]
    public long? ListId { get; set; }

    [JsonPropertyName("status")]
    public MangaUpdatesListItemStatusDto? Status { get; set; }
}

internal sealed class MangaUpdatesListItemStatusDto
{
    [JsonPropertyName("chapter")]
    public int? Chapter { get; set; }
}

internal sealed class MangaUpdatesRatingDto
{
    [JsonPropertyName("rating")]
    public double? Rating { get; set; }
}

internal sealed class MangaUpdatesLoginResponse
{
    [JsonPropertyName("context")]
    public MangaUpdatesLoginContext? Context { get; set; }
}

internal sealed class MangaUpdatesLoginContext
{
    [JsonPropertyName("session_token")]
    public string? SessionToken { get; set; }
}

internal sealed class MangaUpdatesSearchResponse
{
    [JsonPropertyName("results")]
    public List<MangaUpdatesSearchResultItem>? Results { get; set; }
}

internal sealed class MangaUpdatesSearchResultItem
{
    [JsonPropertyName("record")]
    public MangaUpdatesRecordDto? Record { get; set; }
}

internal sealed class MangaUpdatesRecordDto
{
    [JsonPropertyName("series_id")]
    public long SeriesId { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }
}
