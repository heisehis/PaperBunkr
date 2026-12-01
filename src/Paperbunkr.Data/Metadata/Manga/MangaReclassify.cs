using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.Manga;

public static class MangaReclassify
{
    public static List<int> FindLeavingManga(PaperbunkrDbContext context)
    {
        var ids = new List<int>();
        foreach (var entry in context.ChangeTracker.Entries<Series>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            var type = entry.Property(s => s.ContentType);
            if (type.IsModified && MangaInheritedFields.IsMangaFamily(type.OriginalValue) && !MangaInheritedFields.IsMangaFamily(type.CurrentValue))
            {
                ids.Add(entry.Entity.Id);
            }
        }

        return ids;
    }

    public static List<int> StageRestore(PaperbunkrDbContext context, IReadOnlyCollection<int> seriesIds)
    {
        var creditIssueIds = new List<int>();
        if (seriesIds.Count == 0)
        {
            return creditIssueIds;
        }

        var issues = context.Issues.Include(i => i.Tags)
            .Where(i => seriesIds.Contains(i.SeriesId))
            .ToList();
        var snapshots = context.IssueMetadataSnapshots
            .Where(s => issues.Select(i => i.Id).Contains(s.IssueId))
            .ToDictionary(s => s.IssueId, s => s.FieldsJson);

        foreach (var issue in issues)
        {
            if (!snapshots.TryGetValue(issue.Id, out string? json))
            {
                continue;
            }

            string before = Fingerprint(issue);
            MangaIssueSnapshots.Restore(issue, json);
            if (before != Fingerprint(issue))
            {
                creditIssueIds.Add(issue.Id);
                issue.EmbeddedDirty = true;
            }
        }

        return creditIssueIds;
    }

    private static string Fingerprint(Issue issue) =>
        string.Join("¦", MangaInheritedFields.All.Select(f => MangaInheritedFields.ComparableIssueValue(issue, f)));
}
