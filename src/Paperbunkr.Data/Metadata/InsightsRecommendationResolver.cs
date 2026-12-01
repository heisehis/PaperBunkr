using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class InsightsRecommendationResolver
{
    public static InsightsRecommendationSeed? GetSeedWithRecommendations(PaperbunkrDbContext context)
    {
        var candidateSeeds = context.ReadingEvents.AsNoTracking()
            .Where(e => e.Kind == ReadingEventKind.Finished && e.SeriesId != null)
            .ToList()
            .GroupBy(e => e.SeriesId!.Value)
            .Select(g => (SeriesId: g.Key, LatestFinish: g.Max(e => e.TimestampUtc)))
            .OrderByDescending(x => x.LatestFinish)
            .Take(5)
            .Select(x => x.SeriesId)
            .ToList();

        if (candidateSeeds.Count == 0)
        {
            return null;
        }

        var homeExclusionSet = BuildHomeExclusionSet(context);

        foreach (int seedId in candidateSeeds)
        {
            var recommendations = RecommendationResolver.GetRecommendations(context, seedId, limit: 20)
                .Where(r => !homeExclusionSet.Contains(r.TargetSeriesId))
                .Take(6)
                .ToList();

            if (recommendations.Count == 0)
            {
                continue;
            }

            string? seedName = context.Series.AsNoTracking().Where(s => s.Id == seedId).Select(s => s.Name).FirstOrDefault();
            if (seedName is null)
            {
                continue;
            }

            return new InsightsRecommendationSeed(seedId, seedName, recommendations);
        }

        return null;
    }

    private static HashSet<int> BuildHomeExclusionSet(PaperbunkrDbContext context)
    {
        var exclusion = new HashSet<int>();
        foreach (int homeSeedId in HomeFeedResolver.GetRecentlyOpenedSeriesIds(context))
        {
            foreach (var candidate in RecommendationResolver.GetRecommendations(context, homeSeedId))
            {
                exclusion.Add(candidate.TargetSeriesId);
            }
        }

        return exclusion;
    }
}

public sealed record InsightsRecommendationSeed(int SeedSeriesId, string SeedSeriesName, IReadOnlyList<RecommendationCandidate> Recommendations);
