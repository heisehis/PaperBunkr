namespace Paperbunkr.Data.Entities;

public enum OpdsTarget
{
    Comics,
    Books,
}

public enum OpdsDownloadJobStatus
{
    Queued,
    Running,
    Paused,
    Failed,
    Done,
    Cancelled,
}

public class OpdsDownloadJob
{
    public int Id { get; set; }

    public int CatalogId { get; set; }

    public string EntryId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string EntryJson { get; set; } = string.Empty;

    public string LinkHref { get; set; } = string.Empty;

    public string? LinkType { get; set; }

    public OpdsTarget Target { get; set; }

    public OpdsDownloadJobStatus Status { get; set; }

    public string? PartPath { get; set; }

    public string? FilePath { get; set; }

    public long BytesDone { get; set; }

    public long? BytesTotal { get; set; }

    public int Attempts { get; set; }

    public DateTime? NextAttemptUtc { get; set; }

    public string? Error { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? FinishedUtc { get; set; }

    public int SortOrder { get; set; }

    public int? BookId { get; set; }

    public int? IssueId { get; set; }
}

public class OpdsStreamProgress
{
    public int Id { get; set; }

    public int CatalogId { get; set; }

    public string EntryId { get; set; } = string.Empty;

    public string? Title { get; set; }

    public int LastPage { get; set; }

    public int PageCount { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
