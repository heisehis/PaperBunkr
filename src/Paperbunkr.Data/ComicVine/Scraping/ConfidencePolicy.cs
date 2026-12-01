namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed record CoverCheck(double? Similarity, double? RunnerUp, bool? PublishedHashMatch);

public static class ConfidencePolicy
{
    public const double RunnerUpMargin = 0.10;

    public static double CoverMatch(ScrapeStrictness strictness) => strictness switch
    {
        ScrapeStrictness.Lenient => 0.82,
        ScrapeStrictness.Strict => 0.92,
        _ => 0.87,
    };

    public static double RunnerUpLimit(ScrapeStrictness strictness) => strictness switch
    {
        ScrapeStrictness.Lenient => 0.82,
        ScrapeStrictness.Strict => 0.72,
        _ => 0.77,
    };

    public static bool Passes(ScrapeStrictness strictness, CoverCheck check)
    {
        if (check.RunnerUp is double runnerUp && runnerUp > RunnerUpLimit(strictness))
        {
            return false;
        }

        if (check.PublishedHashMatch is bool published)
        {
            return published;
        }

        return check.Similarity is double similarity && similarity > CoverMatch(strictness);
    }

    public static string Describe(ScrapeStrictness strictness) => strictness switch
    {
        ScrapeStrictness.Lenient => "Applies more matches on its own; a few may need correcting.",
        ScrapeStrictness.Strict => "Applies only near-certain matches; more comics wait for review.",
        _ => "ComicRack's own rule: applies a match when the covers agree.",
    };
}
