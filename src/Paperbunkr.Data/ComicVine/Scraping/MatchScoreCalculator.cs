using System.Text.RegularExpressions;

namespace Paperbunkr.Data.ComicVine.Scraping;

public static class MatchScoreCalculator
{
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
        int currentYear)
    {
        double score = 0;
        score += NameScore(bookSeriesName, bookFormat, candidate.Name);
        score += wasPreviouslyChosenForSimilarBook ? 7 : 0;
        score += PublisherScore(candidate.Publisher);
        score += BookScore(ParseIssueNumberForScoring(bookIssueNumberRaw), candidate.CountOfIssues);
        score += YearScore(bookYear, ParseYear(candidate.StartYear), currentYear);
        score += RecencyScore(ParseYear(candidate.StartYear), currentYear);
        return score;
    }

    private static double NameScore(string bookSeriesName, string? bookFormat, string? candidateName)
    {
        List<string> bookWords = Tokenize(bookSeriesName, bookFormat);
        List<string> candidateWords = Tokenize(candidateName, null);

        double score = 0;
        foreach (string bookWord in bookWords)
        {
            int index = candidateWords.FindIndex(w => string.Equals(w, bookWord, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                score += 5;
                candidateWords.RemoveAt(index);
            }
            else
            {
                score -= 1;
            }
        }

        score -= candidateWords.Count;
        return score;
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

    private static double PublisherScore(string? publisher)
    {
        if (string.IsNullOrEmpty(publisher))
        {
            return 0;
        }

        string lower = publisher.Trim().ToLowerInvariant();
        if (MirrorPublisherSubstrings.Any(lower.Contains))
        {
            return -6;
        }

        return MirrorPublisherExact.Contains(lower) ? -6 : 0;
    }

    private static double BookScore(double? bookIssueNumber, int? countOfIssues)
    {
        if (!bookIssueNumber.HasValue || !countOfIssues.HasValue)
        {
            return 100;
        }

        if (countOfIssues.Value > 100)
        {
            return 100;
        }

        return bookIssueNumber.Value - 1 <= countOfIssues.Value ? 100 : -100;
    }

    private static double? ParseIssueNumberForScoring(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string stripped = Regex.Replace(raw, @"[^0-9.\-]", string.Empty);
        return double.TryParse(stripped, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : null;
    }

    private static double YearScore(int? bookYear, int? seriesYear, int currentYear)
    {
        bool IsValidYear(int y) => y > 1900 && y <= currentYear + 1;

        int? validBookYear = bookYear is int by && IsValidYear(by) ? by : null;
        int? validSeriesYear = seriesYear is int sy && IsValidYear(sy) ? sy : null;

        if (!validBookYear.HasValue)
        {
            return 0;
        }

        if (!validSeriesYear.HasValue)
        {
            return -100;
        }

        return validSeriesYear.Value > validBookYear.Value ? -500 : 0;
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
