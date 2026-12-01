using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record DismissedRecommendationRow(int SeriesId, string SeriesName, DateTime DismissedUtc);

public static class DismissedRecommendations
{
    public static void Dismiss(PaperbunkrDbContext context, int seriesId, DateTime nowUtc)
    {
        if (context.DismissedRecommendations.Any(d => d.SeriesId == seriesId))
        {
            return;
        }

        context.DismissedRecommendations.Add(new DismissedRecommendation { SeriesId = seriesId, DismissedUtc = nowUtc });
        context.SaveChanges();
    }

    public static void Restore(PaperbunkrDbContext context, int seriesId)
    {
        var rows = context.DismissedRecommendations.Where(d => d.SeriesId == seriesId).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        context.DismissedRecommendations.RemoveRange(rows);
        context.SaveChanges();
    }

    public static HashSet<int> GetIds(PaperbunkrDbContext context)
        => context.DismissedRecommendations.Select(d => d.SeriesId).ToHashSet();

    public static IReadOnlyList<DismissedRecommendationRow> List(PaperbunkrDbContext context)
        => context.DismissedRecommendations
            .Join(context.Series, d => d.SeriesId, s => s.Id, (d, s) => new { d.SeriesId, s.Name, d.DismissedUtc })
            .ToList()
            .OrderByDescending(x => x.DismissedUtc)
            .Select(x => new DismissedRecommendationRow(x.SeriesId, x.Name, x.DismissedUtc))
            .ToList();
}
