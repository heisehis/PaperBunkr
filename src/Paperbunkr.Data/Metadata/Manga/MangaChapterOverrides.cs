using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.Manga;

public static class MangaChapterOverrides
{
    public static IReadOnlyList<string> SyncAfterEdit(PaperbunkrDbContext context, Issue issue) =>
        SyncAfterEdit(issue, MangaSeriesInheritance.Load(context, issue.SeriesId));

    public static IReadOnlyList<string> SyncAfterEdit(Issue issue, MangaSeriesInheritance? inheritance)
    {
        if (inheritance is null)
        {
            return Array.Empty<string>();
        }

        var changed = new List<string>();
        foreach (var field in MangaInheritedFields.All)
        {
            string seriesValue = MangaInheritedFields.ComparableSeriesValue(inheritance.Values, field);
            string chapterValue = MangaInheritedFields.ComparableIssueValue(issue, field);
            bool shouldOverride = seriesValue.Length > 0 && chapterValue != seriesValue;
            var existing = issue.FieldOverrides.FirstOrDefault(o => o.FieldKey == field.Key);

            if (shouldOverride && existing is null)
            {
                issue.FieldOverrides.Add(new IssueFieldOverride { IssueId = issue.Id, FieldKey = field.Key });
                changed.Add(field.Key);
            }
            else if (!shouldOverride && existing is not null)
            {
                issue.FieldOverrides.Remove(existing);
                changed.Add(field.Key);
            }
        }

        return changed;
    }

    public static bool Reset(PaperbunkrDbContext context, Issue issue, string key)
    {
        var field = MangaInheritedFields.Find(key);
        var inheritance = MangaSeriesInheritance.Load(context, issue.SeriesId);
        if (field is null || inheritance is null)
        {
            return false;
        }

        var existing = issue.FieldOverrides.FirstOrDefault(o => o.FieldKey == key);
        if (existing is not null)
        {
            issue.FieldOverrides.Remove(existing);
        }

        if (MangaInheritedFields.ComparableSeriesValue(inheritance.Values, field).Length == 0)
        {
            return existing is not null;
        }

        MangaInheritedFields.WriteToIssue(issue, field, inheritance.Values);
        if (inheritance.SyncEnabled)
        {
            issue.EmbeddedDirty = true;
        }

        return true;
    }

    public static bool IsOverridden(Issue issue, string key) => issue.FieldOverrides.Any(o => o.FieldKey == key);
}
