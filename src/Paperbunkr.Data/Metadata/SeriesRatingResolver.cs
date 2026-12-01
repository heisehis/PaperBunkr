using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class SeriesRatingResolver
{
    public static float? Recompute(Series series)
    {
        var rated = series.Issues.Where(i => i.Rating is > 0).Select(i => i.Rating!.Value).ToList();
        return rated.Count > 0 ? rated.Average() : null;
    }

    public static int Apply(PaperbunkrDbContext context, IReadOnlyCollection<int> seriesIds)
    {
        if (seriesIds.Count == 0)
        {
            return 0;
        }

        var ids = seriesIds.ToList();
        var averages = context.Issues
            .Where(i => ids.Contains(i.SeriesId) && i.Rating != null && i.Rating > 0)
            .GroupBy(i => i.SeriesId)
            .Select(g => new { SeriesId = g.Key, Average = g.Average(i => i.Rating!.Value) })
            .ToDictionary(x => x.SeriesId, x => (float?)x.Average);

        int changed = 0;
        foreach (var series in context.Series.Where(s => ids.Contains(s.Id)).ToList())
        {
            float? rating = averages.TryGetValue(series.Id, out var average) ? average : null;
            if (series.Rating != rating)
            {
                series.Rating = rating;
                changed++;
            }
        }

        if (changed > 0)
        {
            context.SaveChanges();
        }

        return changed;
    }
}
