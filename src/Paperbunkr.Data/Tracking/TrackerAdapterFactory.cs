using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Tracking.Adapters;

namespace Paperbunkr.Data.Tracking;

public static class TrackerAdapterFactory
{
    public static readonly TrackingService[] SupportedServices =
    {
        TrackingService.AniList, TrackingService.MyAnimeList, TrackingService.Shikimori, TrackingService.Bangumi, TrackingService.MangaBaka,
        TrackingService.MangaUpdates, TrackingService.Kitsu, TrackingService.MangaDex,
    };

    public static bool IsSupported(TrackingService service) => System.Array.IndexOf(SupportedServices, service) >= 0;

    public static bool IsConnected(PaperbunkrDbContext context, TrackingService service) => service switch
    {
        TrackingService.AniList => CredentialStore.HasCredentials(context, nameof(TrackingService.AniList), CredentialKind.OAuthAccessToken),
        TrackingService.MyAnimeList => CredentialStore.HasCredentials(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthAccessToken),
        TrackingService.Shikimori => CredentialStore.HasCredentials(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthAccessToken),
        TrackingService.Bangumi => CredentialStore.HasCredentials(context, nameof(TrackingService.Bangumi), CredentialKind.ApiKey),
        TrackingService.MangaBaka => CredentialStore.HasCredentials(context, nameof(TrackingService.MangaBaka), CredentialKind.ApiKey),
        TrackingService.MangaUpdates => CredentialStore.HasCredentials(context, nameof(TrackingService.MangaUpdates), CredentialKind.OAuthAccessToken),
        TrackingService.Kitsu => CredentialStore.HasCredentials(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken),
        TrackingService.MangaDex => CredentialStore.HasCredentials(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken),
        _ => false,
    };

    public static ITrackerAdapter? CreateAdapter(TrackingService service) => service switch
    {
        TrackingService.AniList => new AniListTrackerAdapter(AniListHttpClient.Shared),
        TrackingService.MyAnimeList => new MyAnimeListTrackerAdapter(TrackerHttpClients.MyAnimeList, clientId: null),
        TrackingService.Shikimori => new ShikimoriTrackerAdapter(TrackerHttpClients.Shikimori),
        TrackingService.Bangumi => new BangumiTrackerAdapter(TrackerHttpClients.Bangumi),
        TrackingService.MangaBaka => new MangaBakaTrackerAdapter(MangaBakaHttpClient.Shared),
        TrackingService.MangaUpdates => new MangaUpdatesTrackerAdapter(TrackerHttpClients.MangaUpdates),
        TrackingService.Kitsu => new KitsuTrackerAdapter(TrackerHttpClients.Kitsu, accessToken: null),
        TrackingService.MangaDex => new MangaDexTrackerAdapter(TrackerHttpClients.MangaDex),
        _ => null,
    };

    public static async Task<(bool Success, string? ErrorDetail)> PushDetailedAsync(ITrackerAdapter adapter, PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        if (adapter is ITrackerClassifiedPush classified)
        {
            var result = await classified.PushEntryClassifiedAsync(context, link, payload, cancellationToken).ConfigureAwait(false);
            return (result.Succeeded, result.ErrorDetail);
        }

        if (adapter is ITrackerDetailedPush detailed)
        {
            return await detailed.PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false);
        }

        bool ok = await adapter.PushEntryAsync(context, link, payload, cancellationToken).ConfigureAwait(false);
        return (ok, ok ? null : "Push failed.");
    }

    public static async Task<TrackerOperationResult<bool>> PushClassifiedAsync(ITrackerAdapter adapter, PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        if (adapter is ITrackerClassifiedPush classified)
        {
            return await classified.PushEntryClassifiedAsync(context, link, payload, cancellationToken).ConfigureAwait(false);
        }

        var (success, error) = await PushDetailedAsync(adapter, context, link, payload, cancellationToken).ConfigureAwait(false);
        return success ? TrackerOperationResult<bool>.Success(true) : TrackerOperationResult<bool>.Permanent(error ?? "Push failed.");
    }
}
