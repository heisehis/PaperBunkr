using System.Globalization;
using System.Text.RegularExpressions;

namespace Paperbunkr.Data.ComicVine.Scraping;

public static class MatchScoreCalculator
{
    public const int CoverDateLeadYears = 1;

    private static readonly string[] MirrorPublisherSubstrings = { "panini", "deagostina" };
    private static readonly string[] MirrorPublisherExact = { "marvel italia", "marvel uk", "semic_as", "abril" };

    private static readonly Regex WordSplitter = new(@"[^\w]+", RegexOptions.Compiled);

    private static readonly Regex GiantSized = new(@"giant[- ]*sized?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex KingSized = new(@"king[- ]*sized?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex OneShot = new(@"one[- ]*shot", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static double Compute(
        string bookSeriesName,
        string? bookFormat,
        string? bookIssueNumberRaw,
        int? bookYear,
        ComicVineVolumeSearchResult candidate,
        bool wasPreviouslyChosenForSimilarBook,
        int currentYear) =>
        Explain(bookSeriesName, bookFormat, bookIssueNumberRaw, bookYear, candidate, wasPreviouslyChosenForSimilarBook, currentYear).Total;

    public static MatchScore Explain(
        string bookSeriesName,
        string? bookFormat,
        string? bookIssueNumberRaw,
        int? bookYear,
        ComicVineVolumeSearchResult candidate,
        bool wasPreviouslyChosenForSimilarBook,
        int currentYear)
    {
        var reasons = new List<ScoreReason> { NameReason(bookSeriesName, bookFormat, candidate.Name) };
        if (wasPreviouslyChosenForSimilarBook)
        {
            reasons.Add(new ScoreReason(ScoreReasonKind.PreviouslyChosen, 7, "You picked this series for a similar book"));
        }

        if (PublisherReason(candidate.Publisher) is { } publisher)
        {
            reasons.Add(publisher);
        }

        reasons.Add(BookReason(bookIssueNumberRaw, candidate.CountOfIssues));
        int? seriesYear = ParseYear(candidate.StartYear);
        if (YearReason(bookYear, seriesYear, currentYear) is { } year)
        {
            reasons.Add(year);
        }

        reasons.Add(new ScoreReason(ScoreReasonKind.Recency, RecencyScore(seriesYear, currentYear), string.Empty));
        return new MatchScore(reasons.Sum(r => r.Points), reasons);
    }

    private static ScoreReason NameReason(string bookSeriesName, string? bookFormat, string? candidateName)
    {
        List<string> bookWords = Tokenize(bookSeriesName, bookFormat);
        List<string> candidateWords = Tokenize(candidateName, null);

        double score = 0;
        int matched = 0;
        foreach (string bookWord in bookWords)
        {
            int index = candidateWords.FindIndex(w => string.Equals(w, bookWord, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                score += 5;
                matched++;
                candidateWords.RemoveAt(index);
            }
            else
            {
                score -= 1;
            }
        }

        int extra = candidateWords.Count;
        score -= extra;
        string text = matched == bookWords.Count && extra == 0
            ? "Name matches"
            : $"Name: {matched} of {bookWords.Count} words match" + (extra > 0 ? $", {extra} extra" : string.Empty);
        return new ScoreReason(ScoreReasonKind.Name, score, text);
    }

    private static List<string> Tokenize(string? text, string? extra)
    {
        string combined = string.IsNullOrEmpty(extra) ? text ?? string.Empty : $"{text} {extra}";
        combined = combined.Replace("'", string.Empty);
        combined = GiantSized.Replace(combined, "giant size");
        combined = KingSized.Replace(combined, "king size");
        combined = OneShot.Replace(combined, "one shot");
        return WordSplitter.Split(combined).Where(w => w.Length > 0).ToList();
    }

    private static ScoreReason? PublisherReason(string? publisher)
    {
        if (string.IsNullOrEmpty(publisher))
        {
            return null;
        }

        return IsMirrorPublisher(publisher) ? new ScoreReason(ScoreReasonKind.MirrorPublisher, -6, $"{publisher.Trim()} is a reprint publisher") : null;
    }

    public static bool IsMirrorPublisher(string? publisher)
    {
        if (string.IsNullOrWhiteSpace(publisher))
        {
            return false;
        }

        string lower = publisher.Trim().ToLowerInvariant();
        return MirrorPublisherSubstrings.Any(lower.Contains) || MirrorPublisherExact.Contains(lower);
    }

    private static ScoreReason BookReason(string? bookIssueNumberRaw, int? countOfIssues)
    {
        double? number = ParseIssueNumberForScoring(bookIssueNumberRaw);
        if (!number.HasValue || !countOfIssues.HasValue)
        {
            return new ScoreReason(ScoreReasonKind.IssueFits, 100, "No issue count to check against");
        }

        int count = countOfIssues.Value;
        if (count > 100)
        {
            return new ScoreReason(ScoreReasonKind.IssueFits, 100, $"Long run ({count} issues)");
        }

        string shown = $"#{bookIssueNumberRaw!.Trim().TrimStart('#')}";
        return number.Value - 1 <= count
            ? new ScoreReason(ScoreReasonKind.IssueFits, 100, $"{shown} fits in {IssueCount(count)}")
            : new ScoreReason(ScoreReasonKind.IssueBeyondCount, -100, $"Only {IssueCount(count)}, this is {shown}");
    }

    private static string IssueCount(int count) => count == 1 ? "1 issue" : $"{count} issues";

    private static double? ParseIssueNumberForScoring(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string stripped = Regex.Replace(raw, @"[^0-9.\-]", string.Empty);
        return double.TryParse(stripped, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : null;
    }

    private static ScoreReason? YearReason(int? bookYear, int? seriesYear, int currentYear)
    {
        bool IsValidYear(int y) => y > 1900 && y <= currentYear + 1;

        if (bookYear is not int book || !IsValidYear(book))
        {
            return null;
        }

        if (seriesYear is not int series || !IsValidYear(series))
        {
            return new ScoreReason(ScoreReasonKind.SeriesHasNoYear, -100, "No start year listed");
        }

        if (series > book + CoverDateLeadYears)
        {
            return new ScoreReason(ScoreReasonKind.SeriesStartsAfterBook, -500, $"Starts {series}, after this book's {book}");
        }

        return series > book
            ? new ScoreReason(ScoreReasonKind.CoverDateLead, 0, $"Starts {series}, a year after this book's {book}: allowed, cover dates run ahead")
            : null;
    }

    private static double RecencyScore(int? seriesYear, int currentYear) =>
        seriesYear.HasValue ? -(currentYear - seriesYear.Value) / 100.0 : -1.0;

    private static int? ParseYear(string? startYear)
    {
        if (string.IsNullOrWhiteSpace(startYear))
        {
            return null;
        }

        string trimmed = startYear.TrimEnd('-', ' ');
        return int.TryParse(trimmed, out int year) ? year : null;
    }
}
