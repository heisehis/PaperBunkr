using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class CreatorResolver
{
    private static readonly IReadOnlyList<(string Role, Func<Issue, string?> Field)> RoleFields = new (string, Func<Issue, string?>)[]
    {
        ("Writer", i => i.Writer),
        ("Penciller", i => i.Penciller),
        ("Inker", i => i.Inker),
        ("Colorist", i => i.Colorist),
        ("Letterer", i => i.Letterer),
        ("CoverArtist", i => i.CoverArtist),
        ("Editor", i => i.Editor),
        ("Translator", i => i.Translator),
    };

    public static IReadOnlyList<string> ParseNames(string? creditText) => CharacterResolver.ParseNames(creditText);

    public static Creator GetOrCreate(PaperbunkrDbContext context, string name)
    {
        string trimmed = name.Trim();
        if (EntityIdentity.FindByAlias(context, ComicMetadataEntityKind.Creator, trimmed) is int aliased && context.Creators.FirstOrDefault(e => e.Id == aliased) is { } target)
        {
            return target;
        }

        var existing = context.Creators.FirstOrDefault(c => c.Name.ToLower() == trimmed.ToLower());
        if (existing is not null)
        {
            return existing;
        }

        var creator = new Creator { Name = trimmed };
        context.Creators.Add(creator);
        context.SaveChanges();
        return creator;
    }

    public static void SyncFromIssue(PaperbunkrDbContext context, int issueId)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        var wanted = RoleFields
            .SelectMany(rf => EntityIdentity.Canonical(context, ComicMetadataEntityKind.Creator, ParseNames(rf.Field(issue))).Select(name => (Role: rf.Role, Name: name)))
            .ToList();

        var existing = context.CreatorCredits.Include(c => c.Creator).Where(c => c.IssueId == issueId).ToList();

        foreach (var stale in existing.Where(c => !wanted.Any(w =>
                     string.Equals(w.Name, c.Creator!.Name, StringComparison.OrdinalIgnoreCase) && w.Role == c.Role)))
        {
            context.CreatorCredits.Remove(stale);
        }

        foreach (var w in wanted.Where(w => !existing.Any(c =>
                     string.Equals(c.Creator!.Name, w.Name, StringComparison.OrdinalIgnoreCase) && c.Role == w.Role)))
        {
            var creator = GetOrCreate(context, w.Name);
            context.CreatorCredits.Add(new CreatorCredit { CreatorId = creator.Id, IssueId = issueId, Role = w.Role });
        }

        context.SaveChanges();
        PruneOrphans(context);
    }

    public static void RebuildAll(PaperbunkrDbContext context, System.Threading.CancellationToken cancellationToken = default)
    {
        var issueIds = context.Issues
            .Where(i =>
                (i.Writer != null && i.Writer != "") ||
                (i.Penciller != null && i.Penciller != "") ||
                (i.Inker != null && i.Inker != "") ||
                (i.Colorist != null && i.Colorist != "") ||
                (i.Letterer != null && i.Letterer != "") ||
                (i.CoverArtist != null && i.CoverArtist != "") ||
                (i.Editor != null && i.Editor != "") ||
                (i.Translator != null && i.Translator != "") ||
                context.CreatorCredits.Any(c => c.IssueId == i.Id))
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
        var orphans = context.Creators.Where(c => !c.Credits.Any() && c.CustomImagePath == null).ToList();
        if (orphans.Count > 0)
        {
            context.Creators.RemoveRange(orphans);
            context.SaveChanges();
        }
    }

    public static IReadOnlyList<Creator> GetCreatorsForSeries(PaperbunkrDbContext context, int seriesId) =>
        context.CreatorCredits
            .Include(c => c.Creator)
            .Where(c => c.Issue != null && c.Issue.SeriesId == seriesId)
            .Select(c => c.Creator!)
            .Distinct()
            .OrderBy(c => c.Name)
            .ToList();

    public static IReadOnlyList<Series> GetSeriesForCreator(PaperbunkrDbContext context, int creatorId) =>
        context.CreatorCredits
            .Include(c => c.Issue).ThenInclude(i => i!.Series)
            .Where(c => c.CreatorId == creatorId && c.Issue != null)
            .Select(c => c.Issue!.Series!)
            .Distinct()
            .OrderBy(s => s.Name)
            .ToList();
}
