namespace Paperbunkr.Data.Entities;

public class WantedIssue
{
    public int Id { get; set; }

    public int WatchedSeriesId { get; set; }

    public WatchedSeries? WatchedSeries { get; set; }

    public int ExternalIssueId { get; set; }

    public ComicProvider Provider { get; set; } = ComicProvider.ComicVine;

    public string IssueNumber { get; set; } = string.Empty;

    public string? Name { get; set; }

    public DateTime? StoreDate { get; set; }

    public string? CoverImageUrl { get; set; }

    public WantedIssueStatus Status { get; set; } = WantedIssueStatus.Wanted;

    public string? TorrentHash { get; set; }

    public int? IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string? GrabbedTitle { get; set; }

    public double? DownloadProgress { get; set; }

    public string? FailureReason { get; set; }

    public DateTime? ImportedAt { get; set; }

    public ScrapeStatus ScrapeStatus { get; set; } = ScrapeStatus.NotApplicable;

    public int ScrapeAttempts { get; set; }

    public DateTime? ScrapeLastAttemptAt { get; set; }

    public string? ScrapeError { get; set; }

    public bool ScrapeFailureIsTerminal { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastSearchedAt { get; set; }

    public List<ReleaseCandidate> Candidates { get; set; } = new();
}

public enum ScrapeStatus
{
    NotApplicable = 0,

    Pending = 1,

    Scraped = 2,

    Failed = 3,
}
