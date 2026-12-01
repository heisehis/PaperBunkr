using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class BookAgeResolver
{
    private const string DisputedWindowReason =
        "1980-84 is Modern per ComicRack CE's own boundaries, but commonly cited elsewhere as still Bronze Age";

    public static (ComicAge? Age, decimal Confidence, string? Reason) Resolve(Issue issue)
    {
        if (!string.IsNullOrWhiteSpace(issue.BookAge))
        {
            int paren = issue.BookAge.IndexOf('(');
            string label = (paren >= 0 ? issue.BookAge[..paren] : issue.BookAge).Trim();
            foreach (var age in Enum.GetValues<ComicAge>())
            {
                if (string.Equals(label, age.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    return (age, 1.0m, null);
                }
            }
        }

        if (issue.Year is int year)
        {
            var age = ComicAgeCatalog.FromYear(year);
            if (age is null)
            {
                return (null, 0m, null);
            }

            if (year is >= 1980 and <= 1984)
            {
                return (ComicAge.Modern, 0.6m, DisputedWindowReason);
            }

            return (age, 1.0m, null);
        }

        return (null, 0m, null);
    }
}
