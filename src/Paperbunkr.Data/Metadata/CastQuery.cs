using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum CastSort
{
    Appearances,
    Name,
    RecentlyRead,
}

public sealed record CastMember(ComicMetadataEntityKind Kind, int Id, string Name, int Count, bool IsPinned, string? CustomImagePath, string? ImageUrl, int? FirstIssueId, DateTime? LastRead);

public static class CastQuery
{
    public static IReadOnlyList<CastMember> List(PaperbunkrDbContext context, ComicMetadataEntityKind kind, CastSort sort = CastSort.Appearances)
    {
        var links = kind switch
        {
            ComicMetadataEntityKind.Character => context.CharacterAppearances.AsNoTracking().Select(a => new { Id = a.CharacterId, a.IssueId }).ToList()
                .Select(a => (a.Id, a.IssueId)).ToList(),
            ComicMetadataEntityKind.Team => context.TeamAppearances.AsNoTracking().Select(a => new { Id = a.TeamId, a.IssueId }).ToList()
                .Select(a => (a.Id, a.IssueId)).ToList(),
            ComicMetadataEntityKind.Location => context.LocationAppearances.AsNoTracking().Select(a => new { Id = a.LocationId, a.IssueId }).ToList()
                .Select(a => (a.Id, a.IssueId)).ToList(),
            ComicMetadataEntityKind.Creator => context.CreatorCredits.AsNoTracking().Select(a => new { Id = a.CreatorId, a.IssueId }).ToList()
                .Select(a => (a.Id, a.IssueId)).ToList(),
            _ => new List<(int Id, int IssueId)>(),
        };
        var issues = context.Issues.AsNoTracking().Where(i => !i.IsPlaceholder).Select(i => new { i.Id, i.OpenedTime, i.ReleasedTime, i.Year, i.Month }).ToList()
            .ToDictionary(i => i.Id);
        var grouped = links.Where(l => issues.ContainsKey(l.IssueId)).GroupBy(l => l.Id).ToDictionary(g => g.Key, g =>
        {
            var ids = g.Select(l => l.IssueId).Distinct().ToList();
            return (Count: ids.Count,
                First: ids.OrderBy(i => issues[i].Year ?? int.MaxValue).ThenBy(i => issues[i].Month ?? 0).ThenBy(i => i).First(),
                LastRead: ids.Max(i => issues[i].OpenedTime));
        });
        var pinned = context.EntityPageStates.AsNoTracking().Where(s => s.Kind == kind && s.IsPinned).Select(s => s.EntityId).ToHashSet();

        IEnumerable<(int Id, string Name, string? Custom, string? Url)> entities = kind switch
        {
            ComicMetadataEntityKind.Character => context.Characters.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
            ComicMetadataEntityKind.Team => context.Teams.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
            ComicMetadataEntityKind.Location => context.Locations.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
            ComicMetadataEntityKind.Creator => context.Creators.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
            _ => Array.Empty<(int, string, string?, string?)>(),
        };
        var members = entities.Where(e => grouped.ContainsKey(e.Id) || pinned.Contains(e.Id)).Select(e =>
        {
            var g = grouped.GetValueOrDefault(e.Id);
            return new CastMember(kind, e.Id, e.Name, g.Count, pinned.Contains(e.Id), e.Custom, e.Url, g.Count > 0 ? g.First : null, g.LastRead);
        });
        var ordered = sort switch
        {
            CastSort.Name => members.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase),
            CastSort.RecentlyRead => members.OrderByDescending(m => m.LastRead ?? DateTime.MinValue).ThenByDescending(m => m.Count).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase),
            _ => members.OrderByDescending(m => m.Count).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase),
        };
        return ordered.ToList();
    }
}
