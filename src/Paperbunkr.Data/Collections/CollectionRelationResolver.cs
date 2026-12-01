using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Collections;

public static class CollectionRelationResolver
{
    public static IReadOnlyList<(Collection OtherCollection, RelationType DisplayType, int CollectionRelationId)> GetRelatedCollections(PaperbunkrDbContext context, int collectionId)
    {
        var relations = context.CollectionRelations
            .Include(r => r.SourceCollection)
            .Include(r => r.TargetCollection)
            .Where(r => r.SourceCollectionId == collectionId || r.TargetCollectionId == collectionId)
            .OrderBy(r => r.CreatedAt)
            .ToList();

        var result = new List<(Collection, RelationType, int)>();
        foreach (var relation in relations)
        {
            if (relation.SourceCollectionId == collectionId)
            {
                if (relation.TargetCollection is not null)
                {
                    var displayType = RelationTypeCatalog.All[relation.RelationType].InverseType;
                    result.Add((relation.TargetCollection, displayType, relation.Id));
                }
            }
            else if (relation.SourceCollection is not null)
            {
                result.Add((relation.SourceCollection, relation.RelationType, relation.Id));
            }
        }

        return result;
    }

    public static bool TryCreate(PaperbunkrDbContext context, int sourceCollectionId, int targetCollectionId, RelationType relationType)
    {
        if (sourceCollectionId == targetCollectionId)
        {
            return false;
        }

        bool isDuplicate = context.CollectionRelations.Any(r =>
            r.RelationType == relationType &&
            ((r.SourceCollectionId == sourceCollectionId && r.TargetCollectionId == targetCollectionId) ||
             (r.SourceCollectionId == targetCollectionId && r.TargetCollectionId == sourceCollectionId)));
        if (isDuplicate)
        {
            return false;
        }

        context.CollectionRelations.Add(new CollectionRelation
        {
            SourceCollectionId = sourceCollectionId,
            TargetCollectionId = targetCollectionId,
            RelationType = relationType,
        });
        context.SaveChanges();
        return true;
    }

    public static void Remove(PaperbunkrDbContext context, int collectionRelationId)
    {
        var relation = context.CollectionRelations.Find(collectionRelationId);
        if (relation is not null)
        {
            context.CollectionRelations.Remove(relation);
            context.SaveChanges();
        }
    }
}
