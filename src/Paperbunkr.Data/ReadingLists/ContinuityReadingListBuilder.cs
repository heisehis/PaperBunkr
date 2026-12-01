using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ReadingLists;

public sealed record ContinuityOrderEntry(int IssueId, string? GroupLabel);

public sealed record ContinuityRebuildResult(int Added, int Removed, int Moved);

public static class ContinuityReadingListBuilder
{
    public static ReadingList CreateFromContinuity(PaperbunkrDbContext context, int continuityId, int? folderId = null) =>
        CreateFromOrder(context, continuityId, PublicationOrder(context, continuityId), ContinuityOrderKind.PublicationOrder, folderId);

    public static IReadOnlyList<ContinuityOrderEntry> PublicationOrder(PaperbunkrDbContext context, int continuityId)
    {
        var memberSeriesIds = context.ContinuityMemberships
            .Where(m => m.ContinuityId == continuityId)
            .Select(m => m.SeriesId)
            .ToList();
        var series = context.Series
            .Include(s => s.Issues)
            .Where(s => memberSeriesIds.Contains(s.Id))
            .OrderBy(s => s.Name)
            .ToList();

        return series
            .SelectMany(s => s.Issues.Select(i => (Issue: i, SeriesName: s.Name)))
            .OrderBy(x => x.Issue.EffectiveYear() ?? int.MaxValue)
            .ThenBy(x => x.Issue.Month ?? 0)
            .ThenBy(x => x.Issue.Day ?? 0)
            .ThenBy(x => x.SeriesName)
            .ThenBy(x => x.Issue.NumberSortKey() ?? float.MaxValue)
            .Select(x => new ContinuityOrderEntry(x.Issue.Id, null))
            .ToList();
    }

    public static ReadingList CreateFromOrder(
        PaperbunkrDbContext context, int continuityId, IReadOnlyList<ContinuityOrderEntry> order, ContinuityOrderKind kind, int? folderId = null)
    {
        var continuity = context.Continuities.FirstOrDefault(c => c.Id == continuityId)
            ?? throw new InvalidOperationException($"Continuity {continuityId} not found.");
        if (order.Count == 0)
        {
            throw new InvalidOperationException("This continuity has no issues to build from.");
        }

        var now = DateTime.UtcNow;
        var list = new ReadingList
        {
            Name = kind == ContinuityOrderKind.StoryOrder ? $"{continuity.Name} (story order)" : $"{continuity.Name} (continuity)",
            CreatedAt = now,
            UpdatedAt = now,
            Type = kind == ContinuityOrderKind.StoryOrder ? ReadingListType.Chronological : ReadingListType.PublicationOrder,
            Description = string.IsNullOrWhiteSpace(continuity.Description) ? null : continuity.Description,
            ContinuityId = continuityId,
            ContinuityOrderKind = kind,
        };

        int sortOrder = 0;
        var seen = new HashSet<int>();
        foreach (var entry in order)
        {
            if (seen.Add(entry.IssueId))
            {
                list.Items.Add(new ReadingListItem { IssueId = entry.IssueId, SortOrder = sortOrder++, GroupLabel = entry.GroupLabel });
            }
        }

        context.ReadingLists.Add(list);
        ReadingListFolders.PlaceNewList(context, list, folderId);
        ReadingListManager.RecordCreatedWithItems(context, list);
        context.SaveChanges();
        return list;
    }

    public static ContinuityRebuildResult RebuildFromOrder(PaperbunkrDbContext context, int readingListId, IReadOnlyList<ContinuityOrderEntry> order, LibraryEvents? events = null)
    {
        if (order.Count == 0)
        {
            throw new InvalidOperationException("This continuity has no issues to build from.");
        }

        var list = context.ReadingLists
            .Include(r => r.Items).ThenInclude(i => i.Issue)
            .First(r => r.Id == readingListId);

        var reconciled = ReadingListReconciler.Reconcile(
            context, list, order.Select(e => e.IssueId).ToList(), order.Select(e => e.GroupLabel).ToList());
        ReadingListManager.Record(context, list, reconciled.Kind, reconciled.AddedIssueIds, reconciled.RemovedIssueIds, events);
        context.SaveChanges();
        return new ContinuityRebuildResult(reconciled.AddedIssueIds.Count, reconciled.RemovedIssueIds.Count, reconciled.MovedCount);
    }
}
