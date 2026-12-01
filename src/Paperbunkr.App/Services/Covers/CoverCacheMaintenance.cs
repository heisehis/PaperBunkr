namespace Paperbunkr.App.Services.Covers;

public static class CoverCacheMaintenance
{
    public static void PurgeForRebuild()
    {
        CoverCacheAttic.AtticEverything(CoverThumbnailPaths.ThumbnailDirectory, CoverThumbnailPaths.AtticDirectory);
        CoverCacheAttic.AtticEverything(BookCoverThumbnailPaths.ThumbnailDirectory, BookCoverThumbnailPaths.AtticDirectory);
        CoverImageCache.Clear();
        BookCoverImageCache.Clear();
        CoverCacheState.NewGeneration();
    }

    public static void DeferRebuildPurge() => CoverCacheState.MarkRebuildPending();
}
