using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class TeamResolver
{
    public static IReadOnlyList<string> ParseNames(string? teamsText) => CharacterResolver.ParseNames(teamsText);

    public static Team GetOrCreate(PaperbunkrDbContext context, string name)
    {
        string trimmed = name.Trim();
        if (EntityIdentity.FindByAlias(context, ComicMetadataEntityKind.Team, trimmed) is int aliased && context.Teams.FirstOrDefault(e => e.Id == aliased) is { } target)
        {
            return target;
        }

        var existing = context.Teams.FirstOrDefault(t => t.Name.ToLower() == trimmed.ToLower());
        if (existing is not null)
        {
            return existing;
        }

        var team = new Team { Name = trimmed };
        context.Teams.Add(team);
        context.SaveChanges();
        return team;
    }

    public static void SyncFromIssue(PaperbunkrDbContext context, int issueId)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        var wanted = EntityIdentity.Canonical(context, ComicMetadataEntityKind.Team, ParseNames(issue.Teams));
        var existing = context.TeamAppearances.Include(a => a.Team).Where(a => a.IssueId == issueId).ToList();

        foreach (var stale in existing.Where(a => !wanted.Contains(a.Team!.Name, StringComparer.OrdinalIgnoreCase)))
        {
            context.TeamAppearances.Remove(stale);
        }

        foreach (var name in wanted.Where(n => !existing.Any(a => string.Equals(a.Team!.Name, n, StringComparison.OrdinalIgnoreCase))))
        {
            var team = GetOrCreate(context, name);
            context.TeamAppearances.Add(new TeamAppearance { TeamId = team.Id, IssueId = issueId });
        }

        context.SaveChanges();
        PruneOrphans(context);
    }

    public static void RebuildAll(PaperbunkrDbContext context, System.Threading.CancellationToken cancellationToken = default)
    {
        var issueIds = context.Issues
            .Where(i => (i.Teams != null && i.Teams != "") || context.TeamAppearances.Any(a => a.IssueId == i.Id))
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
        var kept = EntityIdentity.Protected(context, ComicMetadataEntityKind.Team);
        var orphans = context.Teams.Where(t => !t.Appearances.Any() && t.CustomImagePath == null).ToList().Where(t => !kept.Contains(t.Id)).ToList();
        if (orphans.Count > 0)
        {
            var orphanIds = orphans.Select(t => t.Id).ToList();
            context.ComicMetadataExternalIds.RemoveRange(
                context.ComicMetadataExternalIds.Where(e => e.EntityKind == ComicMetadataEntityKind.Team && orphanIds.Contains(e.EntityId)));
            context.Teams.RemoveRange(orphans);
            context.SaveChanges();
        }
    }

    public static IReadOnlyList<Team> GetTeamsForSeries(PaperbunkrDbContext context, int seriesId) =>
        context.TeamAppearances
            .Include(a => a.Team)
            .Where(a => a.Issue != null && a.Issue.SeriesId == seriesId)
            .Select(a => a.Team!)
            .Distinct()
            .OrderBy(t => t.Name)
            .ToList();

    public static IReadOnlyList<Series> GetSeriesForTeam(PaperbunkrDbContext context, int teamId) =>
        context.TeamAppearances
            .Include(a => a.Issue).ThenInclude(i => i!.Series)
            .Where(a => a.TeamId == teamId && a.Issue != null)
            .Select(a => a.Issue!.Series!)
            .Distinct()
            .OrderBy(s => s.Name)
            .ToList();
}
