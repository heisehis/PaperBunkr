using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum ConsistencyCheck
{
    Year,

    Publisher,

    AgeRating,
}

public sealed record ConsistencyOutlier(int IssueId, string Number, string Value);

public sealed record ConsistencyFinding(int SeriesId, string SeriesName, ConsistencyCheck Check, string Expected, IReadOnlyList<ConsistencyOutlier> Outliers)
{
    public string DismissalKey => $"{SeriesId}:{Check}";
}

public static class MetadataConsistencyResolver
{
    public const int MinIssuesWithValue = 4;

    public const double AgreementFloor = 0.70;

    public const int YearTolerance = 10;

    public static IReadOnlyList<ConsistencyFinding> Scan(PaperbunkrDbContext context)
    {
        var issues = context.Issues.AsNoTrackingWithIdentityResolution()
            .Include(i => i.Series)
            .Include(i => i.MetadataProposals)
            .Where(i => !i.IsPlaceholder)
            .AsSplitQuery()
            .ToList();
        return Scan(issues);
    }

    public static IReadOnlyList<ConsistencyFinding> Scan(IEnumerable<Issue> issues)
    {
        var findings = new List<ConsistencyFinding>();
        foreach (var group in issues.Where(i => i.Series != null).GroupBy(i => i.Series!))
        {
            var series = group.ToList();
            AddIfAny(findings, YearOutliers(group.Key, series));
            AddIfAny(findings, MajorityOutliers(group.Key, series, ConsistencyCheck.Publisher, i => i.Publisher));
            AddIfAny(findings, MajorityOutliers(group.Key, series, ConsistencyCheck.AgeRating, i => i.AgeRating));
        }

        return findings
            .OrderBy(f => f.SeriesName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.Check)
            .ToList();
    }

    private static void AddIfAny(List<ConsistencyFinding> findings, ConsistencyFinding? finding)
    {
        if (finding is not null)
        {
            findings.Add(finding);
        }
    }

    private static ConsistencyFinding? YearOutliers(Series series, List<Issue> issues)
    {
        var dated = issues.Select(i => (Issue: i, Year: i.EffectiveYear())).Where(x => x.Year is > 0).Select(x => (x.Issue, Year: x.Year!.Value)).ToList();
        if (dated.Count < MinIssuesWithValue)
        {
            return null;
        }

        var sorted = dated.Select(d => d.Year).OrderBy(y => y).ToList();
        int median = sorted[(sorted.Count - 1) / 2];
        var outliers = dated.Where(d => Math.Abs(d.Year - median) > YearTolerance).ToList();

        if (outliers.Count == 0 || (double)(dated.Count - outliers.Count) / dated.Count < AgreementFloor)
        {
            return null;
        }

        return new ConsistencyFinding(series.Id, series.Name, ConsistencyCheck.Year, median.ToString(), ToOutliers(outliers.Select(o => (o.Issue, o.Year.ToString()))));
    }

    private static ConsistencyFinding? MajorityOutliers(Series series, List<Issue> issues, ConsistencyCheck check, Func<Issue, string?> selector)
    {
        var valued = issues.Select(i => (Issue: i, Value: selector(i)?.Trim())).Where(x => !string.IsNullOrEmpty(x.Value)).Select(x => (x.Issue, Value: x.Value!)).ToList();
        if (valued.Count < MinIssuesWithValue)
        {
            return null;
        }

        var majority = valued.GroupBy(v => v.Value, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).First();
        if ((double)majority.Count() / valued.Count < AgreementFloor)
        {
            return null;
        }

        var outliers = valued.Where(v => !string.Equals(v.Value, majority.Key, StringComparison.OrdinalIgnoreCase)).ToList();
        return outliers.Count == 0
            ? null
            : new ConsistencyFinding(series.Id, series.Name, check, majority.First().Value, ToOutliers(outliers.Select(o => (o.Issue, o.Value))));
    }

    private static IReadOnlyList<ConsistencyOutlier> ToOutliers(IEnumerable<(Issue Issue, string Value)> outliers) =>
        outliers
            .OrderBy(o => o.Issue.NumberSortKey() ?? float.MaxValue)
            .ThenBy(o => o.Issue.Id)
            .Select(o => new ConsistencyOutlier(o.Issue.Id, o.Issue.EffectiveNumber() ?? string.Empty, o.Value))
            .ToList();
}
