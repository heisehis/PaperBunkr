namespace Paperbunkr.Daemon.Events;

public enum DaemonAlertSeverity
{
    Info,
    Warning,
    Error,
}

public abstract record DaemonEvent
{
    public DateTimeOffset At { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record CycleStartedEvent(bool Manual) : DaemonEvent;

public sealed record CycleProgressEvent(int Done, int Total, string? Detail) : DaemonEvent;

public sealed record CycleCompletedEvent(string Summary, int IssuesSearched, int CandidatesFound) : DaemonEvent;

public sealed record CycleFailedEvent(string Message) : DaemonEvent;

public sealed record CandidatesFoundEvent(int WantedIssueId, string Label, int Count) : DaemonEvent;

public sealed record DaemonAlertEvent(string Key, DaemonAlertSeverity Severity, string Title, string? Detail) : DaemonEvent;

public sealed record DaemonAlertClearedEvent(string Key) : DaemonEvent;

public sealed record IssueSnatchedEvent(int WantedIssueId, string Label, string ReleaseTitle, bool Automatic) : DaemonEvent;

public sealed record DownloadProgressEvent(int WantedIssueId, string Label, double Progress, long BytesPerSecond, TimeSpan? Eta) : DaemonEvent;

public sealed record DownloadsChangedEvent(int Active, double AverageProgress, string? Detail) : DaemonEvent;

public sealed record IssueImportedEvent(int WantedIssueId, string Label, string Path) : DaemonEvent;

public sealed record IssueFailedEvent(int WantedIssueId, string Label, string Reason) : DaemonEvent;

public sealed record IssueScrapedEvent(int WantedIssueId, string Label, int FieldsChanged) : DaemonEvent;

public sealed record IssueScrapeFailedEvent(int WantedIssueId, string Label, string Reason, bool WillRetry) : DaemonEvent;

public sealed record NewReleasesEvent(int Count, IReadOnlyList<string> Labels) : DaemonEvent;
