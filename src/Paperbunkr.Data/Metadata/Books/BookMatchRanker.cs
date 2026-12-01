using System.Text.RegularExpressions;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;

namespace Paperbunkr.Data.Metadata.Books;

public readonly record struct RankedBookMatch(BookProviderRecord Record, double Score);

public static class BookMatchRanker
{
    public const double ConfidentScore = 0.85;

    public const double ClearMargin = 0.15;

    private static readonly Regex NonAlnum = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

    public static IReadOnlyList<RankedBookMatch> Rank(IEnumerable<BookProviderRecord> candidates, string title, string? author, string? isbn, string? languageIso)
    {
        string? wantIsbn = BookMetadataParsing.ExtractIsbn(isbn);
        return candidates
            .Select(c => new RankedBookMatch(c, Score(c, title, author, wantIsbn, languageIso)))
            .OrderByDescending(r => r.Score)
            .ToList();
    }

    public static double Score(BookProviderRecord c, string title, string? author, string? wantIsbn, string? languageIso)
    {
        if (wantIsbn is not null && string.Equals(c.Isbn, wantIsbn, StringComparison.OrdinalIgnoreCase))
        {
            return 1.0;
        }

        double titleScore = Math.Max(TokenSimilarity(title, c.Title), TokenSimilarity(title, string.IsNullOrWhiteSpace(c.Subtitle) ? c.Title : c.Title + " " + c.Subtitle));

        double authorScore = 0.5;
        if (!string.IsNullOrWhiteSpace(author) && c.Authors.Count > 0)
        {
            string lastName = LastName(author);
            authorScore = c.Authors.Any(a => Normalize(a).Contains(lastName, StringComparison.Ordinal)) ? 1.0 : 0.0;
        }

        double score = (titleScore * 0.7) + (authorScore * 0.3);

        if (!string.IsNullOrWhiteSpace(languageIso) && !string.IsNullOrWhiteSpace(c.LanguageISO)
            && !c.LanguageISO.StartsWith(languageIso[..Math.Min(2, languageIso.Length)], StringComparison.OrdinalIgnoreCase))
        {
            score *= 0.8;
        }

        return Math.Round(score, 4);
    }

    public static BookProviderRecord? ClearWinner(IReadOnlyList<RankedBookMatch> ranked)
    {
        if (ranked.Count == 0 || ranked[0].Score < ConfidentScore)
        {
            return null;
        }

        return ranked.Count == 1 || ranked[0].Score - ranked[1].Score >= ClearMargin ? ranked[0].Record : null;
    }

    private static double TokenSimilarity(string a, string b)
    {
        var ta = Tokens(a);
        var tb = Tokens(b);
        if (ta.Count == 0 || tb.Count == 0)
        {
            return 0;
        }

        int common = ta.Intersect(tb).Count();
        return (double)common / ta.Union(tb).Count();
    }

    private static HashSet<string> Tokens(string text) =>
        Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t is not ("the" or "a" or "an" or "of"))
            .ToHashSet(StringComparer.Ordinal);

    private static string Normalize(string text) => NonAlnum.Replace(text.ToLowerInvariant(), " ").Trim();

    private static string LastName(string author)
    {
        string a = author.Trim();
        int comma = a.IndexOf(',');
        string last = comma > 0 ? a[..comma] : a.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? a;
        return Normalize(last);
    }
}
