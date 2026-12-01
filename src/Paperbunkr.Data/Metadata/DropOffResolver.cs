using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record DropOffSeries(int SeriesId, string SeriesName, int IssuesRead, int? NextIssueId);

public sealed record DropOffWatch(int Cliff, int StalledSeriesCount, IReadOnlyList<DropOffSeries> AtRisk)
{
    public string Headline
    {
        get
        {
            string stop = Cliff == 1 ? "You often stop after about 1 issue." : $"You often stop after about {Cliff} issues.";
            string many = AtRisk.Count == 1 ? "1 series is" : $"{AtRisk.Count} series are";
            return Cliff == 1 ? $"{stop} {many} on a first issue." : $"{stop} {many} at issue {Cliff - 1}.";
        }
    }
}

public static class DropOffResolver
{
    public const int MinStalledSeries = 5;

    public const int AtRiskLimit = 8;

    public static DropOffWatch? Build(PaperbunkrDbContext context, DateTime nowUtc)
    {
        var series = context.Series.AsNoTracking().Include(s => s.Issues).ThenInclude(i => i.MetadataProposals).AsSplitQuery().ToList();
        var lastEvent = context.ReadingEvents.AsNoTracking()
            .Where(e => e.ItemType == ReadingItemType.Comic && e.SeriesId != null)
            .GroupBy(e => e.SeriesId!.Value)
            .Select(g => new { SeriesId = g.Key, Last = g.Max(e => e.TimestampUtc) })
            .ToDictionary(x => x.SeriesId, x => x.Last);

        return Build(series, id => lastEvent.TryGetValue(id, out var last) ? last : null, nowUtc);
    }

    public static DropOffWatch? Build(IEnumerable<Series> series, Func<int, DateTime?> lastEventUtc, DateTime nowUtc)
    {
        DateTime staleCutoff = nowUtc.AddDays(-InsightsResolver.StalledDays);
        var stallPoints = new List<int>();
        var active = new List<(Series Series, SeriesProgress Progress)>();

        foreach (var s in series)
        {
            if (s.ReadingStatus is ReadingStatus.Dropped or ReadingStatus.Completed)
            {
                continue;
            }

            var progress = SeriesProgress.Of(s.Issues, lastEventUtc(s.Id));
            if (progress.UnreadCount == 0 || progress.LastReadUtc is not { } last)
            {
                continue;
            }

            if (last < staleCutoff)
            {
                if (progress.ReadCount >= 1)
                {
                    stallPoints.Add(progress.ReadCount);
                }
            }
            else if (s.ReadingStatus != ReadingStatus.Paused)
            {
                active.Add((s, progress));
            }
        }

        if (stallPoints.Count < MinStalledSeries)
        {
            return null;
        }

        int cliff = stallPoints.GroupBy(p => p).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;

        var atRisk = active
            .Where(a => a.Progress.ReadCount == cliff - 1)
            .OrderByDescending(a => a.Progress.LastReadUtc)
            .Take(AtRiskLimit)
            .Select(a => new DropOffSeries(a.Series.Id, a.Series.Name, a.Progress.ReadCount, NextIssueId(a.Series)))
            .ToList();

        return atRisk.Count == 0 ? null : new DropOffWatch(cliff, stallPoints.Count, atRisk);
    }

    private static int? NextIssueId(Series series) =>
        series.Issues
            .Where(i => !i.IsPlaceholder && !i.FileIsMissing && !i.HasBeenRead())
            .OrderByDescending(i => i.IsInProgress())
            .ThenBy(i => i.NumberSortKey() ?? float.MaxValue)
            .ThenBy(i => i.Id)
            .FirstOrDefault()?.Id;
}
