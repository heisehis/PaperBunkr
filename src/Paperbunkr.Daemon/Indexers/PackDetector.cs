using System.Globalization;
using System.Text.RegularExpressions;

namespace Paperbunkr.Daemon.Indexers;

public sealed record PackInfo(bool IsPack, int? RangeStart = null, int? RangeEnd = null)
{
    public static readonly PackInfo NotAPack = new(false);

    public bool Covers(int issue) => RangeStart is int s && RangeEnd is int e && issue >= s && issue <= e;
}

public static class PackDetector
{
    private static readonly Regex Range = new(@"(?<![\w.])(?:#|v(?:ol\.?)?\s*)?(\d{1,4})\s*(?:-|–|—|\bto\b)\s*(?:#|v(?:ol\.?)?\s*)?(\d{1,4})(?![\w.])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex Keywords = new(@"\b(complete(\s+(series|collection|run))?|collection|mega\s?pack|weekly\s+pack|pack|bundle|\d+\s+issues)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static PackInfo Detect(string title)
    {
        foreach (Match match in Range.Matches(title))
        {
            int start = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            int end = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);

            bool looksLikeYearOrDate = start >= 1900 || end >= 1900;
            if (!looksLikeYearOrDate && start < end)
            {
                return new PackInfo(true, start, end);
            }
        }

        return Keywords.IsMatch(title) ? new PackInfo(true) : PackInfo.NotAPack;
    }
}
