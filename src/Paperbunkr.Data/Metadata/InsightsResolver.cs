using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class InsightsResolver
{
    internal const int StalledDays = 21;
    internal const int AlmostDoneMax = 3;
    internal const int AttentionListLimit = 12;

    internal const double GapOwnershipFloor = 0.75;
    internal const int GapMissingCap = 10;
    internal const int DiveInMinIssues = 5;
    internal const int DiveInStartsBy = 2;
    internal const double DiveInOwnershipFloor = 0.7;

    public static InsightsSnapshot Build(PaperbunkrDbContext context, DateTime nowUtc)
    {
        var issues = context.Issues.IgnoreQueryFilters().AsNoTrackingWithIdentityResolution()
            .Include(i => i.Series)
            .Include(i => i.Tags)
            .ToList();
        var events = context.ReadingEvents.AsNoTracking().ToList();

        return new InsightsSnapshot(
            GeneratedUtc: nowUtc,
            Continue: ComputeContinue(issues, events, nowUtc),
            AlmostDone: ComputeAlmostDone(issues),
            DiveIn: ComputeDiveIn(issues, events),
            Gaps: ComputeGaps(issues.Where(i => i.RemoteSourceId == null).ToList()));
    }

    private static IReadOnlyList<AttentionSeries> ComputeContinue(List<Issue> issues, List<ReadingEvent> events, DateTime nowUtc)
    {
        DateTime staleCutoff = nowUtc.AddDays(-StalledDays);
        var lastTouchByIssue = events
            .Where(e => e.ItemType == ReadingItemType.Comic)
            .GroupBy(e => e.ItemId)
            .ToDictionary(g => g.Key, g => g.Max(e => e.TimestampUtc));

        DateTime LastTouch(Issue i) => lastTouchByIssue.TryGetValue(i.Id, out var t) ? t : (i.OpenedTime ?? DateTime.MinValue);

        var result = new List<(AttentionSeries Row, DateTime Touch)>();
        foreach (var group in issues.Where(i => i.Series != null).GroupBy(i => i.Series!))
        {
            var series = group.Key;
            if (series.ReadingStatus == ReadingStatus.Dropped)
            {
                continue;
            }

            var inProgress = group.Where(i => i.IsInProgress()).ToList();
            if (inProgress.Count == 0)
            {
                continue;
            }

            var resume = inProgress.OrderByDescending(LastTouch).First();
            DateTime touch = LastTouch(resume);

            int read = group.Count(i => i.HasBeenRead());
            int total = group.Count();
            string subtitle = $"{read} of {total} read";
            bool stalled = false;
            if (touch != DateTime.MinValue && touch < staleCutoff)
            {
                stalled = true;
                int weeks = Math.Max(1, (int)Math.Round((nowUtc - touch).TotalDays / 7.0));
                subtitle += $" · dropped off {weeks}wk ago";
            }

            result.Add((new AttentionSeries(series.Id, series.Name, subtitle, resume.Id, stalled), touch));
        }

        return result
            .OrderByDescending(x => x.Touch)
            .Select(x => x.Row)
            .Take(AttentionListLimit)
            .ToList();
    }

    private static IReadOnlyList<AttentionSeries> ComputeDiveIn(List<Issue> issues, List<ReadingEvent> events)
    {
        var openedComics = events.Where(e => e.ItemType == ReadingItemType.Comic).Select(e => e.ItemId).ToHashSet();

        var result = new List<(AttentionSeries Row, int Owned)>();
        foreach (var group in issues.Where(i => i.Series != null).GroupBy(i => i.Series!))
        {
            var series = group.Key;
            if (series.ReadingStatus == ReadingStatus.Dropped)
            {
                continue;
            }

            if (group.Any(i => i.OpenCount > 0 || openedComics.Contains(i.Id)))
            {
                continue;
            }

            var numeric = group
                .Where(i => i.NumberType() == IssueNumberType.Numeric && i.NumberSortKey() is { } k && k >= 0)
                .Select(i => (int)Math.Floor(i.NumberSortKey()!.Value))
                .Distinct()
                .OrderBy(n => n)
                .ToList();

            if (numeric.Count < DiveInMinIssues || numeric[0] > DiveInStartsBy)
            {
                continue;
            }

            int span = numeric[^1] - numeric[0] + 1;
            if ((double)numeric.Count / span < DiveInOwnershipFloor)
            {
                continue;
            }

            string subtitle = $"own {numeric.Count} issues · #{numeric[0]}–{numeric[^1]}, never opened";
            result.Add((new AttentionSeries(series.Id, series.Name, subtitle, ResumeIssueId: null), numeric.Count));
        }

        return result
            .OrderByDescending(x => x.Owned)
            .Select(x => x.Row)
            .Take(AttentionListLimit)
            .ToList();
    }

    private static IReadOnlyList<AttentionSeries> ComputeAlmostDone(List<Issue> issues)
    {
        var result = new List<AttentionSeries>();
        foreach (var group in issues.Where(i => i.Series != null).GroupBy(i => i.Series!))
        {
            var series = group.Key;
            if (series.ReadingStatus == ReadingStatus.Dropped)
            {
                continue;
            }

            bool started = group.Any(i => i.HasBeenRead());
            if (!started)
            {
                continue;
            }

            int remaining = group.Count(i => i.IsUnread());
            if (remaining is < 1 or > AlmostDoneMax)
            {
                continue;
            }

            var next = group
                .Where(i => i.IsUnread())
                .OrderBy(i => i.NumberSortKey() ?? float.MaxValue)
                .FirstOrDefault();

            result.Add(new AttentionSeries(
                series.Id, series.Name,
                remaining == 1 ? "1 issue left" : $"{remaining} issues left",
                next?.Id));
        }

        return result
            .OrderBy(a => a.Subtitle)
            .Take(AttentionListLimit)
            .ToList();
    }

    private static IReadOnlyList<CollectionGap> ComputeGaps(List<Issue> issues) =>
        CollectionGapResolver.Compute(issues, CollectionGapOptions.Insights);
}

public sealed record InsightsSnapshot(
    DateTime GeneratedUtc,
    IReadOnlyList<AttentionSeries> Continue,
    IReadOnlyList<AttentionSeries> AlmostDone,
    IReadOnlyList<AttentionSeries> DiveIn,
    IReadOnlyList<CollectionGap> Gaps);

public sealed record AttentionSeries(int SeriesId, string SeriesName, string Subtitle, int? ResumeIssueId, bool IsStalled = false);

public sealed record CollectionGap(int SeriesId, string SeriesName, IReadOnlyList<int> MissingNumbers)
{
    public IReadOnlyList<int> OwnedNumbers { get; init; } = [];
}
