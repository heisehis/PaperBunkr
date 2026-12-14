using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ReadingLists;

public sealed record ReadingListItemSnapshot(int Index, ReadingListItem Item);

public static class ReadingListSnapshot
{
    public static ReadingList? Capture(PaperbunkrDbContext context, int listId) =>
        context.ReadingLists.AsNoTracking()
            .Include(r => r.Items).ThenInclude(i => i.Source)
            .Include(r => r.Tags)
            .FirstOrDefault(r => r.Id == listId);

    public static int Restore(PaperbunkrDbContext context, ReadingList snapshot, string name, bool dropSourceLinks, int? folderId, int? sortOrder)
    {
        var list = new ReadingList();
        context.Entry(list).CurrentValues.SetValues(snapshot);
        list.Id = 0;
        list.Name = name;
        list.Items = new List<ReadingListItem>();
        list.Tags = new List<ReadingListTag>();
        list.StoryEvent = null;
        list.Continuity = null;
        list.Folder = null;
        list.FolderId = folderId;
        if (sortOrder is int order)
        {
            list.SortOrder = order;
        }

        if (dropSourceLinks)
        {
            list.Source = null;
            list.ArcId = null;
            list.ArcName = null;
            list.FollowArc = false;
            list.LastFollowedAt = null;
            list.ContinuityId = null;
            list.ContinuityOrderKind = null;
        }

        var now = DateTime.UtcNow;
        list.CreatedAt = dropSourceLinks ? now : snapshot.CreatedAt;
        list.UpdatedAt = now;

        foreach (var item in snapshot.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id))
        {
            list.Items.Add(CloneItem(context, item, item.SortOrder));
        }

        foreach (var tag in snapshot.Tags)
        {
            var copy = new ReadingListTag();
            context.Entry(copy).CurrentValues.SetValues(tag);
            copy.Id = 0;
            copy.ReadingListId = 0;
            copy.ReadingList = null;
            list.Tags.Add(copy);
        }

        context.ReadingLists.Add(list);
        if (sortOrder is null)
        {
            ReadingListFolders.PlaceNewList(context, list, folderId);
        }

        context.SaveChanges();
        return list.Id;
    }

    public static IReadOnlyList<ReadingListItemSnapshot> CaptureItems(PaperbunkrDbContext context, int listId, IReadOnlyCollection<int> itemIds)
    {
        var ordered = context.ReadingListItems.AsNoTracking()
            .Include(i => i.Source)
            .Where(i => i.ReadingListId == listId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .ToList();
        var result = new List<ReadingListItemSnapshot>();
        for (int index = 0; index < ordered.Count; index++)
        {
            if (itemIds.Contains(ordered[index].Id))
            {
                result.Add(new ReadingListItemSnapshot(index, ordered[index]));
            }
        }

        return result;
    }

    public static void RestoreItems(PaperbunkrDbContext context, int listId, IReadOnlyList<ReadingListItemSnapshot> snapshots)
    {
        var current = context.ReadingListItems.Where(i => i.ReadingListId == listId).OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToList();
        var ordered = new List<ReadingListItem>(current);
        foreach (var snapshot in snapshots.OrderBy(s => s.Index))
        {
            var item = CloneItem(context, snapshot.Item, 0);
            item.ReadingListId = listId;
            context.ReadingListItems.Add(item);
            ordered.Insert(Math.Min(snapshot.Index, ordered.Count), item);
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
        }

        if (context.ReadingLists.Find(listId) is { } list)
        {
            list.UpdatedAt = DateTime.UtcNow;
        }

        context.SaveChanges();
    }

    private static ReadingListItem CloneItem(PaperbunkrDbContext context, ReadingListItem source, int sortOrder)
    {
        var copy = new ReadingListItem();
        context.Entry(copy).CurrentValues.SetValues(source);
        copy.Id = 0;
        copy.ReadingListId = 0;
        copy.ReadingList = null;
        copy.Issue = null;
        copy.SortOrder = sortOrder;
        copy.Source = null;
        if (source.Source is { } src)
        {
            var sourceCopy = new ReadingListItemSource();
            context.Entry(sourceCopy).CurrentValues.SetValues(src);
            sourceCopy.Id = 0;
            sourceCopy.ReadingListItemId = 0;
            sourceCopy.Item = null;
            copy.Source = sourceCopy;
        }

        return copy;
    }
}
