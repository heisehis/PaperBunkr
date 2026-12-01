using System.Globalization;
using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Books;

public readonly record struct BookSeriesSuggestion(string SeriesName, float? Index);

public static class BookSeriesSuggester
{
    private const string Number = @"(?<n>\d+(?:\.\d+)?)";

    private static readonly Regex[] Patterns =
    {
        new(@"\((?<s>[^()]{2,}?)\s*,?\s*(?:#|book\s+|vol(?:ume)?\.?\s*)" + Number + @"\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),

        new(@"^\s*(?:book|vol(?:ume)?\.?|part)\s+" + Number + @"\s+of\s+(?:the\s+)?(?<s>.{2,})$", RegexOptions.IgnoreCase | RegexOptions.Compiled),

        new(@"^(?<s>.{2,}?)\s*[,:\-–—]?\s+(?:book|vol(?:ume)?\.?|part)\s+" + Number + @"\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),

        new(@"^(?<s>.{2,}?)\s*,?\s+#" + Number + @"\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    };

    public static BookSeriesSuggestion? Suggest(string? title, IEnumerable<string>? existingSeriesNames = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        foreach (var pattern in Patterns)
        {
            var match = pattern.Match(title.Trim());
            if (!match.Success)
            {
                continue;
            }

            string series = Clean(match.Groups["s"].Value);
            if (series.Length < 2 || !series.Any(char.IsLetter))
            {
                continue;
            }

            float? index = float.TryParse(match.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : null;
            string? existing = existingSeriesNames?.FirstOrDefault(e => string.Equals(e, series, StringComparison.OrdinalIgnoreCase));
            return new BookSeriesSuggestion(existing ?? series, index);
        }

        return null;
    }

    private static string Clean(string raw) => raw.Trim().Trim(',', ':', '-', '–', '—', ' ');
}
