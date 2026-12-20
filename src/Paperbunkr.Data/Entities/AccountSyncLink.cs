namespace Paperbunkr.Data.Entities;

public enum AccountSyncKind
{
    ReadIssue = 0,
    CollectionCopy = 1,
    WishListIssue = 2,
    PullListSeries = 3,
}

public enum AccountSyncState
{
    Synced = 0,
    Rejected = 1,
}

public sealed class AccountSyncLink
{
    public int Id { get; set; }

    public ComicProvider Provider { get; set; }

    public AccountSyncKind Kind { get; set; }

    public int LocalId { get; set; }

    public string RemoteId { get; set; } = string.Empty;

    public AccountSyncState State { get; set; }

    public float? PushedRating { get; set; }

    public DateTime SyncedAt { get; set; }
}
