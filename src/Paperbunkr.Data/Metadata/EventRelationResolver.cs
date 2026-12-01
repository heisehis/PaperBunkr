using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class EventRelationResolver
{
    public static IReadOnlyList<(StoryEvent OtherEvent, RelationType DisplayType, int EventRelationId)> GetRelatedEvents(PaperbunkrDbContext context, int storyEventId)
    {
        var relations = context.EventRelations
            .Include(r => r.SourceEvent)
            .Include(r => r.TargetEvent)
            .Where(r => r.SourceEventId == storyEventId || r.TargetEventId == storyEventId)
            .OrderBy(r => r.CreatedAt)
            .ToList();

        var result = new List<(StoryEvent, RelationType, int)>();
        foreach (var relation in relations)
        {
            if (relation.SourceEventId == storyEventId)
            {
                if (relation.TargetEvent is not null)
                {
                    result.Add((relation.TargetEvent, relation.RelationType, relation.Id));
                }
            }
            else if (relation.SourceEvent is not null)
            {
                var displayType = RelationTypeCatalog.All[relation.RelationType].InverseType;
                result.Add((relation.SourceEvent, displayType, relation.Id));
            }
        }

        return result;
    }

    public static bool TryCreate(PaperbunkrDbContext context, int sourceEventId, int targetEventId, RelationType relationType)
    {
        if (sourceEventId == targetEventId)
        {
            return false;
        }

        bool isDuplicate = context.EventRelations.Any(r =>
            r.RelationType == relationType &&
            ((r.SourceEventId == sourceEventId && r.TargetEventId == targetEventId) ||
             (r.SourceEventId == targetEventId && r.TargetEventId == sourceEventId)));
        if (isDuplicate)
        {
            return false;
        }

        var relation = new EventRelation { SourceEventId = sourceEventId, TargetEventId = targetEventId, RelationType = relationType };
        relation.Evidence.Add(new EventRelationEvidence { EventRelation = relation, Provider = RelationEvidenceProvider.User, Confidence = 1.0m });
        context.EventRelations.Add(relation);
        context.SaveChanges();
        return true;
    }

    public static IReadOnlyList<(StoryEvent Event, int Depth)> GetEventFamily(PaperbunkrDbContext context, int rootEventId)
    {
        var root = context.StoryEvents.FirstOrDefault(e => e.Id == rootEventId);
        if (root is null)
        {
            return System.Array.Empty<(StoryEvent, int)>();
        }

        var depthById = new Dictionary<int, int> { [rootEventId] = 0 };
        var order = new List<StoryEvent> { root };
        var queue = new Queue<int>();
        queue.Enqueue(rootEventId);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            int nextDepth = depthById[current] + 1;

            foreach (var (other, _, _) in GetRelatedEvents(context, current))
            {
                if (depthById.TryAdd(other.Id, nextDepth))
                {
                    order.Add(other);
                    queue.Enqueue(other.Id);
                }
            }
        }

        return order
            .Select(e => (e, depthById[e.Id]))
            .OrderBy(t => t.Item2)
            .ThenBy(t => t.e.Name)
            .ToList();
    }

    public static void Remove(PaperbunkrDbContext context, int eventRelationId)
    {
        var relation = context.EventRelations.Find(eventRelationId);
        if (relation is not null)
        {
            context.EventRelations.Remove(relation);
            context.SaveChanges();
        }
    }
}
