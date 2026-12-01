using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class SeriesFamilyResolver
{
    public static IReadOnlyList<Series> GetFamily(PaperbunkrDbContext context, int seriesId, bool characterAware = false)
    {
        var visited = new HashSet<int> { seriesId };
        var queue = new Queue<int>();
        queue.Enqueue(seriesId);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();

            var neighbours = MediaRelationResolver.GetRelatedFromSeries(context, current)
                .Where(r => r.Kind == MediaRelationEndpointKind.Series)
                .Select(r => r.Series!.Id)
                .Concat(ContinuityResolver.GetOtherSeriesSharingContinuity(context, current).Select(s => s.Id));

            foreach (int neighbour in neighbours)
            {
                if (visited.Add(neighbour))
                {
                    queue.Enqueue(neighbour);
                }
            }
        }

        if (characterAware)
        {
            foreach (int shared in CharacterResolver.GetSeriesIdsSharingCharacterWith(context, visited))
            {
                visited.Add(shared);
            }
        }

        return context.Series
            .Include(s => s.Issues)
            .Where(s => visited.Contains(s.Id))
            .OrderBy(s => s.Name)
            .ToList();
    }
}
