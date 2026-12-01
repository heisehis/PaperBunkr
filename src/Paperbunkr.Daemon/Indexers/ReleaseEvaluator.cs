using System.Globalization;
using System.Text.RegularExpressions;

namespace Paperbunkr.Daemon.Indexers;

public sealed record ScoringOptions
{
    public int MinSizeMb { get; init; }
    public int MaxSizeMb { get; init; } = 500;
    public IReadOnlyList<string> PreferredGroups { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> IgnoredWords { get; init; } = Array.Empty<string>();
    public bool PreferCbz { get; init; } = true;

    public double SeederWeight { get; init; } = 1.0;
    public double SeederCap { get; init; } = 100;
    public double NoSeedersPenalty { get; init; } = 50;
    public double FormatAdjustment { get; init; } = 25;
    public double PreferredGroupBonus { get; init; } = 100;
    public double YearMismatchPenalty { get; init; } = 10;
    public double PackPenalty { get; init; } = 1000;

    public static IReadOnlyList<string> SplitList(string? commaSeparated) =>
        (commaSeparated ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record ScoredRelease(IndexerRelease Release, double Score, bool IsPack);

public static class ReleaseEvaluator
{
    private static readonly Regex NonAlphanumeric = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);
    private static readonly Regex Stopwords = new(@"\b(the|and)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex VolumeToken = new(@"^v\d{1,2}$", RegexOptions.Compiled);
    private static readonly Regex YearToken = new(@"^(19|20)\d{2}$", RegexOptions.Compiled);
    private static readonly HashSet<string> Marker = new(StringComparer.Ordinal) { "issue", "no", "nr", "number" };
    private static readonly Regex ParenYear = new(@"\(((?:19|20)\d{2})\)", RegexOptions.Compiled);

    public static ScoredRelease? Evaluate(IndexerRelease release, IndexerQuery query, ScoringOptions options)
    {
        var title = release.Title;

        if (options.IgnoredWords.Any(w => title.Contains(w, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var pack = PackDetector.Detect(title);

        if (release.SizeBytes > 0)
        {
            long sizeMb = release.SizeBytes / (1024 * 1024);
            if (options.MinSizeMb > 0 && sizeMb < options.MinSizeMb)
            {
                return null;
            }

            if (!pack.IsPack && options.MaxSizeMb > 0 && sizeMb > options.MaxSizeMb)
            {
                return null;
            }
        }

        var afterName = TextAfterSeriesName(title, query.SeriesName);
        if (afterName is null)
        {
            return null;
        }

        if (pack.IsPack)
        {
            if (pack.RangeStart is not null && int.TryParse(query.IssueNumber.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out int wanted) && !pack.Covers(wanted))
            {
                return null;
            }
        }
        else if (!NumberFollowsName(afterName, query.IssueNumber))
        {
            return null;
        }

        return new ScoredRelease(release, Score(release, query, options, pack.IsPack), pack.IsPack);
    }

    private static double Score(IndexerRelease release, IndexerQuery query, ScoringOptions options, bool isPack)
    {
        double score = release.Seeders <= 0
            ? -options.NoSeedersPenalty
            : Math.Min(release.Seeders, options.SeederCap) * options.SeederWeight;

        if (options.PreferCbz)
        {
            if (release.Title.Contains("cbz", StringComparison.OrdinalIgnoreCase)) score += options.FormatAdjustment;
            else if (release.Title.Contains("cbr", StringComparison.OrdinalIgnoreCase)) score -= options.FormatAdjustment;
        }

        if (options.PreferredGroups.Any(g => release.Title.Contains(g, StringComparison.OrdinalIgnoreCase)))
        {
            score += options.PreferredGroupBonus;
        }

        var years = ParenYear.Matches(release.Title).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        if (query.Year is int year && years.Count > 0 && !years.Contains(year))
        {
            score -= options.YearMismatchPenalty;
        }

        return isPack ? score - options.PackPenalty : score;
    }

    private static string? TextAfterSeriesName(string title, string seriesName)
    {
        var n = Normalize(seriesName);
        if (n.Length == 0)
        {
            return null;
        }

        var t = " " + Normalize(title) + " ";
        int index = t.IndexOf(" " + n + " ", StringComparison.Ordinal);
        if (index >= 0)
        {
            return t[(index + n.Length + 1)..];
        }

        var tSimple = " " + Normalize(Stopwords.Replace(title, " ")) + " ";
        var nSimple = Normalize(Stopwords.Replace(seriesName, " "));
        if (nSimple.Length == 0)
        {
            return null;
        }

        index = tSimple.IndexOf(" " + nSimple + " ", StringComparison.Ordinal);
        return index >= 0 ? tSimple[(index + nSimple.Length + 1)..] : null;
    }

    private static bool NumberFollowsName(string afterName, string issueNumber)
    {
        var number = issueNumber.Trim().TrimStart('#').Trim();
        if (number.Length == 0)
        {
            return false;
        }

        var tokens = afterName.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        int i = 0;
        while (i < tokens.Count)
        {
            var tok = tokens[i];
            if (VolumeToken.IsMatch(tok) || Marker.Contains(tok))
            {
                i++;
            }
            else if ((tok is "vol" or "volume") && i + 1 < tokens.Count && tokens[i + 1].All(char.IsAsciiDigit))
            {
                i += 2;
            }
            else
            {
                break;
            }
        }

        var rest = tokens.Skip(i).ToList();
        if (rest.Count >= 2 && YearToken.IsMatch(rest[0]) && !IsWanted(rest[0], number))
        {
            rest = rest.Skip(1).ToList();
        }

        if (rest.Count == 0)
        {
            return false;
        }

        if (number.All(char.IsAsciiDigit))
        {
            return IsWanted(rest[0], number);
        }

        var wantedTokens = Normalize(number).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return rest.Count >= wantedTokens.Length && rest.Take(wantedTokens.Length).SequenceEqual(wantedTokens);
    }

    private static bool IsWanted(string token, string number) =>
        number.All(char.IsAsciiDigit) && token.All(char.IsAsciiDigit)
        && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int have)
        && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int wanted)
        && have == wanted;

    private static string Normalize(string text) =>
        NonAlphanumeric.Replace(text.ToLowerInvariant(), " ").Trim();
}
