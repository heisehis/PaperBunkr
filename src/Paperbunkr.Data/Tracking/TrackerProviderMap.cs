using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tracking;

public static class TrackerProviderMap
{
    public static TrackingService? ToTrackingService(ExternalMetadataProvider provider) => provider switch
    {
        ExternalMetadataProvider.AniList => TrackingService.AniList,
        ExternalMetadataProvider.MyAnimeList => TrackingService.MyAnimeList,
        ExternalMetadataProvider.MangaDex => TrackingService.MangaDex,
        ExternalMetadataProvider.MangaBaka => TrackingService.MangaBaka,
        ExternalMetadataProvider.MangaUpdates => TrackingService.MangaUpdates,
        ExternalMetadataProvider.Kitsu => TrackingService.Kitsu,
        ExternalMetadataProvider.Shikimori => TrackingService.Shikimori,
        _ => null,
    };

    public static ExternalMetadataProvider? ToMetadataProvider(TrackingService service) => service switch
    {
        TrackingService.AniList => ExternalMetadataProvider.AniList,
        TrackingService.MyAnimeList => ExternalMetadataProvider.MyAnimeList,
        TrackingService.MangaDex => ExternalMetadataProvider.MangaDex,
        TrackingService.MangaBaka => ExternalMetadataProvider.MangaBaka,
        TrackingService.MangaUpdates => ExternalMetadataProvider.MangaUpdates,
        TrackingService.Kitsu => ExternalMetadataProvider.Kitsu,
        TrackingService.Shikimori => ExternalMetadataProvider.Shikimori,
        _ => null,
    };
}
