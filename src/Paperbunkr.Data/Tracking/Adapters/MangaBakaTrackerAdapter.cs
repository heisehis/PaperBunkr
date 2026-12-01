using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tracking.Adapters;

public sealed class MangaBakaTrackerAdapter : ITrackerAdapter, ITrackerDetailedPush
{
    private const string ApiBase = "https://api.mangabaka.org/v1";

    private readonly HttpClient _httpClient;

    public MangaBakaTrackerAdapter(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public TrackingService Service => TrackingService.MangaBaka;

    public static void CompleteConnect(PaperbunkrDbContext context, string personalAccessToken) =>
        CredentialStore.Set(context, nameof(TrackingService.MangaBaka), CredentialKind.ApiKey, TrackerCredentialSanitizer.SanitizeToken(personalAccessToken));

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.MangaBaka), CredentialKind.ApiKey);
        if (string.IsNullOrEmpty(token))
        {
            return (false, "Not connected - no PAT saved.");
        }

        var body = new Dictionary<string, object?>
        {
            ["state"] = MangaBakaLibraryStateMapper.ToState(payload.Status),
            ["progress_chapter"] = payload.ChapterProgress,
        };
        if (payload.UpdateScore)
        {
            body["rating"] = payload.Score is decimal localScore and > 0 ? (int?)Math.Round((double)localScore * 20) : null;
        }

        if (payload.UpdateFinishDate)
        {
            body["finish_date"] = payload.FinishDate?.ToString("yyyy-MM-dd");
        }

        var (ok, statusCode, rawBody) = await SendLibraryRequestAsync(HttpMethod.Put, link.ExternalId, token, body, cancellationToken).ConfigureAwait(false);
        if (ok)
        {
            return (true, null);
        }

        if (statusCode == HttpStatusCode.NotFound)
        {
            (ok, statusCode, rawBody) = await SendLibraryRequestAsync(HttpMethod.Post, link.ExternalId, token, body, cancellationToken).ConfigureAwait(false);
            if (ok)
            {
                return (true, null);
            }
        }

        return (false, statusCode is { } code ? $"{(int)code}: {rawBody}" : rawBody);
    }

    private async Task<(bool Success, HttpStatusCode? StatusCode, string Body)> SendLibraryRequestAsync(HttpMethod method, string externalId, string token, object body, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, $"{ApiBase}/my/library/{externalId}")
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add("x-api-key", token);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            return (false, null, $"Network error: {ex.Message}");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return (true, response.StatusCode, string.Empty);
            }

            string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return (false, response.StatusCode, rawBody.Length > 300 ? rawBody[..300] + "..." : rawBody);
        }
    }

    public async Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        var result = await GetEntryOutcomeAsync(context, link, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.Value : null;
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.MangaBaka), CredentialKind.ApiKey);
        if (string.IsNullOrEmpty(token))
        {
            return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaBaka is not connected.");
        }

        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/my/library/{link.ExternalId}");
        request.Headers.Add("x-api-key", token);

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

            MangaBakaLibraryEntryResponse? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<MangaBakaLibraryEntryResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaBaka returned an invalid lookup response.");
            }

            var entry = parsed?.Data;
            if (entry?.State is null)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Missing();
            }

            decimal? score = entry.Rating is int rating and > 0 ? rating / 20m : null;
            DateOnly? finishDate = DateOnly.TryParse(entry.FinishDate, out var parsedDate) ? parsedDate : null;
            return TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(MangaBakaLibraryStateMapper.FromState(entry.State), entry.ProgressChapter, score, finishDate));
        }
    }
}

public static class MangaBakaLibraryStateMapper
{
    public static string ToState(ReadingStatus status) => status switch
    {
        ReadingStatus.Planned => "plan_to_read",
        ReadingStatus.Reading => "reading",
        ReadingStatus.Completed => "completed",
        ReadingStatus.Paused => "paused",
        ReadingStatus.Dropped => "dropped",
        ReadingStatus.ReReading => "rereading",
        _ => "considering",
    };

    public static ReadingStatus FromState(string? state) => state switch
    {
        "plan_to_read" => ReadingStatus.Planned,
        "reading" => ReadingStatus.Reading,
        "completed" => ReadingStatus.Completed,
        "paused" => ReadingStatus.Paused,
        "dropped" => ReadingStatus.Dropped,
        "rereading" => ReadingStatus.ReReading,
        "considering" => ReadingStatus.Unknown,
        _ => ReadingStatus.Unknown,
    };
}

internal sealed class MangaBakaLibraryEntryResponse
{
    [JsonPropertyName("data")]
    public MangaBakaLibraryEntryDto? Data { get; set; }
}

internal sealed class MangaBakaLibraryEntryDto
{
    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("progress_chapter")]
    public int? ProgressChapter { get; set; }

    [JsonPropertyName("rating")]
    public int? Rating { get; set; }

    [JsonPropertyName("finish_date")]
    public string? FinishDate { get; set; }
}
