using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Collections;

public static class CollectionService
{
    public static Collection Create(PaperbunkrDbContext context, string name)
    {
        int nextOrder = context.Collections.Any() ? context.Collections.Max(c => c.SortOrder) + 1 : 0;
        var collection = new Collection { Name = name.Trim(), SortOrder = nextOrder, IsAutoCover = true };
        context.Collections.Add(collection);
        context.SaveChanges();
        return collection;
    }

    public static void Rename(PaperbunkrDbContext context, int collectionId, string name)
    {
        var collection = context.Collections.Find(collectionId);
        if (collection is null)
        {
            return;
        }

        collection.Name = name.Trim();
        context.SaveChanges();
    }

    public static void Delete(PaperbunkrDbContext context, int collectionId)
    {
        var collection = context.Collections.Find(collectionId);
        if (collection is null)
        {
            return;
        }

        context.Collections.Remove(collection);
        context.SaveChanges();
    }

    public static void Reorder(PaperbunkrDbContext context, IReadOnlyList<int> orderedCollectionIds)
    {
        var all = context.Collections.ToList();
        int i = 0;
        foreach (int id in orderedCollectionIds)
        {
            var c = all.FirstOrDefault(x => x.Id == id);
            if (c is not null)
            {
                c.SortOrder = i++;
            }
        }

        foreach (var c in all.Where(x => !orderedCollectionIds.Contains(x.Id)).OrderBy(x => x.SortOrder))
        {
            c.SortOrder = i++;
        }

        context.SaveChanges();
    }

    public static void SetAppearance(
        PaperbunkrDbContext context,
        int collectionId,
        string? description,
        string? accentColor,
        string? coverImagePath,
        bool isAutoCover)
    {
        var collection = context.Collections.Find(collectionId);
        if (collection is null)
        {
            return;
        }

        collection.Description = NullIfBlank(description);
        collection.AccentColor = NullIfBlank(accentColor);
        collection.CoverImagePath = NullIfBlank(coverImagePath);
        collection.IsAutoCover = isAutoCover;
        context.SaveChanges();
    }

    public static void SetPinned(PaperbunkrDbContext context, int collectionId, bool isPinned)
    {
        var collection = context.Collections.Find(collectionId);
        if (collection is null || collection.IsPinned == isPinned)
        {
            return;
        }

        collection.IsPinned = isPinned;
        context.SaveChanges();
    }

    public static void SetIdentity(
        PaperbunkrDbContext context,
        int collectionId,
        string? iconGlyph,
        CollectionCoverStyle coverStyle,
        int? coverMemberItemId,
        bool? isPinned = null)
    {
        var collection = context.Collections.Find(collectionId);
        if (collection is null)
        {
            return;
        }

        collection.IconGlyph = NullIfBlank(iconGlyph);
        collection.CoverStyle = coverStyle;
        collection.CoverMemberItemId = coverMemberItemId is int itemId
            && context.CollectionItems.Any(ci => ci.Id == itemId && ci.CollectionId == collectionId)
            ? itemId
            : null;
        if (isPinned is bool pinned)
        {
            collection.IsPinned = pinned;
        }

        context.SaveChanges();
    }

    public static void AddItems(
        PaperbunkrDbContext context,
        int collectionId,
        IEnumerable<int>? seriesIds = null,
        IEnumerable<int>? issueIds = null,
        IEnumerable<int>? bookIds = null)
    {
        if (context.Collections.Find(collectionId) is null)
        {
            return;
        }

        var existing = context.CollectionItems.Where(ci => ci.CollectionId == collectionId).ToList();
        int nextOrder = existing.Count > 0 ? existing.Max(ci => ci.SortOrder) + 1 : 0;

        foreach (int seriesId in Distinct(seriesIds))
        {
            if (existing.Any(ci => ci.SeriesId == seriesId) || !context.Series.Any(s => s.Id == seriesId))
            {
                continue;
            }

            context.CollectionItems.Add(new CollectionItem { CollectionId = collectionId, SeriesId = seriesId, SortOrder = nextOrder++ });
        }

        foreach (int issueId in Distinct(issueIds))
        {
            if (existing.Any(ci => ci.IssueId == issueId) || !context.Issues.Any(i => i.Id == issueId))
            {
                continue;
            }

            context.CollectionItems.Add(new CollectionItem { CollectionId = collectionId, IssueId = issueId, SortOrder = nextOrder++ });
        }

        foreach (int bookId in Distinct(bookIds))
        {
            if (existing.Any(ci => ci.BookId == bookId) || !context.Books.Any(b => b.Id == bookId))
            {
                continue;
            }

            context.CollectionItems.Add(new CollectionItem { CollectionId = collectionId, BookId = bookId, SortOrder = nextOrder++ });
        }

        context.SaveChanges();
    }

    public static CollectionRemoval RemoveTargets(
        PaperbunkrDbContext context,
        int collectionId,
        IEnumerable<int>? seriesIds = null,
        IEnumerable<int>? issueIds = null,
        IEnumerable<int>? bookIds = null)
    {
        var s = Distinct(seriesIds).ToHashSet();
        var i = Distinct(issueIds).ToHashSet();
        var b = Distinct(bookIds).ToHashSet();

        var toRemove = context.CollectionItems
            .Where(ci => ci.CollectionId == collectionId)
            .AsEnumerable()
            .Where(ci => (ci.SeriesId is int sid && s.Contains(sid))
                      || (ci.IssueId is int iid && i.Contains(iid))
                      || (ci.BookId is int bid && b.Contains(bid)))
            .OrderBy(ci => ci.SortOrder)
            .ThenBy(ci => ci.Id)
            .ToList();

        if (toRemove.Count == 0)
        {
            return new CollectionRemoval(collectionId, Array.Empty<CollectionRemovedItem>());
        }

        var collection = context.Collections.Find(collectionId);
        int? coverItemId = collection?.CoverMemberItemId;
        var removed = toRemove
            .Select(ci => new CollectionRemovedItem(ci.SeriesId, ci.IssueId, ci.BookId, ci.SortOrder, ci.Id == coverItemId))
            .ToList();
        if (collection is not null && removed.Any(r => r.WasCover))
        {
            collection.CoverMemberItemId = null;
        }

        context.CollectionItems.RemoveRange(toRemove);
        context.SaveChanges();
        return new CollectionRemoval(collectionId, removed);
    }

    public static int Restore(PaperbunkrDbContext context, CollectionRemoval removal)
    {
        var collection = context.Collections.Find(removal.CollectionId);
        if (collection is null)
        {
            return 0;
        }

        var existing = context.CollectionItems.Where(ci => ci.CollectionId == removal.CollectionId).ToList();
        var restored = new List<(CollectionItem Item, bool WasCover)>();
        foreach (var item in removal.Items)
        {
            bool alreadyBack = existing.Any(ci => ci.SeriesId == item.SeriesId && ci.IssueId == item.IssueId && ci.BookId == item.BookId);
            bool targetExists = (item.SeriesId is int sid && context.Series.Any(x => x.Id == sid))
                || (item.IssueId is int iid && context.Issues.Any(x => x.Id == iid))
                || (item.BookId is int bid && context.Books.Any(x => x.Id == bid));
            if (alreadyBack || !targetExists)
            {
                continue;
            }

            var row = new CollectionItem
            {
                CollectionId = removal.CollectionId,
                SeriesId = item.SeriesId,
                IssueId = item.IssueId,
                BookId = item.BookId,
                SortOrder = item.SortOrder,
            };
            context.CollectionItems.Add(row);
            restored.Add((row, item.WasCover));
        }

        if (restored.Count == 0)
        {
            return 0;
        }

        context.SaveChanges();
        if (collection.CoverMemberItemId is null && restored.FirstOrDefault(r => r.WasCover).Item is { } cover)
        {
            collection.CoverMemberItemId = cover.Id;
            context.SaveChanges();
        }

        return restored.Count;
    }

    public static IReadOnlySet<int> HoldingAll(
        PaperbunkrDbContext context,
        IEnumerable<int>? seriesIds = null,
        IEnumerable<int>? issueIds = null,
        IEnumerable<int>? bookIds = null)
    {
        var s = Distinct(seriesIds).ToHashSet();
        var i = Distinct(issueIds).ToHashSet();
        var b = Distinct(bookIds).ToHashSet();
        int wanted = s.Count + i.Count + b.Count;
        if (wanted == 0)
        {
            return new HashSet<int>();
        }

        return context.CollectionItems
            .AsNoTracking()
            .Select(ci => new { ci.CollectionId, ci.SeriesId, ci.IssueId, ci.BookId })
            .AsEnumerable()
            .Where(ci => (ci.SeriesId is int sid && s.Contains(sid))
                      || (ci.IssueId is int iid && i.Contains(iid))
                      || (ci.BookId is int bid && b.Contains(bid)))
            .GroupBy(ci => ci.CollectionId)
            .Where(g => g.Count() == wanted)
            .Select(g => g.Key)
            .ToHashSet();
    }

    public static void RemoveItem(PaperbunkrDbContext context, int collectionItemId)
    {
        var item = context.CollectionItems.Find(collectionItemId);
        if (item is null)
        {
            return;
        }

        context.CollectionItems.Remove(item);
        context.SaveChanges();
    }

    public static void ReorderItems(PaperbunkrDbContext context, int collectionId, IReadOnlyList<int> orderedCollectionItemIds)
    {
        var items = context.CollectionItems.Where(ci => ci.CollectionId == collectionId).ToList();
        int i = 0;
        foreach (int id in orderedCollectionItemIds)
        {
            var item = items.FirstOrDefault(x => x.Id == id);
            if (item is not null)
            {
                item.SortOrder = i++;
            }
        }

        foreach (var item in items.Where(x => !orderedCollectionItemIds.Contains(x.Id)).OrderBy(x => x.SortOrder))
        {
            item.SortOrder = i++;
        }

        context.SaveChanges();
    }

    public static void SetIssueSmartList(PaperbunkrDbContext context, int collectionId, int smartListId) =>
        SetSmartList(context, collectionId, smartListId, SmartListTargetKind.Issue, (c, id) => c.IssueSmartListId = id);

    public static void SetSeriesSmartList(PaperbunkrDbContext context, int collectionId, int smartListId) =>
        SetSmartList(context, collectionId, smartListId, SmartListTargetKind.Series, (c, id) => c.SeriesSmartListId = id);

    public static void SetNovelSmartList(PaperbunkrDbContext context, int collectionId, int smartListId) =>
        SetSmartList(context, collectionId, smartListId, SmartListTargetKind.Novel, (c, id) => c.NovelSmartListId = id);

    public static void ClearIssueSmartList(PaperbunkrDbContext context, int collectionId) =>
        ClearSmartList(context, collectionId, c => c.IssueSmartListId = null);

    public static void ClearSeriesSmartList(PaperbunkrDbContext context, int collectionId) =>
        ClearSmartList(context, collectionId, c => c.SeriesSmartListId = null);

    public static void ClearNovelSmartList(PaperbunkrDbContext context, int collectionId) =>
        ClearSmartList(context, collectionId, c => c.NovelSmartListId = null);

    private static void SetSmartList(
        PaperbunkrDbContext context,
        int collectionId,
        int smartListId,
        SmartListTargetKind expectedKind,
        Action<Collection, int?> assign)
    {
        var collection = context.Collections.Find(collectionId);
        var smartList = context.SmartLists.Find(smartListId);
        if (collection is null || smartList is null || smartList.TargetKind != expectedKind)
        {
            return;
        }

        assign(collection, smartListId);
        context.SaveChanges();
    }

    private static void ClearSmartList(PaperbunkrDbContext context, int collectionId, Action<Collection> clear)
    {
        var collection = context.Collections.Find(collectionId);
        if (collection is null)
        {
            return;
        }

        clear(collection);
        context.SaveChanges();
    }

    private static IEnumerable<int> Distinct(IEnumerable<int>? ids) => (ids ?? Enumerable.Empty<int>()).Distinct();

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
