using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;

namespace Paperbunkr.Data.ReadingLists;

public sealed record AddIssuesResult(int Added, int Skipped, IReadOnlyList<int> AddedIssueIds);

public static class ReadingListManager
{
    public static AddIssuesResult AddIssues(PaperbunkrDbContext context, int listId, IEnumerable<int> issueIds, LibraryEvents? events = null)
    {
        context.MarkReadingListManaged(listId);
        var existing = context.ReadingListItems.Where(i => i.ReadingListId == listId).Select(i => i.IssueId).ToHashSet();
        int nextOrder = context.ReadingListItems.Where(i => i.ReadingListId == listId).Select(i => (int?)i.SortOrder).Max() is int max ? max + 1 : 0;

        var added = new List<int>();
        int skipped = 0;
        foreach (int issueId in issueIds)
        {
            if (!existing.Add(issueId))
            {
                skipped++;
                continue;
            }

            context.ReadingListItems.Add(new ReadingListItem { ReadingListId = listId, IssueId = issueId, SortOrder = nextOrder++ });
            added.Add(issueId);
        }

        if (added.Count > 0)
        {
            Touch(context, listId);
            Stage(context, listId, ReadingListChangeKind.Added, added, Array.Empty<int>(), events);
        }

        return new AddIssuesResult(added.Count, skipped, added);
    }

    public static int RemoveItems(PaperbunkrDbContext context, int listId, IReadOnlyCollection<int> itemIds, LibraryEvents? events = null)
    {
        context.MarkReadingListManaged(listId);
        var items = context.ReadingListItems.Where(i => i.ReadingListId == listId && itemIds.Contains(i.Id)).ToList();
        if (items.Count == 0)
        {
            return 0;
        }

        var removedIssueIds = items.Select(i => i.IssueId).ToList();
        context.ReadingListItems.RemoveRange(items);
        Touch(context, listId);
        Stage(context, listId, ReadingListChangeKind.Removed, Array.Empty<int>(), removedIssueIds, events);
        return items.Count;
    }

    public static bool MoveItem(PaperbunkrDbContext context, int listId, int itemId, int offset, LibraryEvents? events = null)
    {
        context.MarkReadingListManaged(listId);
        var items = context.ReadingListItems.Where(i => i.ReadingListId == listId).OrderBy(i => i.SortOrder).ToList();
        int index = items.FindIndex(i => i.Id == itemId);
        int swapWith = index + offset;
        if (index < 0 || swapWith < 0 || swapWith >= items.Count)
        {
            return false;
        }

        (items[index].SortOrder, items[swapWith].SortOrder) = (items[swapWith].SortOrder, items[index].SortOrder);
        Touch(context, listId);
        Stage(context, listId, ReadingListChangeKind.Reordered, Array.Empty<int>(), Array.Empty<int>(), events);
        return true;
    }

    public static bool MoveItemsTo(PaperbunkrDbContext context, int listId, IReadOnlyCollection<int> itemIds, int targetIndex, LibraryEvents? events = null)
    {
        context.MarkReadingListManaged(listId);
        var items = context.ReadingListItems.Where(i => i.ReadingListId == listId).OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToList();
        var moving = items.Where(i => itemIds.Contains(i.Id)).ToList();
        if (moving.Count == 0)
        {
            return false;
        }

        var rest = items.Where(i => !itemIds.Contains(i.Id)).ToList();
        rest.InsertRange(Math.Clamp(targetIndex, 0, rest.Count), moving);
        bool changed = false;
        for (int i = 0; i < rest.Count; i++)
        {
            if (rest[i].SortOrder != i)
            {
                changed = true;
            }

            rest[i].SortOrder = i;
        }

        if (!changed || rest.Select(i => i.Id).SequenceEqual(items.Select(i => i.Id)))
        {
            return false;
        }

        Touch(context, listId);
        Stage(context, listId, ReadingListChangeKind.Reordered, Array.Empty<int>(), Array.Empty<int>(), events);
        return true;
    }

    public static int SetGroupLabel(PaperbunkrDbContext context, int listId, IReadOnlyCollection<int> itemIds, string? label)
    {
        context.MarkReadingListManaged(listId);
        string? value = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        int changed = 0;
        foreach (var item in context.ReadingListItems.Where(i => i.ReadingListId == listId && itemIds.Contains(i.Id)))
        {
            if (item.GroupLabel != value)
            {
                item.GroupLabel = value;
                changed++;
            }
        }

        if (changed > 0)
        {
            Touch(context, listId);
        }

        return changed;
    }

    public static void RemoveIssueFromAllLists(PaperbunkrDbContext context, int issueId, LibraryEvents? events = null)
    {
        var items = context.ReadingListItems.Where(i => i.IssueId == issueId).ToList();
        if (items.Count == 0)
        {
            return;
        }

        context.ReadingListItems.RemoveRange(items);
        foreach (int listId in items.Select(i => i.ReadingListId).Distinct())
        {
            context.MarkReadingListManaged(listId);
            Stage(context, listId, ReadingListChangeKind.Removed, Array.Empty<int>(), new[] { issueId }, events);
        }
    }

    public static void RecordCreatedWithItems(PaperbunkrDbContext context, ReadingList list, ReadingListChangeKind kind = ReadingListChangeKind.Imported, LibraryEvents? events = null)
    {
        context.MarkReadingListManaged(list);
        LibraryEvents hub = events ?? LibraryEvents.Default;
        context.RunAfterSave(() =>
        {
            var issueIds = list.Items.Select(i => i.IssueId).ToList();
            if (issueIds.Count == 0)
            {
                return;
            }

            hub.Raise(new ReadingListChangedEvent(list.Id, list.Name, kind, issueIds, Array.Empty<int>()));
        });
    }

    public static void Record(PaperbunkrDbContext context, ReadingList list, ReadingListChangeKind kind, IReadOnlyList<int> addedIssueIds, IReadOnlyList<int> removedIssueIds, LibraryEvents? events = null)
    {
        context.MarkReadingListManaged(list);

        if (kind == ReadingListChangeKind.None)
        {
            return;
        }

        LibraryEvents hub = events ?? LibraryEvents.Default;
        context.RunAfterSave(() => hub.Raise(new ReadingListChangedEvent(list.Id, list.Name, kind, addedIssueIds, removedIssueIds)));
    }

    private static void Touch(PaperbunkrDbContext context, int listId)
    {
        var list = context.ReadingLists.Find(listId);
        if (list is not null)
        {
            list.UpdatedAt = DateTime.UtcNow;
        }
    }

    private static void Stage(PaperbunkrDbContext context, int listId, ReadingListChangeKind kind, IReadOnlyList<int> added, IReadOnlyList<int> removed, LibraryEvents? events)
    {
        LibraryEvents hub = events ?? LibraryEvents.Default;

        string name = context.ReadingLists.Local.FirstOrDefault(l => l.Id == listId)?.Name
            ?? context.ReadingLists.AsNoTracking().Where(l => l.Id == listId).Select(l => l.Name).FirstOrDefault()
            ?? string.Empty;

        context.RunAfterSave(() => hub.Raise(new ReadingListChangedEvent(listId, name, kind, added, removed)));
    }
}
