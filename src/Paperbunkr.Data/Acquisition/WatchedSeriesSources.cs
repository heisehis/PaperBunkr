using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class WatchedSeriesSources
{
    public static IReadOnlyDictionary<int, string?> Badges(PaperbunkrDbContext context, IReadOnlyList<WatchedSeries> watched)
    {
        var owners = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series)
            .Select(e => new { e.Provider, e.ExternalId, e.EntityId })
            .ToList()
            .GroupBy(e => (e.Provider, e.ExternalId))
            .ToDictionary(g => g.Key, g => g.First().EntityId);

        int? LocalSeries(WatchedSeries series) =>
            series.SeriesId ?? (owners.TryGetValue((series.Provider, series.ExternalVolumeId.ToString(System.Globalization.CultureInfo.InvariantCulture)), out int id) ? id : null);

        var byLocal = watched
            .Select(w => (Watched: w, Local: LocalSeries(w)))
            .Where(x => x.Local is not null)
            .GroupBy(x => x.Local!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Watched.Provider).Distinct().OrderBy(p => p).ToList());

        var badges = new Dictionary<int, string?>();
        foreach (var series in watched)
        {
            var providers = LocalSeries(series) is int local && byLocal.TryGetValue(local, out var shared)
                ? shared
                : new List<ComicProvider> { series.Provider };
            badges[series.Id] = BadgeText(providers);
        }

        return badges;
    }

    public static string? BadgeText(IReadOnlyList<ComicProvider> providers)
    {
        if (providers.Count >= 2)
        {
            return string.Join(" + ", providers.Select(ComicProviderFactory.DisplayName));
        }

        return providers.Count == 1 && providers[0] != ComicProvider.ComicVine ? ComicProviderFactory.DisplayName(providers[0]) : null;
    }
}
