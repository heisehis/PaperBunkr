using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Acquisition;

public static class IssueNumbers
{
    public static bool Equal(string? a, string? b) => ReadingLists.Matching.IssueNumberKey.Same(a, b);
}

public static class SeriesNames
{
    private static readonly Regex NonAlphanumeric = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);
    private static readonly Regex Stopwords = new(@"\b(the|and)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string Key(string? name) =>
        NonAlphanumeric.Replace(Stopwords.Replace((name ?? string.Empty).ToLowerInvariant(), " "), " ").Trim();

    public static bool Same(string? a, string? b)
    {
        var x = Key(a);
        return x.Length > 0 && x == Key(b);
    }
}
