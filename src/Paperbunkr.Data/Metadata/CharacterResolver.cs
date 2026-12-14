using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class CharacterResolver
{
    private static readonly char[] Separators = { ',', ';' };

    public static IReadOnlyList<string> ParseNames(string? charactersText) =>
        (charactersText ?? string.Empty)
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static Character GetOrCreate(PaperbunkrDbContext context, string name)
    {
        string trimmed = name.Trim();
        if (EntityIdentity.FindByAlias(context, ComicMetadataEntityKind.Character, trimmed) is int aliased && context.Characters.FirstOrDefault(e => e.Id == aliased) is { } target)
        {
            return target;
        }

        var existing = context.Characters.FirstOrDefault(c => c.Name.ToLower() == trimmed.ToLower());
        if (existing is not null)
        {
            return existing;
        }

        var character = new Character { Name = trimmed };
        context.Characters.Add(character);
        context.SaveChanges();
        return character;
    }

    public static void SyncFromIssue(PaperbunkrDbContext context, int issueId)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        var wanted = EntityIdentity.Canonical(context, ComicMetadataEntityKind.Character, ParseNames(issue.Characters));
        var existing = context.CharacterAppearances.Include(a => a.Character).Where(a => a.IssueId == issueId).ToList();

        foreach (var stale in existing.Where(a => !wanted.Contains(a.Character!.Name, StringComparer.OrdinalIgnoreCase)))
        {
            context.CharacterAppearances.Remove(stale);
        }

        foreach (var name in wanted.Where(n => !existing.Any(a => string.Equals(a.Character!.Name, n, StringComparison.OrdinalIgnoreCase))))
        {
            var character = GetOrCreate(context, name);
            context.CharacterAppearances.Add(new CharacterAppearance { CharacterId = character.Id, IssueId = issueId });
        }

        context.SaveChanges();
        PruneOrphans(context);
    }

    public static void RebuildAll(PaperbunkrDbContext context, System.Threading.CancellationToken cancellationToken = default)
    {
        var issueIds = context.Issues
            .Where(i => (i.Characters != null && i.Characters != "") || context.CharacterAppearances.Any(a => a.IssueId == i.Id))
            .Select(i => i.Id)
            .ToList();

        foreach (int id in issueIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SyncFromIssue(context, id);
        }
    }

    private static void PruneOrphans(PaperbunkrDbContext context)
    {
        var kept = EntityIdentity.Protected(context, ComicMetadataEntityKind.Character);
        var orphans = context.Characters.Where(c => !c.Appearances.Any() && c.CustomImagePath == null).ToList().Where(c => !kept.Contains(c.Id)).ToList();
        if (orphans.Count > 0)
        {
            var orphanIds = orphans.Select(c => c.Id).ToList();
            context.ComicMetadataExternalIds.RemoveRange(
                context.ComicMetadataExternalIds.Where(e => e.EntityKind == ComicMetadataEntityKind.Character && orphanIds.Contains(e.EntityId)));
            context.Characters.RemoveRange(orphans);
            context.SaveChanges();
        }
    }

    public static IReadOnlyList<Character> GetCharactersForSeries(PaperbunkrDbContext context, int seriesId) =>
        context.CharacterAppearances
            .Include(a => a.Character)
            .Where(a => a.Issue != null && a.Issue.SeriesId == seriesId)
            .Select(a => a.Character!)
            .Distinct()
            .OrderBy(c => c.Name)
            .ToList();

    public static IReadOnlyList<Character> GetTopCharactersForSeries(PaperbunkrDbContext context, int seriesId, int take = 5)
    {
        var rankedIds = context.CharacterAppearances
            .Where(a => a.Issue != null && a.Issue.SeriesId == seriesId)
            .GroupBy(a => a.CharacterId)
            .Select(g => new { CharacterId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.CharacterId)
            .Take(take)
            .ToList();

        var charactersById = context.Characters
            .Where(c => rankedIds.Select(r => r.CharacterId).Contains(c.Id))
            .ToDictionary(c => c.Id);

        return rankedIds.Select(r => charactersById[r.CharacterId]).ToList();
    }

    public static IReadOnlyList<Series> GetSeriesForCharacter(PaperbunkrDbContext context, int characterId) =>
        context.CharacterAppearances
            .Include(a => a.Issue).ThenInclude(i => i!.Series)
            .Where(a => a.CharacterId == characterId && a.Issue != null)
            .Select(a => a.Issue!.Series!)
            .Distinct()
            .OrderBy(s => s.Name)
            .ToList();

    public static IReadOnlyList<int> GetSeriesIdsSharingCharacterWith(PaperbunkrDbContext context, IReadOnlyCollection<int> seriesIds)
    {
        var characterIds = context.CharacterAppearances
            .Where(a => a.Issue != null && seriesIds.Contains(a.Issue.SeriesId))
            .Select(a => a.CharacterId)
            .Distinct()
            .ToList();

        if (characterIds.Count == 0)
        {
            return Array.Empty<int>();
        }

        return context.CharacterAppearances
            .Where(a => characterIds.Contains(a.CharacterId) && a.Issue != null && !seriesIds.Contains(a.Issue.SeriesId))
            .Select(a => a.Issue!.SeriesId)
            .Distinct()
            .ToList();
    }
}
