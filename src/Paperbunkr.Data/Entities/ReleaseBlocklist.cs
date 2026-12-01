namespace Paperbunkr.Data.Entities;

public enum BlocklistReason
{
    UserRejected,

    DownloadFailed,

    Corrupt,

    PasswordProtected,

    Unreadable,
}

public class ReleaseBlocklist
{
    public int Id { get; set; }

    public string ReleaseName { get; set; } = string.Empty;

    public string? TorrentHash { get; set; }

    public BlocklistReason Reason { get; set; }

    public string? Detail { get; set; }

    public DateTime CreatedAt { get; set; }
}
