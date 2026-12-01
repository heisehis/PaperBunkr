using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.Data.Metadata;

public enum MatchTier
{
    Auto,

    NeedsReview,

    Reject,
}

public static class TitleMatchScorer
{
    public const double AutoThreshold = 0.95;
    public const double ReviewThreshold = 0.75;

    public static double Score(string a, string b)
    {
        string na = Normalize(a);
        string nb = Normalize(b);
        if (na.Length == 0 && nb.Length == 0)
        {
            return 1.0;
        }

        if (na.Length == 0 || nb.Length == 0)
        {
            return 0.0;
        }

        int distance = LevenshteinDistance(na, nb);
        int maxLen = Math.Max(na.Length, nb.Length);
        return 1.0 - (double)distance / maxLen;
    }

    public static double BestScore(IEnumerable<string> knownTitles, string candidateTitle) =>
        knownTitles.Select(t => Score(t, candidateTitle)).DefaultIfEmpty(0.0).Max();

    public static MatchTier Tier(double score) =>
        score >= AutoThreshold ? MatchTier.Auto :
        score >= ReviewThreshold ? MatchTier.NeedsReview :
        MatchTier.Reject;

    private static string Normalize(string value) =>
        new(value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static int LevenshteinDistance(string a, string b)
    {
        var distances = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            distances[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            distances[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                distances[i, j] = Math.Min(
                    Math.Min(distances[i - 1, j] + 1, distances[i, j - 1] + 1),
                    distances[i - 1, j - 1] + cost);
            }
        }

        return distances[a.Length, b.Length];
    }
}
