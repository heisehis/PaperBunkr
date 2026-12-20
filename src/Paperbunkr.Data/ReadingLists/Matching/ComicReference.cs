namespace Paperbunkr.Data.ReadingLists.Matching;

public sealed record ComicReference(
    string Series,
    string Number,
    string? Volume = null,
    int? Year = null,
    string? Format = null,
    string? Title = null,
    string? SourceKey = null,
    string? SourceEntryId = null,
    string? ComicVineIssueId = null,
    string? ComicVineSeriesId = null,
    string? MetronIssueId = null,
    string? MetronSeriesId = null,
    string? VerseDbIssueId = null,
    string? VerseDbSeriesId = null)
{
    public string SeriesKey => SeriesKeys.Of(Series);

    public string NumberKey => IssueNumberKey.Of(Number);

    public string Display => Year is int y ? $"{Series} #{Number} ({y})" : $"{Series} #{Number}";
}
