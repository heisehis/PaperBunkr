namespace Paperbunkr.Data.ComicVine.Scraping;

public enum RunKind
{
    SameName,
    SimilarName,
    AnnualOrSpecial,
    Collected,
    Reprint,
}

public static class RunKindClassifier
{
    private static readonly RunKind[] DefaultOrder = [RunKind.SameName, RunKind.SimilarName, RunKind.AnnualOrSpecial, RunKind.Collected, RunKind.Reprint];

    public static RunKind Classify(ComicVineVolumeSearchResult candidate, string searchedTitle)
    {
        if (MatchScoreCalculator.IsMirrorPublisher(candidate.Publisher))
        {
            return RunKind.Reprint;
        }

        return ComicFormatHints.FromText(candidate.Name) switch
        {
            ComicFormatKind.TradePaperback or ComicFormatKind.Hardcover or ComicFormatKind.Omnibus or ComicFormatKind.GraphicNovel => RunKind.Collected,
            ComicFormatKind.Annual or ComicFormatKind.Special or ComicFormatKind.OneShot or ComicFormatKind.FreeComicBookDay => RunKind.AnnualOrSpecial,
            _ => Metadata.TitleNormalizer.NamesMatch(candidate.Name, ComicFormatHints.CleanQuery(searchedTitle)) ? RunKind.SameName : RunKind.SimilarName,
        };
    }

    public static IReadOnlyList<RunKind> GroupOrder(ComicFormatKind bookFormat)
    {
        RunKind first = bookFormat switch
        {
            ComicFormatKind.TradePaperback or ComicFormatKind.Hardcover or ComicFormatKind.Omnibus or ComicFormatKind.GraphicNovel => RunKind.Collected,
            ComicFormatKind.Annual or ComicFormatKind.Special or ComicFormatKind.OneShot or ComicFormatKind.FreeComicBookDay => RunKind.AnnualOrSpecial,
            _ => RunKind.SameName,
        };
        return DefaultOrder.Where(k => k != first).Prepend(first).ToList();
    }
}
