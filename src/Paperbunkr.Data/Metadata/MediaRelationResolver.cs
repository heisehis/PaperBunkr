using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum MediaRelationEndpointKind
{
    Series,
    Collection,
}

public sealed record MediaRelationEndpoint(
    MediaRelationEndpointKind Kind,
    Series? Series,
    Collection? Collection,
    RelationType DisplayType,
    int MediaRelationId);

internal static class MediaRelationResolver
{
    public static IReadOnlyList<MediaRelationEndpoint> GetRelatedFromSeries(PaperbunkrDbContext context, int seriesId)
    {
        var relations = context.MediaRelations
            .Include(m => m.SourceSeries)
            .Include(m => m.TargetSeries)
            .Include(m => m.SourceCollection)
            .Include(m => m.TargetCollection)
            .Where(m => m.SourceSeriesId == seriesId || m.TargetSeriesId == seriesId)
            .OrderBy(m => m.CreatedAt)
            .ToList();

        var result = new List<MediaRelationEndpoint>();
        foreach (var relation in relations)
        {
            if (relation.SourceSeriesId == seriesId)
            {
                var displayType = RelationTypeCatalog.All[relation.RelationType].InverseType;
                AddOtherSide(result, relation, isSource: false, displayType);
            }
            else
            {
                AddOtherSide(result, relation, isSource: true, relation.RelationType);
            }
        }

        return result;
    }

    public static IReadOnlyList<MediaRelationEndpoint> GetRelatedFromCollection(PaperbunkrDbContext context, int collectionId)
    {
        var relations = context.MediaRelations
            .Include(m => m.SourceSeries)
            .Include(m => m.TargetSeries)
            .Include(m => m.SourceCollection)
            .Include(m => m.TargetCollection)
            .Where(m => m.SourceCollectionId == collectionId || m.TargetCollectionId == collectionId)
            .OrderBy(m => m.CreatedAt)
            .ToList();

        var result = new List<MediaRelationEndpoint>();
        foreach (var relation in relations)
        {
            if (relation.SourceCollectionId == collectionId)
            {
                var displayType = RelationTypeCatalog.All[relation.RelationType].InverseType;
                AddOtherSide(result, relation, isSource: false, displayType);
            }
            else
            {
                AddOtherSide(result, relation, isSource: true, relation.RelationType);
            }
        }

        return result;
    }

    private static void AddOtherSide(List<MediaRelationEndpoint> result, MediaRelation relation, bool isSource, RelationType displayType)
    {
        var series = isSource ? relation.SourceSeries : relation.TargetSeries;
        var collection = isSource ? relation.SourceCollection : relation.TargetCollection;

        if (series is not null)
        {
            result.Add(new MediaRelationEndpoint(MediaRelationEndpointKind.Series, series, null, displayType, relation.Id));
        }
        else if (collection is not null)
        {
            result.Add(new MediaRelationEndpoint(MediaRelationEndpointKind.Collection, null, collection, displayType, relation.Id));
        }
    }

    public static bool TryCreate(
        PaperbunkrDbContext context,
        MediaRelationEndpointKind sourceKind,
        int sourceId,
        MediaRelationEndpointKind targetKind,
        int targetId,
        RelationType relationType)
    {
        if (sourceKind == MediaRelationEndpointKind.Collection && targetKind == MediaRelationEndpointKind.Collection)
        {
            return false;
        }

        if (sourceKind == targetKind && sourceId == targetId)
        {
            return false;
        }

        bool isDuplicate = context.MediaRelations
            .Where(m => m.RelationType == relationType)
            .AsEnumerable()
            .Any(m =>
                (MatchesSide(m.SourceSeriesId, m.SourceCollectionId, sourceKind, sourceId) && MatchesSide(m.TargetSeriesId, m.TargetCollectionId, targetKind, targetId)) ||
                (MatchesSide(m.SourceSeriesId, m.SourceCollectionId, targetKind, targetId) && MatchesSide(m.TargetSeriesId, m.TargetCollectionId, sourceKind, sourceId)));
        if (isDuplicate)
        {
            return false;
        }

        var relation = new MediaRelation
        {
            SourceSeriesId = sourceKind == MediaRelationEndpointKind.Series ? sourceId : null,
            SourceCollectionId = sourceKind == MediaRelationEndpointKind.Collection ? sourceId : null,
            TargetSeriesId = targetKind == MediaRelationEndpointKind.Series ? targetId : null,
            TargetCollectionId = targetKind == MediaRelationEndpointKind.Collection ? targetId : null,
            RelationType = relationType,
        };
        relation.Evidence.Add(new RelationEvidence { MediaRelation = relation, Provider = RelationEvidenceProvider.User, Confidence = 1.0m });
        context.MediaRelations.Add(relation);
        context.SaveChanges();
        return true;
    }

    public static bool TryCreate(PaperbunkrDbContext context, int sourceSeriesId, int targetSeriesId, RelationType relationType) =>
        TryCreate(context, MediaRelationEndpointKind.Series, sourceSeriesId, MediaRelationEndpointKind.Series, targetSeriesId, relationType);

    private static bool MatchesSide(int? seriesId, int? collectionId, MediaRelationEndpointKind kind, int id) =>
        kind == MediaRelationEndpointKind.Series ? seriesId == id : collectionId == id;

    public static void Remove(PaperbunkrDbContext context, int mediaRelationId)
    {
        var relation = context.MediaRelations.Find(mediaRelationId);
        if (relation is not null)
        {
            if (relation.SourceSeriesId is int a && relation.TargetSeriesId is int b && a != b
                && context.RelationEvidence.Any(e => e.MediaRelationId == relation.Id && AutomaticProviders.Contains(e.Provider)))
            {
                AddDismissal(context, a, b);
            }

            context.MediaRelations.Remove(relation);
            context.SaveChanges();
        }
    }

    private static readonly RelationEvidenceProvider[] AutomaticProviders =
        { RelationEvidenceProvider.Gcd, RelationEvidenceProvider.Inferred, RelationEvidenceProvider.Metron, RelationEvidenceProvider.Wikidata };

    public static void DismissSeriesPair(PaperbunkrDbContext context, int seriesA, int seriesB)
    {
        if (seriesA == seriesB)
        {
            return;
        }

        AddDismissal(context, seriesA, seriesB);
        context.SaveChanges();
    }

    private static void AddDismissal(PaperbunkrDbContext context, int a, int b)
    {
        int lower = Math.Min(a, b), higher = Math.Max(a, b);
        if (!context.SeriesRelationDismissals.Any(d => d.LowerSeriesId == lower && d.HigherSeriesId == higher)
            && !context.SeriesRelationDismissals.Local.Any(d => d.LowerSeriesId == lower && d.HigherSeriesId == higher))
        {
            context.SeriesRelationDismissals.Add(new SeriesRelationDismissal { LowerSeriesId = lower, HigherSeriesId = higher });
        }
    }
}
