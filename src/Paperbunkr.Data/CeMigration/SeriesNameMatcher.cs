using System.Text;

namespace Paperbunkr.Data.CeMigration;

public record SeriesConflictCandidate(string IncomingName, string MatchedName, double Similarity);

public static class SeriesNameMatcher
{
    public const double SimilarityThreshold = 0.82;

    public static double Similarity(string a, string b)
    {
        string normA = Normalize(a);
        string normB = Normalize(b);
        if (normA.Length == 0 && normB.Length == 0)
        {
            return 1.0;
        }

        double charSimilarity = CharSimilarity(normA, normB);
        double wordJaccard = WordJaccard(normA, normB);
        return (0.9 * charSimilarity) + (0.1 * wordJaccard);
    }

    private static double CharSimilarity(string normA, string normB)
    {
        int maxLen = Math.Max(normA.Length, normB.Length);
        if (maxLen == 0)
        {
            return 1.0;
        }

        int distance = LevenshteinDistance(normA, normB);
        return 1.0 - (double)distance / maxLen;
    }

    private static double WordJaccard(string normA, string normB)
    {
        var wordsA = new HashSet<string>(normA.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var wordsB = new HashSet<string>(normB.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (wordsA.Count == 0 && wordsB.Count == 0)
        {
            return 1.0;
        }

        int intersection = wordsA.Intersect(wordsB).Count();
        int union = wordsA.Union(wordsB).Count();
        return union == 0 ? 1.0 : (double)intersection / union;
    }

    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(value.Length);
        foreach (char c in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            {
                sb.Append(c);
            }
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static List<SeriesConflictCandidate> FindIntraGroupCandidates(IReadOnlyList<string> names)
    {
        var results = new List<SeriesConflictCandidate>();
        for (int i = 0; i < names.Count; i++)
        {
            for (int j = i + 1; j < names.Count; j++)
            {
                if (string.Equals(names[i], names[j], StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                double similarity = Similarity(names[i], names[j]);
                if (similarity >= SimilarityThreshold)
                {
                    results.Add(new SeriesConflictCandidate(names[i], names[j], similarity));
                }
            }
        }

        return results;
    }

    public static List<SeriesConflictCandidate> FindAgainstExistingCandidates(
        IReadOnlyList<string> incomingNames, IReadOnlyList<string> existingNames)
    {
        var results = new List<SeriesConflictCandidate>();
        foreach (string incoming in incomingNames)
        {
            SeriesConflictCandidate? best = null;
            foreach (string existing in existingNames)
            {
                if (string.Equals(incoming, existing, StringComparison.OrdinalIgnoreCase))
                {
                    best = null;
                    break;
                }

                double similarity = Similarity(incoming, existing);
                if (similarity >= SimilarityThreshold && (best is null || similarity > best.Similarity))
                {
                    best = new SeriesConflictCandidate(incoming, existing, similarity);
                }
            }

            if (best is not null)
            {
                results.Add(best);
            }
        }

        return results;
    }

    private static int LevenshteinDistance(string a, string b)
    {
        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            d[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            d[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }

        return d[a.Length, b.Length];
    }
}
