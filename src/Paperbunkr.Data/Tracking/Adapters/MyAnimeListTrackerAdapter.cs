using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tracking.Adapters;

public sealed class MyAnimeListTrackerAdapter : ITrackerSearchProvider, ITrackerAdapter, ITrackerDetailedPush
{
    private const string ApiBase = "https://api.myanimelist.net/v2";
    private const string AuthorizeEndpoint = "https://myanimelist.net/v1/oauth2/authorize";
    private const string TokenEndpoint = "https://myanimelist.net/v1/oauth2/token";

    private const string RedirectUri = "http://localhost:48197/callback";

    private readonly HttpClient _httpClient;
    private readonly string? _clientId;

    public MyAnimeListTrackerAdapter(HttpClient httpClient, string? clientId)
    {
        _httpClient = httpClient;
        _clientId = clientId;
    }

    public TrackingService Service => TrackingService.MyAnimeList;

    public static string GenerateCodeVerifier()
    {
        const string unreserved = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~";
        var bytes = RandomNumberGenerator.GetBytes(96);
        return new string(bytes.Select(b => unreserved[b % unreserved.Length]).ToArray());
    }

    public static string BuildAuthorizationUrl(string clientId, string codeVerifier) =>
        $"{AuthorizeEndpoint}?response_type=code&client_id={Uri.EscapeDataString(clientId)}" +
        $"&code_challenge={Uri.EscapeDataString(codeVerifier)}&code_challenge_method=plain" +
        $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}";

    public async Task<bool> CompleteConnectAsync(PaperbunkrDbContext context, string clientId, string codeVerifier, string pastedCode, CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["code"] = pastedCode,
            ["code_verifier"] = codeVerifier,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = RedirectUri,
        };

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(TokenEndpoint, new FormUrlEncodedContent(form), cancellationToken).ConfigureAwait(false);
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

            MalTokenResponse? token;
            try
            {
                token = await response.Content.ReadFromJsonAsync<MalTokenResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return false;
            }

            if (string.IsNullOrEmpty(token?.AccessToken))
            {
                return false;
            }

            CredentialStore.Set(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthAccessToken, token.AccessToken);
            if (!string.IsNullOrEmpty(token.RefreshToken))
            {
                CredentialStore.Set(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthRefreshToken, token.RefreshToken);
            }

            return true;
        }
    }

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_clientId) || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<MetadataSearchResult>();
        }

        var request = new HttpRequestMessage(HttpMethod.Get,
            $"{ApiBase}/manga?q={Uri.EscapeDataString(query)}&fields=id,title&limit=10");
        request.Headers.Add("X-MAL-CLIENT-ID", _clientId);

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

            MalSearchResponse? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<MalSearchResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                throw new MetadataProviderUnavailableException();
            }

            var data = parsed?.Data ?? throw new MetadataProviderUnavailableException();

            return data
                .Where(d => d.Node is not null)
                .Select(d => new MetadataSearchResult(
                    d.Node!.Id.ToString(),
                    d.Node.Title ?? string.Empty,
                    $"https://myanimelist.net/manga/{d.Node.Id}"))
                .ToList();
        }
    }

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? accessToken = CredentialStore.Get(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(accessToken))
        {
            return (false, "Not connected - no access token saved.");
        }

        var (status, isRereading) = MyAnimeListStatusMapper.ToListStatus(payload.Status);
        var form = new Dictionary<string, string> { ["status"] = status, ["is_rereading"] = isRereading ? "true" : "false" };
        if (payload.ChapterProgress is int chapters)
        {
            form["num_chapters_read"] = chapters.ToString();
        }

        if (payload.VolumeProgress is int volumes)
        {
            form["num_volumes_read"] = volumes.ToString();
        }

        if (payload.UpdateScore)
        {
            int malScore = payload.Score is decimal localScore and > 0 ? Math.Clamp((int)Math.Round((double)localScore * 2), 1, 10) : 0;
            form["score"] = malScore.ToString();
        }

        if (payload.UpdateFinishDate && payload.FinishDate is DateOnly date)
        {
            form["finish_date"] = date.ToString("yyyy-MM-dd");
        }

        var request = new HttpRequestMessage(HttpMethod.Put, $"{ApiBase}/manga/{link.ExternalId}/my_list_status")
        {
            Content = new FormUrlEncodedContent(form),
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
        var result = await GetEntryOutcomeAsync(context, link, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.Value : null;
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? accessToken = CredentialStore.Get(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(accessToken))
        {
            return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MyAnimeList is not connected.");
        }

        var request = new HttpRequestMessage(HttpMethod.Get,
            $"{ApiBase}/manga/{link.ExternalId}?fields=my_list_status{{status,num_chapters_read,is_rereading,score,finish_date}}");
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
                return TrackerOperationClassifier.FromHttpFailure<TrackerRemoteEntry>(response, body, notFoundMeansMissing: true);
            }

            MalListItemDto? parsed;
            try
            {
                parsed = await response.Content.ReadFromJsonAsync<MalListItemDto>(cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MyAnimeList returned an invalid lookup response.");
            }

            var status = parsed?.MyListStatus;
            if (status is null)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Missing();
            }

            var readingStatus = status.IsRereading ? ReadingStatus.ReReading : MyAnimeListStatusMapper.FromListStatus(status.Status);
            decimal? score = status.Score is int malScore and > 0 ? malScore / 2m : null;
            DateOnly? finishDate = DateOnly.TryParse(status.FinishDate, out var parsedDate) ? parsedDate : null;
            return TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(readingStatus, (int?)status.NumChaptersRead, score, finishDate));
        }
    }
}

public static class MyAnimeListStatusMapper
{
    public static (string Status, bool IsRereading) ToListStatus(ReadingStatus status) => status switch
    {
        ReadingStatus.Planned => ("plan_to_read", false),
        ReadingStatus.Reading => ("reading", false),
        ReadingStatus.Completed => ("completed", false),
        ReadingStatus.Paused => ("on_hold", false),
        ReadingStatus.Dropped => ("dropped", false),
        ReadingStatus.ReReading => ("reading", true),
        _ => ("plan_to_read", false),
    };

    public static ReadingStatus FromListStatus(string? status) => status switch
    {
        "plan_to_read" => ReadingStatus.Planned,
        "reading" => ReadingStatus.Reading,
        "completed" => ReadingStatus.Completed,
        "on_hold" => ReadingStatus.Paused,
        "dropped" => ReadingStatus.Dropped,
        _ => ReadingStatus.Unknown,
    };
}

internal sealed class MalTokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; set; }
}

internal sealed class MalListItemDto
{
    [JsonPropertyName("my_list_status")]
    public MalListItemStatusDto? MyListStatus { get; set; }
}

internal sealed class MalListItemStatusDto
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("num_chapters_read")]
    public double NumChaptersRead { get; set; }

    [JsonPropertyName("is_rereading")]
    public bool IsRereading { get; set; }

    [JsonPropertyName("score")]
    public int? Score { get; set; }

    [JsonPropertyName("finish_date")]
    public string? FinishDate { get; set; }
}

internal sealed class MalSearchResponse
{
    [JsonPropertyName("data")]
    public List<MalSearchDataEntry>? Data { get; set; }
}

internal sealed class MalSearchDataEntry
{
    [JsonPropertyName("node")]
    public MalMangaNode? Node { get; set; }
}

internal sealed class MalMangaNode
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }
}
