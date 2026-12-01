using System.Globalization;
using System.Text.RegularExpressions;

namespace Paperbunkr.Daemon.Indexers;

public sealed record QueryPass(bool Sanitized, IReadOnlyList<string> Queries);

public static class QueryBuilder
{
    private static readonly Regex Punctuation = new(@"[:,'’""!?.()\[\]+]", RegexOptions.Compiled);
    private static readonly Regex Separators = new(@"[-–—/&]", RegexOptions.Compiled);
    private static readonly Regex Stopwords = new(@"\b(the|and)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    public static IReadOnlyList<QueryPass> Build(IndexerQuery query)
    {
        var numbers = NumberVariants(query.IssueNumber);
        var strictName = Collapse(query.SeriesName);
        var passes = new List<QueryPass> { new(false, Compose(strictName, numbers, query)) };

        var sanitized = Sanitize(query.SeriesName);
        if (sanitized.Length > 0 && !sanitized.Equals(strictName, StringComparison.OrdinalIgnoreCase))
        {
            passes.Add(new QueryPass(true, Compose(sanitized, numbers, query)));
        }

        return passes;
    }

    public static IReadOnlyList<string> NumberVariants(string issueNumber)
    {
        var text = issueNumber.Trim().TrimStart('#').Trim();
        if (text.Length > 0 && text.All(char.IsAsciiDigit) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int n))
        {
            return new[] { n.ToString(CultureInfo.InvariantCulture), n.ToString("00", CultureInfo.InvariantCulture), n.ToString("000", CultureInfo.InvariantCulture) }
                .Distinct().ToList();
        }

        return new[] { text };
    }

    public static string Sanitize(string name)
    {
        var text = Separators.Replace(name, " ");
        text = Punctuation.Replace(text, string.Empty);
        text = Stopwords.Replace(text, " ");
        return Collapse(text);
    }

    private static List<string> Compose(string name, IReadOnlyList<string> numbers, IndexerQuery query)
    {
        var queries = numbers.Select(n => $"{name} {n}").ToList();

        if (query.Year is int year)
        {
            queries.Add($"{name} {numbers[0]} {year}");
        }

        if (query.Volume is int volume)
        {
            queries.Add($"{name} v{volume} {numbers[0]}");
        }

        return queries.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string Collapse(string text) => Spaces.Replace(text.Trim(), " ");
}
