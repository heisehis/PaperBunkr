using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class LocationResolver
{
    public static IReadOnlyList<string> ParseNames(string? locationsText) => CharacterResolver.ParseNames(locationsText);

    public static Location GetOrCreate(PaperbunkrDbContext context, string name)
    {
        string trimmed = name.Trim();
        if (EntityIdentity.FindByAlias(context, ComicMetadataEntityKind.Location, trimmed) is int aliased && context.Locations.FirstOrDefault(e => e.Id == aliased) is { } target)
        {
            return target;
        }

        var existing = context.Locations.FirstOrDefault(l => l.Name.ToLower() == trimmed.ToLower());
        if (existing is not null)
        {
            return existing;
        }

        var location = new Location { Name = trimmed };
        context.Locations.Add(location);
        context.SaveChanges();
        return location;
    }

    public static void SyncFromIssue(PaperbunkrDbContext context, int issueId)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        var wanted = EntityIdentity.Canonical(context, ComicMetadataEntityKind.Location, ParseNames(issue.Locations));
        var existing = context.LocationAppearances.Include(a => a.Location).Where(a => a.IssueId == issueId).ToList();

        foreach (var stale in existing.Where(a => !wanted.Contains(a.Location!.Name, StringComparer.OrdinalIgnoreCase)))
        {
            context.LocationAppearances.Remove(stale);
        }

        foreach (var name in wanted.Where(n => !existing.Any(a => string.Equals(a.Location!.Name, n, StringComparison.OrdinalIgnoreCase))))
        {
            var location = GetOrCreate(context, name);
            context.LocationAppearances.Add(new LocationAppearance { LocationId = location.Id, IssueId = issueId });
        }

        context.SaveChanges();
        PruneOrphans(context);
    }

    public static void RebuildAll(PaperbunkrDbContext context, System.Threading.CancellationToken cancellationToken = default)
    {
        var issueIds = context.Issues
            .Where(i => (i.Locations != null && i.Locations != "") || context.LocationAppearances.Any(a => a.IssueId == i.Id))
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
        var kept = EntityIdentity.Protected(context, ComicMetadataEntityKind.Location);
        var orphans = context.Locations.Where(l => !l.Appearances.Any() && l.CustomImagePath == null).ToList().Where(l => !kept.Contains(l.Id)).ToList();
        if (orphans.Count > 0)
        {
            context.Locations.RemoveRange(orphans);
            context.SaveChanges();
        }
    }

    public static IReadOnlyList<Location> GetLocationsForSeries(PaperbunkrDbContext context, int seriesId) =>
        context.LocationAppearances
            .Include(a => a.Location)
            .Where(a => a.Issue != null && a.Issue.SeriesId == seriesId)
            .Select(a => a.Location!)
            .Distinct()
            .OrderBy(l => l.Name)
            .ToList();

    public static IReadOnlyList<Series> GetSeriesForLocation(PaperbunkrDbContext context, int locationId) =>
        context.LocationAppearances
            .Include(a => a.Issue).ThenInclude(i => i!.Series)
            .Where(a => a.LocationId == locationId && a.Issue != null)
            .Select(a => a.Issue!.Series!)
            .Distinct()
            .OrderBy(s => s.Name)
            .ToList();
}
