using System;
using System.Collections.Generic;
using System.Net;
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

public sealed class MangaDexTrackerAdapter : ITrackerSearchProvider, ITrackerAdapter, ITrackerDetailedPush
{
    private const string ApiBase = "https://api.mangadex.org";
    private const string TokenEndpoint = "https://auth.mangadex.org/realms/mangadex/protocol/openid-connect/token";

    private const string UserAgent = "Paperbunkr/1.0 (+https://github.com/paperbunkr/paperbunkr)";

    private readonly HttpClient _httpClient;

    public MangaDexTrackerAdapter(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public TrackingService Service => TrackingService.MangaDex;

    public Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken) =>
        MangaDexMetadataProvider.Shared.SearchAsync(query, cancellationToken);

    public async Task<bool> CompleteConnectAsync(PaperbunkrDbContext context, string clientId, string clientSecret, string username, string password, CancellationToken cancellationToken) =>
        (await CompleteConnectDetailedAsync(context, clientId, clientSecret, username, password, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> CompleteConnectDetailedAsync(PaperbunkrDbContext context, string clientId, string clientSecret, string username, string password, CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = username,
            ["password"] = password,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
        };

        var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint) { Content = new FormUrlEncodedContent(form) };
        request.Headers.UserAgent.ParseAdd(UserAgent);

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
                return (false, DescribeError(response.StatusCode, rawBody));
            }

            MangaDexOAuthResponse? token;
            try
            {
                token = JsonSerializer.Deserialize<MangaDexOAuthResponse>(rawBody);
            }
            catch (JsonException)
            {
                return (false, $"Unexpected response body: {Truncate(rawBody)}");
            }

            if (string.IsNullOrEmpty(token?.AccessToken))
            {
                return (false, $"Response had no access_token: {Truncate(rawBody)}");
            }

            CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken, token.AccessToken);
            if (!string.IsNullOrEmpty(token.RefreshToken))
            {
                CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthRefreshToken, token.RefreshToken);
            }

            return (true, null);
        }
    }

    private static string DescribeError(HttpStatusCode statusCode, string rawBody)
    {
        try
        {
            var error = JsonSerializer.Deserialize<MangaDexOAuthErrorResponse>(rawBody);
            if (error?.Error is not null)
            {
                return $"{(int)statusCode} {error.Error}: {error.ErrorDescription ?? "(no description)"}";
            }
        }
        catch (JsonException)
        {
        }

        return $"{(int)statusCode}: {Truncate(rawBody)}";
    }

    private static string Truncate(string value) => value.Length > 300 ? value[..300] + "..." : value;

    public async Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken) =>
        (await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false)).Success;

    public async Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token))
        {
            return (false, "Not connected - no access token saved.");
        }

        (bool ok, string? error, string? refreshedToken) = await TryPushOnceAsync(context, link, payload, token, cancellationToken).ConfigureAwait(false);
        if (!ok && refreshedToken is not null)
        {
            CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken, refreshedToken);
            token = refreshedToken;
            (ok, error, _) = await TryPushOnceAsync(context, link, payload, refreshedToken, cancellationToken).ConfigureAwait(false);
        }

        if (!ok)
        {
            return (false, error);
        }

        if (!payload.UpdateScore)
        {
            return (true, null);
        }

        var (ratingOk, ratingError) = await PushRatingAsync(context, link, payload.Score, token, cancellationToken).ConfigureAwait(false);
        return ratingOk ? (true, null) : (false, ratingError);
    }

    private async Task<(bool Success, string? ErrorDetail)> PushRatingAsync(PaperbunkrDbContext context, TrackingLink link, decimal? localScore, string accessToken, CancellationToken cancellationToken)
    {
        bool hasScore = localScore is decimal s and > 0;
        var request = hasScore
            ? new HttpRequestMessage(HttpMethod.Post, $"{ApiBase}/rating/{link.ExternalId}")
              {
                  Content = JsonContent.Create(new { rating = Math.Clamp((int)Math.Round((double)localScore!.Value * 2), 1, 10) }),
              }
            : new HttpRequestMessage(HttpMethod.Delete, $"{ApiBase}/rating/{link.ExternalId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.UserAgent.ParseAdd(UserAgent);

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

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                string? refreshed = await TryRefreshAccessTokenAsync(context, cancellationToken).ConfigureAwait(false);
                if (refreshed is null)
                {
                    return (false, "Session expired and refresh failed - reconnect MangaDex in Preferences.");
                }

                CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken, refreshed);
                return await PushRatingAsync(context, link, localScore, refreshed, cancellationToken).ConfigureAwait(false);
            }

            string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return (false, DescribeError(response.StatusCode, rawBody));
        }
    }

    private async Task<(bool Success, string? ErrorDetail, string? RefreshedTokenToRetryWith)> TryPushOnceAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, string accessToken, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiBase}/manga/{link.ExternalId}/status")
        {
            Content = JsonContent.Create(new { status = MangaDexStatusMapper.ToStatus(payload.Status) }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.UserAgent.ParseAdd(UserAgent);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            return (false, $"Network error: {ex.Message}", null);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return (true, null, null);
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                string? refreshed = await TryRefreshAccessTokenAsync(context, cancellationToken).ConfigureAwait(false);
                if (refreshed is not null)
                {
                    return (false, null, refreshed);
                }

                return (false, "Session expired and refresh failed - reconnect MangaDex in Preferences.", null);
            }

            string rawBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return (false, DescribeError(response.StatusCode, rawBody), null);
        }
    }

    public async Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        var result = await GetEntryOutcomeAsync(context, link, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.Value : null;
    }

    public async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        string? token = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken);
        if (string.IsNullOrEmpty(token))
        {
            return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaDex is not connected.");
        }

        var (result, unauthorized) = await TryGetOnceOutcomeAsync(link, token, cancellationToken).ConfigureAwait(false);
        if (unauthorized)
        {
            string? refreshed = await TryRefreshAccessTokenAsync(context, cancellationToken).ConfigureAwait(false);
            if (refreshed is null)
            {
                return TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaDex authorization expired; reconnect the tracker.");
            }

            CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken, refreshed);
            token = refreshed;
            (result, _) = await TryGetOnceOutcomeAsync(link, refreshed, cancellationToken).ConfigureAwait(false);
        }

        if (!result.Succeeded || result.Value is not { } entry)
        {
            return result;
        }

        decimal? score = await FetchRatingAsync(link, token, cancellationToken).ConfigureAwait(false);
        return TrackerOperationResult<TrackerRemoteEntry>.Success(entry with { Score = score });
    }

    private async Task<(TrackerOperationResult<TrackerRemoteEntry> Result, bool Unauthorized)> TryGetOnceOutcomeAsync(TrackingLink link, string accessToken, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/manga/{link.ExternalId}/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return (TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaDex access token expired."), true);
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return (TrackerOperationClassifier.FromHttpFailure<TrackerRemoteEntry>(response, body, notFoundMeansMissing: true), false);
            }
            var parsed = await response.Content.ReadFromJsonAsync<MangaDexStatusResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            return parsed?.Status is null
                ? (TrackerOperationResult<TrackerRemoteEntry>.Missing(), false)
                : (TrackerOperationResult<TrackerRemoteEntry>.Success(new TrackerRemoteEntry(MangaDexStatusMapper.FromStatus(parsed.Status), ChapterProgress: null)), false);
        }
        catch (HttpRequestException ex) { return (TrackerOperationClassifier.FromNetworkFailure<TrackerRemoteEntry>(ex), false); }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { return (TrackerOperationClassifier.Timeout<TrackerRemoteEntry>(), false); }
        catch (JsonException) { return (TrackerOperationResult<TrackerRemoteEntry>.Permanent("MangaDex returned an invalid tracker entry response."), false); }
    }

    private async Task<decimal?> FetchRatingAsync(TrackingLink link, string accessToken, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/rating?manga[]={link.ExternalId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.UserAgent.ParseAdd(UserAgent);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var parsed = await response.Content.ReadFromJsonAsync<MangaDexRatingResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            var rating = parsed?.Ratings?.TryGetValue(link.ExternalId, out var entry) == true ? entry : null;
            return rating?.Rating is int r and > 0 ? r / 2m : null;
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

    private async Task<(TrackerRemoteEntry? Entry, bool Unauthorized)> TryGetOnceAsync(TrackingLink link, string accessToken, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/manga/{link.ExternalId}/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.UserAgent.ParseAdd(UserAgent);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return (null, true);
            }

            if (!response.IsSuccessStatusCode)
            {
                return (null, false);
            }

            var parsed = await response.Content.ReadFromJsonAsync<MangaDexStatusResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            var result = parsed?.Status is null ? null : new TrackerRemoteEntry(MangaDexStatusMapper.FromStatus(parsed.Status), ChapterProgress: null);
            return (result, false);
        }
        catch (HttpRequestException)
        {
            return (null, false);
        }
        catch (JsonException)
        {
            return (null, false);
        }
    }

    private async Task<string?> TryRefreshAccessTokenAsync(PaperbunkrDbContext context, CancellationToken cancellationToken)
    {
        string? refreshToken = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthRefreshToken);
        string? clientId = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthClientId);
        string? clientSecret = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthClientSecret);
        if (string.IsNullOrEmpty(refreshToken) || string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
        {
            return null;
        }

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
        };

        var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint) { Content = new FormUrlEncodedContent(form) };
        request.Headers.UserAgent.ParseAdd(UserAgent);

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var token = await response.Content.ReadFromJsonAsync<MangaDexOAuthResponse>(cancellationToken: cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(token?.AccessToken))
            {
                return null;
            }

            CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken, token.AccessToken);
            if (!string.IsNullOrEmpty(token.RefreshToken))
            {
                CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthRefreshToken, token.RefreshToken);
            }

            return token.AccessToken;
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
}

public static class MangaDexStatusMapper
{
    public static string ToStatus(ReadingStatus status) => status switch
    {
        ReadingStatus.Reading => "reading",
        ReadingStatus.Planned => "plan_to_read",
        ReadingStatus.Completed => "completed",
        ReadingStatus.Paused => "on_hold",
        ReadingStatus.Dropped => "dropped",
        ReadingStatus.ReReading => "re_reading",
        _ => "plan_to_read",
    };

    public static ReadingStatus FromStatus(string? status) => status switch
    {
        "reading" => ReadingStatus.Reading,
        "plan_to_read" => ReadingStatus.Planned,
        "completed" => ReadingStatus.Completed,
        "on_hold" => ReadingStatus.Paused,
        "dropped" => ReadingStatus.Dropped,
        "re_reading" => ReadingStatus.ReReading,
        _ => ReadingStatus.Unknown,
    };
}

internal sealed class MangaDexOAuthResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; set; }
}

internal sealed class MangaDexOAuthErrorResponse
{
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("error_description")]
    public string? ErrorDescription { get; set; }
}

internal sealed class MangaDexStatusResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

internal sealed class MangaDexRatingResponse
{
    [JsonPropertyName("ratings")]
    public Dictionary<string, MangaDexRatingEntryDto>? Ratings { get; set; }
}

internal sealed class MangaDexRatingEntryDto
{
    [JsonPropertyName("rating")]
    public int? Rating { get; set; }
}
