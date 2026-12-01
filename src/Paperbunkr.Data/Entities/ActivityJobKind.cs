namespace Paperbunkr.Data.Entities;

public enum ActivityJobKind
{
    LibraryScan,
    LibraryVerify,
    BookScan,
    GenerateCovers,
    SyncMetadata,
    TrackerFetch,

    Scrape,
    Import,
    Update,
    Migration,

    Upkeep,
    Other,

    Acquisition,

    Plugin,

    RemoteSync,

    Sharing,
}
