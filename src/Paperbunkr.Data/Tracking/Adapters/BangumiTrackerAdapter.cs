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

public sealed class BangumiTrackerAdapter : ITrackerSearchProvider, ITrackerAdapter, ITrackerDetailedPush
{
    private const string ApiBase = "https://api.bgm.tv/v0";

    private const string UserAgent = "Paperbunkr/1.0 (+https://github.com/paperbunkr/paperbunkr)";

    private readonly HttpClient _httpClient;

    public BangumiTrackerAdapter(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public TrackingService Service => TrackingService.Bangumi;

    public static void CompleteConnect(PaperbunkrDbContext context, string personalAccessToken) =>
        CredentialStore.Set(context, nameof(TrackingService.Bangumi), CredentialKind.ApiKey, TrackerCredentialSanitizer.SanitizeToken(personalAccessToken));

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<MetadataSearchResult>();
        }

        var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiBase}/search/subjects")
        {
            Content = JsonContent.Create(new { keyword = query, filter = new { type = new[] { 1 } } }),
        };
        request.Headers.UserAgent.ParseAdd(UserAgent);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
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

            BangumiSearchResponse? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<BangumiSearchResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                throw new MetadataProviderUnavailableException();
            }

            var data = parsed?.Data ?? throw new MetadataProviderUnavailableException();

            return data
                .Select(s => new MetadataSearchResult(
                    s.Id.ToString(),
                    s.NameCn is { Length: > 0 } ? s.NameCn : s.Name ?? string.Empty,
                    $"https://bgm.tv/subject/{s.Id}"))
                .ToList();
        }
    }

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.Bangumi), CredentialKind.ApiKey);
        if (string.IsNullOrEmpty(token))
        {
            return (false, "Not connected - no PAT saved.");
        }

        var body = new Dictionary<string, object>
        {
            ["type"] = BangumiCollectionTypeMapper.ToCollectionType(payload.Status),
        };
        if (payload.ChapterProgress is int chapters)
        {
            body["ep_status"] = chapters;
        }

        if (payload.VolumeProgress is int volumes)
        {
            body["vol_status"] = volumes;
        }

        if (payload.UpdateScore)
        {
            body["rate"] = payload.Score is decimal localScore and > 0 ? Math.Clamp((int)Math.Round((double)localScore * 2), 0, 10) : 0;
        }

        var (succeeded, error) = await SendCollectionRequestDetailedAsync(HttpMethod.Post, token, link.ExternalId, body, cancellationToken).ConfigureAwait(false);
        if (!succeeded)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            (succeeded, error) = await SendCollectionRequestDetailedAsync(HttpMethod.Patch, token, link.ExternalId, body, cancellationToken).ConfigureAwait(false);
        }

        return (succeeded, succeeded ? null : error);
    }

    public async Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        var result = await GetEntryOutcomeAsync(context, link, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.Value : null;
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.Bangumi), CredentialKind.ApiKey);
        if (string.IsNullOrEmpty(token))
        {
            return TrackerOperationResult<TrackerRemoteEntry>.Permanent("Bangumi is not connected.");
        }

        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/users/-/collections/{link.ExternalId}");
        request.Headers.UserAgent.ParseAdd(UserAgent);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            return TrackerOperationClassifier.FromNetworkFailure<TrackerRemoteEntry>(ex);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TrackerOperationClassifier.Timeout<TrackerRemoteEntry>();
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return TrackerOperationClassifier.FromHttpFailure<TrackerRemoteEntry>(response, body, notFoundMeansMissing: true);
            }

            BangumiCollectionResponseDto? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<BangumiCollectionResponseDto>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("Bangumi returned an invalid lookup response.");
            }

            if (parsed?.Type is not int type)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Missing();
            }

            decimal? score = parsed.Rate is int rate and > 0 ? rate / 2m : null;
            return TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(BangumiCollectionTypeMapper.FromCollectionType(type), parsed.EpStatus, score));
        }
    }

    private async Task<(bool Success, string? ErrorDetail)> SendCollectionRequestDetailedAsync(HttpMethod method, string token, string subjectId, Dictionary<string, object> body, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, $"{ApiBase}/users/-/collections/{subjectId}")
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.UserAgent.ParseAdd(UserAgent);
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
}

public static class BangumiCollectionTypeMapper
{
    public static int ToCollectionType(ReadingStatus status) => status switch
    {
        ReadingStatus.Planned => 1,
        ReadingStatus.Completed => 2,
        ReadingStatus.Reading => 3,
        ReadingStatus.Paused => 4,
        ReadingStatus.Dropped => 5,
        ReadingStatus.ReReading => 3,
        _ => 1,
    };

    public static ReadingStatus FromCollectionType(int type) => type switch
    {
        1 => ReadingStatus.Planned,
        2 => ReadingStatus.Completed,
        3 => ReadingStatus.Reading,
        4 => ReadingStatus.Paused,
        5 => ReadingStatus.Dropped,
        _ => ReadingStatus.Unknown,
    };
}

internal sealed class BangumiCollectionResponseDto
{
    [JsonPropertyName("type")]
    public int? Type { get; set; }

    [JsonPropertyName("ep_status")]
    public int? EpStatus { get; set; }

    [JsonPropertyName("rate")]
    public int? Rate { get; set; }
}

internal sealed class BangumiSearchResponse
{
    [JsonPropertyName("data")]
    public List<BangumiSubjectDto>? Data { get; set; }
}

internal sealed class BangumiSubjectDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("name_cn")]
    public string? NameCn { get; set; }
}
