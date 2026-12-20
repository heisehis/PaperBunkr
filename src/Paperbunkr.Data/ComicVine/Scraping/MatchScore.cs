namespace Paperbunkr.Data.ComicVine.Scraping;

public enum ScoreReasonKind
{
    Name,
    PreviouslyChosen,
    MirrorPublisher,
    IssueFits,
    IssueBeyondCount,
    SeriesHasNoYear,
    SeriesStartsAfterBook,
    CoverDateLead,
    Format,
    Recency,
}

public sealed record ScoreReason(ScoreReasonKind Kind, double Points, string Text);

public sealed record MatchScore(double Total, IReadOnlyList<ScoreReason> Reasons)
{
    public bool IsUnlikely => Reasons.Any(r => r.Kind is ScoreReasonKind.IssueBeyondCount or ScoreReasonKind.SeriesStartsAfterBook);

    public MatchScore With(ScoreReason? reason) =>
        reason is null ? this : new MatchScore(Total + reason.Points, Reasons.Append(reason).ToList());
}

public enum MatchGroupMode
{
    Kind,
    Likely,
    None,
}

public sealed record BookFacts(string? Number, int? Year);

public sealed record MatchChoice(ComicVineVolumeSearchResult Volume, ComicVineIssueSummary? Issue = null, BookFacts? CorrectedFacts = null);

public sealed record ScoredVolume(ComicVineVolumeSearchResult Volume, MatchScore Match)
{
    public double Score => Match.Total;
}

public sealed record RankedSearch(IReadOnlyList<ScoredVolume> Candidates, string BookLabel, int? ScoredYear, string? ScoredNumber = null, string? SearchHint = null) : IReadOnlyList<ScoredVolume>
{
    public static RankedSearch Empty(string bookLabel = "", int? scoredYear = null, string? scoredNumber = null) => new(Array.Empty<ScoredVolume>(), bookLabel, scoredYear, scoredNumber);

    public int Count => Candidates.Count;

    public ScoredVolume this[int index] => Candidates[index];

    public IEnumerator<ScoredVolume> GetEnumerator() => Candidates.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
