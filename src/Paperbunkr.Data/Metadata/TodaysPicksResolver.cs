using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum PickGroup
{
    NextUp,

    JustIn,

    Try,

    Wildcard,
}

public enum PickIcon
{
    Next,

    List,

    Arrived,

    Spark,

    Shuffle,
}

public sealed record PickAfterItem(int IssueId, int SeriesId, string Label);

public sealed record TodaysPick(
    int IssueId,
    int SeriesId,
    PickGroup Group,
    PickIcon Icon,
    string Reason,
    string AfterLabel,
    IReadOnlyList<PickAfterItem> After,
    string AfterNote);

public sealed record TodaysPicksResult(IReadOnlyList<TodaysPick> Picks, IReadOnlyList<TodaysPick> Spares);

public static class TodaysPicksResolver
{
    public const int DefaultCount = 7;
    public const int NextUpMax = 3;
    public const int JustInMax = 2;
    public const int WildcardMax = 3;
    public const int SpareCount = 2;
    public const int ArrivalDays = 14;

    public static TodaysPicksResult Build(PaperbunkrDbContext context, DateTime nowUtc, DateOnly localDate,
        IReadOnlySet<int> skippedSeriesIds, int count = DefaultCount, int reshuffle = 0)
    {
        var series = context.Series.AsNoTracking().Include(s => s.Issues).AsSplitQuery().ToList();
        var seriesById = series.ToDictionary(s => s.Id);
        var dismissed = DismissedRecommendations.GetIds(context);
        var recentSeeds = HomeFeedResolver.GetRecentlyOpenedSeriesIds(context);
        var upNext = UpNextResolver.Build(context, nowUtc, NextUpMax + skippedSeriesIds.Count + 2);
        var picksSource = HomeFeedResolver.GetSpotlightPicks(context, new Random(localDate.DayNumber + (reshuffle * 7919)), count: count + SpareCount + 6, nowUtc: nowUtc, newArrivalSlots: 0)
            .ToList();
        var recommendationTargets = new List<(int SeedId, int TargetId)>();
        foreach (int seedId in recentSeeds)
        {
            foreach (var candidate in RecommendationResolver.GetRecommendations(context, seedId))
            {
                recommendationTargets.Add((seedId, candidate.TargetSeriesId));
            }
        }

        return Compose(seriesById, upNext, picksSource.Select(i => (i.SeriesId, i.Id)).ToList(), recommendationTargets, dismissed,
            nowUtc, skippedSeriesIds, count);
    }

    public static TodaysPicksResult Compose(
        IReadOnlyDictionary<int, Series> seriesById,
        IReadOnlyList<UpNextItem> upNext,
        IReadOnlyList<(int SeriesId, int IssueId)> wildcardSource,
        IReadOnlyList<(int SeedId, int TargetId)> recommendationTargets,
        IReadOnlySet<int> dismissed,
        DateTime nowUtc,
        IReadOnlySet<int> skippedSeriesIds,
        int count)
    {
        var used = new HashSet<int>(skippedSeriesIds);
        var picks = new List<TodaysPick>();

        foreach (var item in upNext)
        {
            if (picks.Count(p => p.Group == PickGroup.NextUp) >= NextUpMax)
            {
                break;
            }

            if (used.Contains(item.SeriesId) || !seriesById.TryGetValue(item.SeriesId, out var s))
            {
                continue;
            }

            var issue = s.Issues.FirstOrDefault(i => i.Id == item.IssueId);
            if (issue is null)
            {
                continue;
            }

            used.Add(item.SeriesId);
            picks.Add(Make(s, issue, PickGroup.NextUp, item.Reason == UpNextReason.NextInList ? PickIcon.List : PickIcon.Next, item.ReasonText, nowUtc));
        }

        var cutoff = nowUtc.AddDays(-ArrivalDays);
        var arrivals = seriesById.Values
            .Where(s => !used.Contains(s.Id) && s.ReadingStatus is not (ReadingStatus.Dropped or ReadingStatus.Paused))
            .Select(s => (Series: s, Issue: FirstUnreadAddedSince(s, cutoff)))
            .Where(x => x.Issue is not null)
            .OrderByDescending(x => x.Issue!.AddedTime)
            .Take(JustInMax)
            .ToList();
        foreach (var (s, issue) in arrivals)
        {
            used.Add(s.Id);
            bool isNewSeries = s.Issues.Where(i => !i.IsPlaceholder).All(i => i.AddedTime is DateTime added && added >= cutoff);
            string when = ArrivedWhen(issue!.AddedTime!.Value, nowUtc);
            string reason = isNewSeries ? $"New series, {when.ToLowerInvariant()}" : when;
            picks.Add(Make(s, issue, PickGroup.JustIn, PickIcon.Arrived, reason, nowUtc, arrivedSince: cutoff));
        }

        foreach (var (seedId, targetId) in recommendationTargets)
        {
            if (picks.Any(p => p.Group == PickGroup.Try))
            {
                break;
            }

            if (dismissed.Contains(targetId) || used.Contains(targetId) || !seriesById.TryGetValue(targetId, out var target)
                || !seriesById.TryGetValue(seedId, out var seed))
            {
                continue;
            }

            var issue = FirstUnread(target);
            if (issue is null)
            {
                continue;
            }

            used.Add(targetId);
            var seedIssue = seed.Issues.Where(i => !i.IsPlaceholder).OrderBy(i => i.NumberSortKey() ?? float.MaxValue).ThenBy(i => i.Id).FirstOrDefault();
            var tryPick = Make(target, issue, PickGroup.Try, PickIcon.Spark, $"Because you read {seed.Name}", nowUtc);
            if (seedIssue is not null)
            {
                tryPick = tryPick with
                {
                    AfterLabel = "You read",
                    After = new[] { new PickAfterItem(seedIssue.Id, seed.Id, seed.Name) },
                    AfterNote = $"{target.Issues.Count(i => !i.IsPlaceholder)} issues in the run",
                };
            }

            picks.Add(tryPick);
        }

        var wildcards = new List<TodaysPick>();
        foreach (var (seriesId, issueId) in wildcardSource)
        {
            if (used.Contains(seriesId) || !seriesById.TryGetValue(seriesId, out var s) || s.ReadingStatus is ReadingStatus.Dropped)
            {
                continue;
            }

            var issue = s.Issues.FirstOrDefault(i => i.Id == issueId);
            if (issue is null)
            {
                continue;
            }

            used.Add(seriesId);
            wildcards.Add(Make(s, issue, PickGroup.Wildcard, PickIcon.Shuffle, "A wildcard from your unread shelf", nowUtc));
        }

        int wildcardSlots = Math.Clamp(count - picks.Count, picks.Count == 0 ? 1 : 0, WildcardMax);
        picks.AddRange(wildcards.Take(wildcardSlots));
        var spares = wildcards.Skip(wildcardSlots).Take(SpareCount).ToList();
        return new TodaysPicksResult(picks, spares);
    }

    private static Issue? FirstUnread(Series s) => s.Issues
        .Where(i => !i.IsPlaceholder && !i.FileIsMissing && !string.IsNullOrEmpty(i.FilePath) && i.IsUnread())
        .OrderBy(i => i.NumberSortKey() ?? float.MaxValue)
        .ThenBy(i => i.Id)
        .FirstOrDefault();

    private static Issue? FirstUnreadAddedSince(Series s, DateTime cutoff) => s.Issues
        .Where(i => !i.IsPlaceholder && !i.FileIsMissing && !string.IsNullOrEmpty(i.FilePath) && i.IsUnread() && i.AddedTime is DateTime added && added >= cutoff)
        .OrderBy(i => i.NumberSortKey() ?? float.MaxValue)
        .ThenBy(i => i.Id)
        .FirstOrDefault();

    private static string ArrivedWhen(DateTime addedUtc, DateTime nowUtc)
    {
        var local = addedUtc.ToLocalTime().Date;
        int days = (nowUtc.ToLocalTime().Date - local).Days;
        return days switch
        {
            <= 0 => "Arrived today",
            1 => "Arrived yesterday",
            _ => $"Arrived {days} days ago",
        };
    }

    private static string Label(Issue issue) =>
        issue.EffectiveNumber() is { Length: > 0 } number ? $"#{number}" : issue.EffectiveTitle() ?? "Issue";

    private static TodaysPick Make(Series s, Issue issue, PickGroup group, PickIcon icon, string reason, DateTime nowUtc, DateTime? arrivedSince = null)
    {
        var unreadAfter = s.Issues
            .Where(i => i.Id != issue.Id && !i.IsPlaceholder && !i.FileIsMissing && !string.IsNullOrEmpty(i.FilePath) && i.IsUnread())
            .OrderBy(i => i.NumberSortKey() ?? float.MaxValue)
            .ThenBy(i => i.Id)
            .ToList();
        var following = unreadAfter.Where(i => (i.NumberSortKey() ?? float.MaxValue) >= (issue.NumberSortKey() ?? float.MinValue)).ToList();
        if (following.Count == 0)
        {
            following = unreadAfter;
        }

        string label = group == PickGroup.JustIn ? "Also here" : group == PickGroup.Wildcard ? "Same series" : "After this";
        var picked = following.Take(2).Select(i => new PickAfterItem(i.Id, s.Id, Label(i))).ToList();
        string note;
        if (group == PickGroup.JustIn && arrivedSince is DateTime since)
        {
            int added = s.Issues.Count(i => i.AddedTime is DateTime a && a >= since);
            note = added > 1 ? $"{added} issues added" : unreadAfter.Count > 0 ? $"{unreadAfter.Count} more unread" : "Just this one";
        }
        else if (unreadAfter.Count == 0)
        {
            label = "Last unread";
            note = "Then the run is done";
        }
        else
        {
            note = unreadAfter.Count == 1 ? "1 more, then the run is done" : $"{unreadAfter.Count} more unread";
        }

        return new TodaysPick(issue.Id, s.Id, group, icon, reason, label, picked, note);
    }
}
