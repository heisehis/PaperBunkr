namespace Paperbunkr.Data.Entities;

public enum MatchMethod
{
    None,

    ProviderId,

    Metadata,

    User,

    Backfilled,
}

public enum MatchState
{
    Linked,

    NeedsChoice,

    Unresolved,
}

public class ReadingListItemSource
{
    public int Id { get; set; }

    public int ReadingListItemId { get; set; }

    public ReadingListItem? Item { get; set; }

    public string Series { get; set; } = string.Empty;

    public string Number { get; set; } = string.Empty;

    public string? Volume { get; set; }

    public int? Year { get; set; }

    public string? Format { get; set; }

    public string? Title { get; set; }

    public string SeriesKey { get; set; } = string.Empty;

    public string NumberKey { get; set; } = string.Empty;

    public string? SourceKey { get; set; }

    public string? SourceEntryId { get; set; }

    public string? ComicVineIssueId { get; set; }

    public string? ComicVineSeriesId { get; set; }

    public string? MetronIssueId { get; set; }

    public string? MetronSeriesId { get; set; }

    public string? VerseDbIssueId { get; set; }

    public string? VerseDbSeriesId { get; set; }

    public MatchMethod Method { get; set; }

    public MatchState State { get; set; }

    public DateTime? LastCheckedUtc { get; set; }
}
