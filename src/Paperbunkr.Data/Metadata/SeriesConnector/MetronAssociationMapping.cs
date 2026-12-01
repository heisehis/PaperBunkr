using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.SeriesConnector;

public static class MetronAssociationMapping
{
    public const decimal Confidence = 0.85m;

    public const string ProviderRelationType = "associated";

    public static IReadOnlyList<InferredSeriesRelation> Map(PaperbunkrDbContext context, SeriesConnectorSnapshot snapshot)
    {
        var associations = context.SeriesAssociations.AsNoTracking().Where(a => a.Provider == ComicProvider.Metron).ToList();
        if (associations.Count == 0)
        {
            return [];
        }

        var byMetron = SeriesIdsByExternalId(context, ComicProvider.Metron);
        var byComicVine = SeriesIdsByExternalId(context, ComicProvider.ComicVine);
        var byGcd = context.Series.AsNoTracking().Where(s => s.GcdSeriesId != null)
            .Select(s => new { s.Id, Gcd = s.GcdSeriesId!.Value })
            .AsEnumerable()
            .GroupBy(s => s.Gcd.ToString(CultureInfo.InvariantCulture))
            .ToDictionary(g => g.Key, g => g.Select(s => s.Id).Distinct().ToList());

        var results = new List<InferredSeriesRelation>();
        foreach (var association in associations)
        {
            int? target = Match(association, byMetron, byComicVine, byGcd);
            if (target is not int targetId
                || !snapshot.Series.TryGetValue(association.SeriesId, out var source)
                || !snapshot.Series.TryGetValue(targetId, out var other)
                || !SeriesConnectorGuards.SameContentFamily(source, other)
                || SeriesConnectorGuards.IsBlocked(snapshot, source.Id, targetId))
            {
                continue;
            }

            results.Add(new InferredSeriesRelation(source.Id, targetId, RelationType.Related, Confidence, "Metron",
                RelationEvidenceProvider.Metron, association.ExternalSeriesId));
        }

        return results;
    }

    internal static int? Match(
        SeriesAssociation association,
        IReadOnlyDictionary<string, List<int>> byMetron,
        IReadOnlyDictionary<string, List<int>> byComicVine,
        IReadOnlyDictionary<string, List<int>> byGcd)
    {
        foreach (var (lookup, key) in new[]
        {
            (byMetron, association.ExternalSeriesId),
            (byComicVine, association.ComicVineSeriesId?.ToString(CultureInfo.InvariantCulture)),
            (byGcd, association.GcdSeriesId?.ToString(CultureInfo.InvariantCulture)),
        })
        {
            if (key is null || !lookup.TryGetValue(key, out var ids))
            {
                continue;
            }

            var others = ids.Where(id => id != association.SeriesId).ToList();
            return others.Count == 1 ? others[0] : null;
        }

        return null;
    }

    public static Dictionary<string, List<int>> SeriesIdsByExternalId(PaperbunkrDbContext context, ComicProvider provider) =>
        context.ComicMetadataExternalIds.AsNoTracking()
            .Where(x => x.EntityKind == ComicMetadataEntityKind.Series && x.Provider == provider)
            .Select(x => new { x.ExternalId, x.EntityId })
            .AsEnumerable()
            .GroupBy(x => x.ExternalId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.EntityId).Distinct().ToList());
}
