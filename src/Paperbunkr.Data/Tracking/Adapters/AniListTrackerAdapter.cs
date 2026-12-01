using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tracking.Adapters;

public sealed class AniListTrackerAdapter : ITrackerAdapter, ITrackerDetailedPush
{
    private const string Endpoint = "https://graphql.anilist.co";
    private const string AuthorizeEndpoint = "https://anilist.co/api/v2/oauth/authorize";

    private const string SaveMediaListEntryMutation = """
        mutation ($mediaId: Int, $status: MediaListStatus, $progress: Int, $progressVolumes: Int, $score: Float, $completedAt: FuzzyDateInput) {
          SaveMediaListEntry(mediaId: $mediaId, status: $status, progress: $progress, progressVolumes: $progressVolumes, score: $score, completedAt: $completedAt) {
            id
          }
        }
        """;

    private const string GetScoreFormatQuery = "query { Viewer { mediaListOptions { scoreFormat } } }";

    private const string GetMediaListEntryQuery = """
        query ($mediaId: Int) {
          Media(id: $mediaId) {
            mediaListEntry {
              status
              progress
              score
              completedAt { year month day }
            }
          }
        }
        """;

    private readonly HttpClient _httpClient;

    public AniListTrackerAdapter(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public TrackingService Service => TrackingService.AniList;

    public static string BuildAuthorizationUrl(string clientId) =>
        $"{AuthorizeEndpoint}?client_id={Uri.EscapeDataString(clientId)}&response_type=token";

    public static void CompleteConnect(PaperbunkrDbContext context, string accessToken) =>
        CredentialStore.Set(context, nameof(TrackingService.AniList), CredentialKind.OAuthAccessToken, TrackerCredentialSanitizer.SanitizeFragmentToken(accessToken));

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? accessToken = CredentialStore.Get(context, nameof(TrackingService.AniList), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(accessToken))
        {
            return (false, "Not connected - no access token saved.");
        }

        if (!int.TryParse(link.ExternalId, out int mediaId))
        {
            return (false, $"Invalid AniList media id: {link.ExternalId}");
        }

        string status = AniListStatusMapper.ToMediaListStatus(payload.Status);

        var variables = new Dictionary<string, object?> { ["mediaId"] = mediaId, ["status"] = status };
        if (payload.ChapterProgress is int progress)
        {
            variables["progress"] = progress;
        }
        if (payload.VolumeProgress is int volumes)
        {
            variables["progressVolumes"] = volumes;
        }
        if (payload.UpdateScore)
        {
            double score = 0;
            if (payload.Score is decimal localScore and > 0)
            {
                string format = await GetScoreFormatAsync(accessToken, cancellationToken).ConfigureAwait(false);
                score = AniListScoreFormatMapper.ToAniListScore(localScore, format);
            }

            variables["score"] = score;
        }

        if (payload.UpdateFinishDate)
        {
            variables["completedAt"] = payload.FinishDate is DateOnly date
                ? new { year = date.Year, month = date.Month, day = date.Day }
                : new { year = (int?)null, month = (int?)null, day = (int?)null };
        }

        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { query = SaveMediaListEntryMutation, variables }),
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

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
            string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return (false, $"{(int)response.StatusCode}: {rawBody}");
            }

            try
            {
                var parsed = System.Text.Json.JsonSerializer.Deserialize<AniListMutationResponse>(rawBody);
                return parsed?.Errors is { Count: > 0 }
                    ? (false, rawBody)
                    : (true, null);
            }
            catch (System.Text.Json.JsonException)
            {
                return (false, $"Unexpected response body: {rawBody}");
            }
        }
    }

    private async Task<string> GetScoreFormatAsync(string accessToken, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { query = GetScoreFormatQuery, variables = new { } }),
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return "POINT_10";
            }

            var parsed = await response.Content.ReadFromJsonAsync<AniListScoreFormatResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            return parsed?.Data?.Viewer?.MediaListOptions?.ScoreFormat ?? "POINT_10";
        }
        catch (HttpRequestException)
        {
            return "POINT_10";
        }
        catch (System.Text.Json.JsonException)
        {
            return "POINT_10";
        }
    }

    public async Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        var result = await GetEntryOutcomeAsync(context, link, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.Value : null;
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? accessToken = CredentialStore.Get(context, nameof(TrackingService.AniList), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(accessToken) || !int.TryParse(link.ExternalId, out int mediaId))
        {
            return TrackerOperationResult<TrackerRemoteEntry>.Permanent("AniList is not connected or the media id is invalid.");
        }

        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { query = GetMediaListEntryQuery, variables = new { mediaId } }),
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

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
                return TrackerOperationClassifier.FromHttpFailure<TrackerRemoteEntry>(response, body);
            }

            AniListMediaListEntryResponse? parsed;
            try
            {
                parsed = await response.Content
                    .ReadFromJsonAsync<AniListMediaListEntryResponse>(cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (System.Text.Json.JsonException)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("AniList returned an invalid lookup response.");
            }

            if (parsed?.Errors is { Count: > 0 })
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("AniList rejected the lookup request.");
            }

            var entry = parsed?.Data?.Media?.MediaListEntry;
            if (entry is null)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Missing();
            }

            decimal? score = null;
            if (entry.Score is double raw and > 0)
            {
                string format = await GetScoreFormatAsync(accessToken, cancellationToken).ConfigureAwait(false);
                score = AniListScoreFormatMapper.FromAniListScore(raw, format);
            }

            DateOnly? finishDate = entry.CompletedAt is { Year: int y, Month: int m, Day: int d } ? new DateOnly(y, m, d) : null;

            return TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(AniListStatusMapper.FromMediaListStatus(entry.Status), entry.Progress, score, finishDate));
        }
    }
}

public static class AniListStatusMapper
{
    public static string ToMediaListStatus(ReadingStatus status) => status switch
    {
        ReadingStatus.Planned => "PLANNING",
        ReadingStatus.Reading => "CURRENT",
        ReadingStatus.Completed => "COMPLETED",
        ReadingStatus.Paused => "PAUSED",
        ReadingStatus.Dropped => "DROPPED",
        ReadingStatus.ReReading => "REPEATING",
        _ => "PLANNING",
    };

    public static ReadingStatus FromMediaListStatus(string? status) => status switch
    {
        "PLANNING" => ReadingStatus.Planned,
        "CURRENT" => ReadingStatus.Reading,
        "COMPLETED" => ReadingStatus.Completed,
        "PAUSED" => ReadingStatus.Paused,
        "DROPPED" => ReadingStatus.Dropped,
        "REPEATING" => ReadingStatus.ReReading,
        _ => ReadingStatus.Unknown,
    };
}

internal sealed class AniListMutationResponse
{
    [JsonPropertyName("errors")]
    public System.Collections.Generic.List<object>? Errors { get; set; }
}

internal sealed class AniListMediaListEntryResponse
{
    [JsonPropertyName("data")]
    public AniListMediaListEntryData? Data { get; set; }

    [JsonPropertyName("errors")]
    public System.Collections.Generic.List<object>? Errors { get; set; }
}

internal sealed class AniListMediaListEntryData
{
    [JsonPropertyName("Media")]
    public AniListMediaListEntryMedia? Media { get; set; }
}

internal sealed class AniListMediaListEntryMedia
{
    [JsonPropertyName("mediaListEntry")]
    public AniListMediaListEntryDto? MediaListEntry { get; set; }
}

internal sealed class AniListMediaListEntryDto
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("progress")]
    public int? Progress { get; set; }

    [JsonPropertyName("score")]
    public double? Score { get; set; }

    [JsonPropertyName("completedAt")]
    public AniListFuzzyDateDto? CompletedAt { get; set; }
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

internal sealed class AniListScoreFormatResponse
{
    [JsonPropertyName("data")]
    public AniListScoreFormatData? Data { get; set; }
}

internal sealed class AniListScoreFormatData
{
    [JsonPropertyName("Viewer")]
    public AniListViewerDto? Viewer { get; set; }
}

internal sealed class AniListViewerDto
{
    [JsonPropertyName("mediaListOptions")]
    public AniListMediaListOptionsDto? MediaListOptions { get; set; }
}

internal sealed class AniListMediaListOptionsDto
{
    [JsonPropertyName("scoreFormat")]
    public string? ScoreFormat { get; set; }
}

public static class AniListScoreFormatMapper
{
    public static double ToAniListScore(decimal localScore0To5, string format) => format switch
    {
        "POINT_100" => (double)localScore0To5 * 20,
        "POINT_10_DECIMAL" => (double)localScore0To5 * 2,
        "POINT_10" => Math.Round((double)localScore0To5 * 2),
        "POINT_5" => Math.Round((double)localScore0To5),
        "POINT_3" => Math.Round((double)localScore0To5 / 5 * 3),
        _ => Math.Round((double)localScore0To5 * 2),
    };

    public static decimal FromAniListScore(double aniListScore, string format) => format switch
    {
        "POINT_100" => (decimal)(aniListScore / 20),
        "POINT_10_DECIMAL" or "POINT_10" => (decimal)(aniListScore / 2),
        "POINT_5" => (decimal)aniListScore,
        "POINT_3" => (decimal)(aniListScore / 3 * 5),
        _ => (decimal)(aniListScore / 2),
    };
}
