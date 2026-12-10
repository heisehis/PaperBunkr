using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record CollectionGapOptions(int MinNumericIssues, double OwnershipFloor, int? MissingCap, int? Limit, bool WholeNumbersOnly)
{
    public static readonly CollectionGapOptions Insights = new(
        MinNumericIssues: 3, InsightsResolver.GapOwnershipFloor, InsightsResolver.GapMissingCap, InsightsResolver.AttentionListLimit, WholeNumbersOnly: false);

    public static readonly CollectionGapOptions Library = new(MinNumericIssues: 2, OwnershipFloor: 0, MissingCap: null, Limit: null, WholeNumbersOnly: true);
}

public sealed record CollectionGapRow(int SeriesId, string SeriesName, string? Publisher, string Owned, string Missing, int MissingCount, string DismissalKey,
    IReadOnlyList<int>? MissingNumbers = null);

public static class CollectionGapResolver
{
    public static IReadOnlyList<CollectionGap> Compute(IEnumerable<Issue> issues, CollectionGapOptions options)
    {
        var result = new List<CollectionGap>();
        foreach (var group in issues.Where(i => i.Series != null).GroupBy(i => i.Series!))
        {
            var numeric = group
                .Where(i => !options.WholeNumbersOnly || !i.IsPlaceholder)
                .Where(i => i.NumberType() == IssueNumberType.Numeric && i.NumberSortKey() is { } k && k >= 0)
                .Select(i => i.NumberSortKey()!.Value)
                .Where(k => !options.WholeNumbersOnly || k == Math.Floor(k))
                .Select(k => (int)Math.Floor(k))
                .Distinct()
                .OrderBy(n => n)
                .ToList();

            if (numeric.Count < options.MinNumericIssues)
            {
                continue;
            }

            int span = numeric[^1] - numeric[0] + 1;
            if ((double)numeric.Count / span < options.OwnershipFloor)
            {
                continue;
            }

            var owned = numeric.ToHashSet();
            var missing = new List<int>();
            for (int n = numeric[0]; n <= numeric[^1]; n++)
            {
                if (!owned.Contains(n))
                {
                    missing.Add(n);
                }
            }

            if (missing.Count > 0 && (options.MissingCap is not int cap || missing.Count <= cap))
            {
                result.Add(new CollectionGap(group.Key.Id, group.Key.Name, missing) { OwnedNumbers = numeric });
            }
        }

        IEnumerable<CollectionGap> ordered = result.OrderBy(g => g.MissingNumbers.Count);
        return (options.Limit is int limit ? ordered.Take(limit) : ordered).ToList();
    }

    public static IReadOnlyList<CollectionGapRow> ForLibrary(PaperbunkrDbContext context)
    {
        var issues = context.Issues.AsNoTrackingWithIdentityResolution().Include(i => i.Series).ToList();
        var publisherBySeries = issues
            .Where(i => !string.IsNullOrWhiteSpace(i.Publisher))
            .GroupBy(i => i.SeriesId)
            .ToDictionary(g => g.Key, g => g.GroupBy(i => i.Publisher!, StringComparer.OrdinalIgnoreCase).OrderByDescending(p => p.Count()).First().Key);

        return Compute(issues, CollectionGapOptions.Library)
            .OrderBy(g => g.MissingNumbers.Count)
            .ThenBy(g => g.SeriesName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CollectionGapRow(
                g.SeriesId,
                g.SeriesName,
                publisherBySeries.TryGetValue(g.SeriesId, out var publisher) ? publisher : null,
                FormatRanges(g.OwnedNumbers, prefix: string.Empty),
                FormatRanges(g.MissingNumbers, prefix: "#"),
                g.MissingNumbers.Count,
                DismissalKey(g.SeriesId, g.MissingNumbers),
                g.MissingNumbers))
            .ToList();
    }

    public static string DismissalKey(int seriesId, IReadOnlyList<int> missing) => $"{seriesId}:{FormatRanges(missing, string.Empty, "-", ",")}";

    public static string FormatRanges(IReadOnlyList<int> sorted, string prefix, string dash = "–", string separator = ", ")
    {
        var parts = new List<string>();
        int index = 0;
        while (index < sorted.Count)
        {
            int start = sorted[index];
            int end = start;
            while (index + 1 < sorted.Count && sorted[index + 1] == end + 1)
            {
                end = sorted[++index];
            }

            parts.Add(start == end ? $"{prefix}{start}" : $"{prefix}{start}{dash}{end}");
            index++;
        }

        return string.Join(separator, parts);
    }
}
