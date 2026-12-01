namespace Paperbunkr.Data.Entities;

public enum MetronSyncKind
{
    PullListSeries = 0,

    CollectionItem = 1,

    WishListItem = 2,

    ImportedRead = 3,
}

public enum MetronSyncState
{
    Synced = 0,

    RemovedRemotely = 1,

    Acquired = 2,

    Rejected = 3,
}

public class MetronSyncLink
{
    public int Id { get; set; }

    public MetronSyncKind Kind { get; set; }

    public int LocalId { get; set; }

    public int RemoteId { get; set; }

    public MetronSyncState State { get; set; }

    public int? PushedRating { get; set; }

    public DateTime SyncedAt { get; set; }
}
