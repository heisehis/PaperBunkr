namespace Paperbunkr.Data.Entities;

public class ReleaseCandidate
{
    public int Id { get; set; }

    public int WantedIssueId { get; set; }

    public WantedIssue? WantedIssue { get; set; }

    public string Title { get; set; } = string.Empty;

    public string DownloadUrl { get; set; } = string.Empty;

    public string? Guid { get; set; }

    public long SizeBytes { get; set; }

    public int Seeders { get; set; }

    public string? Indexer { get; set; }

    public double Score { get; set; }

    public bool IsPack { get; set; }

    public DateTime FoundAt { get; set; }
}
