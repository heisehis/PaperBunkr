using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record EntityMergePreview(int SourceId, string SourceName, int AppearanceCount, int SeriesCount);

public static class EntityIdentity
{
    public static Dictionary<string, string> AliasMap(PaperbunkrDbContext context, ComicMetadataEntityKind kind)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var aliases = context.EntityAliases.AsNoTracking().Where(a => a.Kind == kind).Select(a => new { a.EntityId, a.Name }).ToList();
        if (aliases.Count == 0) return map;
        var names = NamesById(context, kind, aliases.Select(a => a.EntityId).Distinct().ToList());
        foreach (var alias in aliases)
        {
            if (names.TryGetValue(alias.EntityId, out var name)) map[alias.Name.Trim()] = name.Trim();
        }

        return map;
    }

    public static IReadOnlyList<string> Canonical(PaperbunkrDbContext context, ComicMetadataEntityKind kind, IReadOnlyList<string> names)
    {
        var map = AliasMap(context, kind);
        return map.Count == 0 ? names : names.Select(n => map.GetValueOrDefault(n.Trim(), n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static int? FindByAlias(PaperbunkrDbContext context, ComicMetadataEntityKind kind, string name)
    {
        string key = name.Trim();
        return context.EntityAliases.AsNoTracking().Where(a => a.Kind == kind).Select(a => new { a.EntityId, a.Name }).AsEnumerable()
            .Where(a => string.Equals(a.Name.Trim(), key, StringComparison.OrdinalIgnoreCase)).Select(a => (int?)a.EntityId).FirstOrDefault();
    }

    public static HashSet<int> Protected(PaperbunkrDbContext context, ComicMetadataEntityKind kind)
    {
        var ids = context.EntityPageStates.AsNoTracking().Where(s => s.Kind == kind && (s.IsPinned || s.Edited != EntityEditedFields.None))
            .Select(s => s.EntityId).ToHashSet();
        ids.UnionWith(context.EntityAliases.AsNoTracking().Where(a => a.Kind == kind).Select(a => a.EntityId).ToList());
        return ids;
    }

    public static EntityPageState State(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id)
    {
        var state = context.EntityPageStates.FirstOrDefault(s => s.Kind == kind && s.EntityId == id);
        if (state is null)
        {
            state = new EntityPageState { Kind = kind, EntityId = id };
            context.EntityPageStates.Add(state);
        }

        return state;
    }

    public static bool IsPinned(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id) =>
        context.EntityPageStates.AsNoTracking().Any(s => s.Kind == kind && s.EntityId == id && s.IsPinned);

    public static void SetPinned(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, bool pinned)
    {
        State(context, kind, id).IsPinned = pinned;
        context.SaveChanges();
    }

    public static IReadOnlyList<string> MergedNames(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id) =>
        context.EntityAliases.AsNoTracking().Where(a => a.Kind == kind && a.EntityId == id).Select(a => a.Name).ToList()
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    public static IReadOnlyList<int> IssueIds(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id) => kind switch
    {
        ComicMetadataEntityKind.Character => context.CharacterAppearances.Where(a => a.CharacterId == id).Select(a => a.IssueId).Distinct().ToList(),
        ComicMetadataEntityKind.Team => context.TeamAppearances.Where(a => a.TeamId == id).Select(a => a.IssueId).Distinct().ToList(),
        ComicMetadataEntityKind.Location => context.LocationAppearances.Where(a => a.LocationId == id).Select(a => a.IssueId).Distinct().ToList(),
        ComicMetadataEntityKind.Creator => context.CreatorCredits.Where(a => a.CreatorId == id).Select(a => a.IssueId).Distinct().ToList(),
        _ => new List<int>(),
    };

    public static EntityMergePreview? PreviewMerge(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int sourceId)
    {
        string? name = EntityNameLookup.Name(context, kind, sourceId);
        if (name is null) return null;
        var ids = IssueIds(context, kind, sourceId);
        int series = context.Issues.AsNoTracking().Where(i => ids.Contains(i.Id)).Select(i => i.SeriesId).Distinct().Count();
        return new EntityMergePreview(sourceId, name, ids.Count, series);
    }

    public static bool Merge(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int sourceId, int targetId)
    {
        if (sourceId == targetId || kind == ComicMetadataEntityKind.Publisher) return false;
        string? source = EntityNameLookup.Name(context, kind, sourceId);
        string? target = EntityNameLookup.Name(context, kind, targetId);
        if (source is null || target is null) return false;
        var issueIds = IssueIds(context, kind, sourceId);

        foreach (var alias in context.EntityAliases.Where(a => a.Kind == kind && a.EntityId == sourceId).ToList()) alias.EntityId = targetId;
        AddAlias(context, kind, targetId, source);
        MoveExternalIds(context, kind, sourceId, targetId);
        var sourceState = context.EntityPageStates.FirstOrDefault(s => s.Kind == kind && s.EntityId == sourceId);
        if (sourceState?.IsPinned == true) State(context, kind, targetId).IsPinned = true;
        context.SaveChanges();

        RemoveExtras(context, kind, new[] { sourceId });
        context.SaveChanges();
        EntityIndexBulk.Sync(context, issueIds.ToList());
        Delete(context, kind, sourceId);
        return true;
    }

    public static bool Unmerge(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, string name)
    {
        var issueIds = IssueIds(context, kind, id);
        var rows = context.EntityAliases.Where(a => a.Kind == kind && a.EntityId == id).ToList()
            .Where(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (rows.Count == 0) return false;
        context.EntityAliases.RemoveRange(rows);
        context.SaveChanges();
        EntityIndexBulk.Sync(context, issueIds.ToList());
        return true;
    }

    public static bool Rename(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, string newName)
    {
        string name = newName.Trim();
        string? old = EntityNameLookup.Name(context, kind, id);
        if (name.Length == 0 || old is null || name.IndexOfAny(new[] { ',', ';' }) >= 0) return false;
        if (string.Equals(old, name, StringComparison.Ordinal)) return true;
        bool caseOnly = string.Equals(old, name, StringComparison.OrdinalIgnoreCase);
        if (!caseOnly && EntityNameLookup.Find(context, kind, name) is int other && other != id) return false;

        if (!caseOnly)
        {
            var own = context.EntityAliases.Where(a => a.Kind == kind && a.EntityId == id).ToList()
                .Where(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            context.EntityAliases.RemoveRange(own);
            AddAlias(context, kind, id, old);
        }

        switch (kind)
        {
            case ComicMetadataEntityKind.Character: context.Characters.First(e => e.Id == id).Name = name; break;
            case ComicMetadataEntityKind.Team: context.Teams.First(e => e.Id == id).Name = name; break;
            case ComicMetadataEntityKind.Location: context.Locations.First(e => e.Id == id).Name = name; break;
            case ComicMetadataEntityKind.Creator: context.Creators.First(e => e.Id == id).Name = name; break;
            default: return false;
        }

        State(context, kind, id).Edited |= EntityEditedFields.Name;
        context.SaveChanges();
        return true;
    }

    public static void RemoveExtras(PaperbunkrDbContext context, ComicMetadataEntityKind kind, IReadOnlyCollection<int> ids)
    {
        foreach (var chunk in ids.Chunk(500))
        {
            context.EntityPageStates.Where(e => e.Kind == kind && chunk.Contains(e.EntityId)).ExecuteDelete();
            context.EntityFacts.Where(e => e.Kind == kind && chunk.Contains(e.EntityId)).ExecuteDelete();
            context.EntityCatalogIssues.Where(e => e.Kind == kind && chunk.Contains(e.EntityId)).ExecuteDelete();
        }

        foreach (var entry in context.ChangeTracker.Entries<EntityPageState>().Where(e => e.Entity.Kind == kind && ids.Contains(e.Entity.EntityId)).ToList())
        {
            entry.State = Microsoft.EntityFrameworkCore.EntityState.Detached;
        }
    }

    private static void AddAlias(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, string name)
    {
        var existing = context.EntityAliases.Where(a => a.Kind == kind).ToList()
            .FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) existing.EntityId = id;
        else context.EntityAliases.Add(new EntityAlias { Kind = kind, EntityId = id, Name = name.Trim() });
    }

    private static void MoveExternalIds(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int sourceId, int targetId)
    {
        var rows = context.ComicMetadataExternalIds.Where(e => e.EntityKind == kind && (e.EntityId == sourceId || e.EntityId == targetId)).ToList();
        foreach (var row in rows.Where(r => r.EntityId == sourceId))
        {
            if (rows.Any(r => r.EntityId == targetId && r.Provider == row.Provider)) context.ComicMetadataExternalIds.Remove(row);
            else row.EntityId = targetId;
        }
    }

    private static void Delete(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id)
    {
        switch (kind)
        {
            case ComicMetadataEntityKind.Character: context.Characters.Where(e => e.Id == id).ExecuteDelete(); break;
            case ComicMetadataEntityKind.Team: context.Teams.Where(e => e.Id == id).ExecuteDelete(); break;
            case ComicMetadataEntityKind.Location: context.Locations.Where(e => e.Id == id).ExecuteDelete(); break;
            case ComicMetadataEntityKind.Creator: context.Creators.Where(e => e.Id == id).ExecuteDelete(); break;
        }
    }

    private static Dictionary<int, string> NamesById(PaperbunkrDbContext context, ComicMetadataEntityKind kind, List<int> ids) => kind switch
    {
        ComicMetadataEntityKind.Character => context.Characters.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id, e => e.Name),
        ComicMetadataEntityKind.Team => context.Teams.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id, e => e.Name),
        ComicMetadataEntityKind.Location => context.Locations.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id, e => e.Name),
        ComicMetadataEntityKind.Creator => context.Creators.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionary(e => e.Id, e => e.Name),
        _ => new Dictionary<int, string>(),
    };
}
