using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class EntityFactStore
{
    public static IReadOnlyList<EntityFact> Load(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id) =>
        context.EntityFacts.AsNoTracking().Where(f => f.Kind == kind && f.EntityId == id)
            .OrderBy(f => f.FactKind).ThenBy(f => f.Position).ToList();

    public static bool Save(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, IReadOnlyList<ProfileFact> facts)
    {
        if (facts.Count == 0) return false;
        var state = context.EntityPageStates.AsNoTracking().FirstOrDefault(s => s.Kind == kind && s.EntityId == id);
        bool keepRealName = state is not null && state.Edited.HasFlag(EntityEditedFields.RealName);
        var kinds = facts.Select(f => f.Kind).Where(k => !(keepRealName && k == EntityFactKind.RealName)).Distinct().ToList();
        if (kinds.Count == 0) return false;
        context.EntityFacts.RemoveRange(context.EntityFacts.Where(f => f.Kind == kind && f.EntityId == id && kinds.Contains(f.FactKind)));
        foreach (var factKind in kinds)
        {
            var rows = facts.Where(f => f.Kind == factKind && f.Value.Trim().Length > 0)
                .GroupBy(f => f.Value.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            for (int i = 0; i < rows.Count; i++)
                context.EntityFacts.Add(new EntityFact { Kind = kind, EntityId = id, FactKind = factKind, Position = i, Value = rows[i].Value.Trim(), Detail = rows[i].Detail });
        }

        return true;
    }

    public static void SetRealName(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, string? realName)
    {
        context.EntityFacts.RemoveRange(context.EntityFacts.Where(f => f.Kind == kind && f.EntityId == id && f.FactKind == EntityFactKind.RealName));
        if (!string.IsNullOrWhiteSpace(realName))
            context.EntityFacts.Add(new EntityFact { Kind = kind, EntityId = id, FactKind = EntityFactKind.RealName, Value = realName.Trim() });
    }

    public static IReadOnlyList<string> CreatedBy(PaperbunkrDbContext context, string creatorName, int take) =>
        context.EntityFacts.AsNoTracking()
            .Where(f => f.Kind == ComicMetadataEntityKind.Character && f.FactKind == EntityFactKind.Creator)
            .Select(f => new { f.EntityId, f.Value }).AsEnumerable()
            .Where(f => string.Equals(f.Value, creatorName, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.EntityId).Distinct().Take(take).ToList()
            .Select(id => context.Characters.Where(c => c.Id == id).Select(c => c.Name).FirstOrDefault())
            .OfType<string>().ToList();
}
