using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record SamePathMergeResult(int FilesWithSeveralEntries, int EntriesRemoved)
{
    public override string ToString() => EntriesRemoved == 0
        ? "No two library entries share a file."
        : $"Merged {EntriesRemoved} extra entr{(EntriesRemoved == 1 ? "y" : "ies")} that pointed at the same file as another ({FilesWithSeveralEntries} file{(FilesWithSeveralEntries == 1 ? string.Empty : "s")}). No files were touched.";
}

public static class SamePathEntryMerger
{
    public static SamePathMergeResult Merge(PaperbunkrDbContext context)
    {
        var groups = context.Issues
            .Where(i => i.FilePath != null && !i.IsPlaceholder)
            .AsEnumerable()
            .GroupBy(i => i.FilePath!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        int removed = 0;
        foreach (var group in groups)
        {
            var ranked = group
                .OrderByDescending(i => References(context, i.Id))
                .ThenByDescending(i => (i.LastPageRead ?? 0) > 0 || i.OpenCount > 0 ? 1 : 0)
                .ThenBy(i => i.Id)
                .ToList();
            var keeper = ranked[0];
            foreach (var other in ranked.Skip(1))
            {
                HandOver(context, other, keeper);
                context.SaveChanges();

                LibraryDeletionHelper.RemoveIssue(context, other);
                context.SaveChanges();
                removed++;
            }
        }

        return new SamePathMergeResult(groups.Count, removed);
    }

    private static int References(PaperbunkrDbContext context, int issueId) =>
        context.ReadingListItems.Count(i => i.IssueId == issueId) + context.EventMemberships.Count(m => m.IssueId == issueId);

    private static void HandOver(PaperbunkrDbContext context, Issue other, Issue keeper)
    {
        foreach (var item in context.ReadingListItems.Where(i => i.IssueId == other.Id).ToList())
        {
            if (!context.ReadingListItems.Any(k => k.ReadingListId == item.ReadingListId && k.IssueId == keeper.Id))
            {
                item.IssueId = keeper.Id;
            }
        }

        foreach (var member in context.EventMemberships.Where(m => m.IssueId == other.Id).ToList())
        {
            if (!context.EventMemberships.Any(k => k.StoryEventId == member.StoryEventId && k.IssueId == keeper.Id))
            {
                member.IssueId = keeper.Id;
            }
        }

        if ((other.LastPageRead ?? 0) > (keeper.LastPageRead ?? 0))
        {
            keeper.LastPageRead = other.LastPageRead;
        }

        keeper.OpenCount = Math.Max(keeper.OpenCount, other.OpenCount);
        keeper.Rating ??= other.Rating;
    }
}
