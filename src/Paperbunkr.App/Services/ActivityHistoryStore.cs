using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record ActivityHistoryFilter(
    string? Search = null,
    ActivityJobKind? Kind = null,
    TimeSpan? MaxAge = null,
    bool FailuresOnly = false);

public static class ActivityHistoryStore
{
    public const int MinRowsRetained = 200;

    public static readonly TimeSpan MaxRetentionAge = TimeSpan.FromDays(30);

    public static void Record(ActivityRun run)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.ActivityRuns.Add(run);
        context.SaveChanges();
    }

    public static IReadOnlyList<ActivityRun> Query(ActivityHistoryFilter filter, int skip, int take)
    {
        using var context = PaperbunkrDb.CreateContext();
        IQueryable<ActivityRun> q = context.ActivityRuns.AsNoTracking().OrderByDescending(r => r.StartedUtc);

        if (filter.Kind is { } kind)
        {
            q = q.Where(r => r.Kind == kind);
        }

        if (filter.MaxAge is { } age)
        {
            var cutoff = DateTime.UtcNow - age;
            q = q.Where(r => r.StartedUtc >= cutoff);
        }

        if (filter.FailuresOnly)
        {
            q = q.Where(r => r.Status == ActivityRunStatus.Failed || (r.ItemsFailed != null && r.ItemsFailed > 0));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string term = filter.Search.Trim();
            q = q.Where(r => EF.Functions.Like(r.Title, $"%{term}%")
                             || (r.ResultSummary != null && EF.Functions.Like(r.ResultSummary, $"%{term}%")));
        }

        return q.Skip(skip).Take(take).ToList();
    }

    public static void PruneOnStartup()
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            int total = context.ActivityRuns.Count();
            if (total <= MinRowsRetained)
            {
                return;
            }

            var ageCutoff = DateTime.UtcNow - MaxRetentionAge;

            var nthNewestStarted = context.ActivityRuns
                .Where(r => !(r.Trigger == ActivityTrigger.Scheduled && r.Status == ActivityRunStatus.Succeeded))
                .OrderByDescending(r => r.StartedUtc)
                .Skip(MinRowsRetained - 1)
                .Select(r => r.StartedUtc)
                .FirstOrDefault();

            var effectiveCutoff = ageCutoff < nthNewestStarted ? ageCutoff : nthNewestStarted;

            context.ActivityRuns
                .Where(r => r.StartedUtc < effectiveCutoff)
                .ExecuteDelete();
        }
        catch
        {
        }
    }
}
