using Paperbunkr.Data.ReadingLists.Matching;

namespace Paperbunkr.Data.ReadingLists.Sources;

public sealed record ArcSearchResult(string Id, string Name, string? Deck, string? Publisher, int IssueCount, string? SourceUrl = null);

public sealed record ArcIssue(
    string Series, string Number, int Year, string? CoverImageUrl, string? Annotation = null, string? Title = null, string? Summary = null,
    string? ComicVineIssueId = null, string? ComicVineSeriesId = null, string? MetronIssueId = null, string? MetronSeriesId = null,
    string? StoreDate = null, string? CoverDate = null, string? VerseDbIssueId = null, string? VerseDbSeriesId = null)
{
    public ComicReference ToReference(string? sourceKey) => new(
        Series, Number, Volume: null, Year: Year > 0 ? Year : null, Format: null, Title: Title, SourceKey: sourceKey,
        SourceEntryId: sourceKey == "Metron" || sourceKey == "MetronLists" ? MetronIssueId : sourceKey == "VerseDBLists" ? VerseDbIssueId : ComicVineIssueId,
        ComicVineIssueId: ComicVineIssueId, ComicVineSeriesId: ComicVineSeriesId, MetronIssueId: MetronIssueId, MetronSeriesId: MetronSeriesId,
        VerseDbIssueId: VerseDbIssueId, VerseDbSeriesId: VerseDbSeriesId);
}

public sealed record ArcEntryList(IReadOnlyList<ArcIssue> Issues, IReadOnlyList<string> SkippedLines, int? ReportedCount = null);

public sealed record ArcOverviewInfo(string? Description, string? CoverImageUrl, string? ComicVineId = null,
    string? Name = null, string? Deck = null);
