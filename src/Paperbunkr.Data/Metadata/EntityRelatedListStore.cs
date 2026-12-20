using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class EntityRelatedListStore
{
    public static EntityRelatedList? Load(PaperbunkrDbContext context, ComicMetadataEntityKind ownerKind, int ownerId,
        ComicProvider provider, EntityRelationKind relation, string externalOwnerId)
    {
        var list = Find(context, ownerKind, ownerId, provider, relation, externalOwnerId).AsNoTracking().SingleOrDefault();
        if (list is null) return null;

        list.Pages = PagesFor(context, list.Id, list.CurrentGeneration);
        list.Items = list.Pages.SelectMany(page => page.Items).OrderBy(item => item.Position).ToList();
        list.PendingPages = list.PendingGeneration is int pending && pending != list.CurrentGeneration
            ? PagesFor(context, list.Id, pending)
            : Array.Empty<EntityRelatedPage>();
        return list;
    }

    public static int? AppendPage(PaperbunkrDbContext context, ComicMetadataEntityKind ownerKind, int ownerId,
        ComicProvider provider, EntityRelationKind relation, string externalOwnerId, EntityRelatedPage page,
        int? generation = null)
    {
        if (page.NoStore) return null;
        if (page.PageNumber < 1 || string.IsNullOrWhiteSpace(externalOwnerId)) return null;

        var list = Find(context, ownerKind, ownerId, provider, relation, externalOwnerId).SingleOrDefault();
        bool startsGeneration = page.PageNumber == 1 && generation is null;
        if (list is null)
        {
            if (!startsGeneration) return null;
            list = new EntityRelatedList
            {
                OwnerKind = ownerKind,
                OwnerId = ownerId,
                Provider = provider,
                Relation = relation,
                ExternalOwnerId = externalOwnerId.Trim(),
                Status = EntityRelatedListStatus.Idle,
            };
            context.EntityRelatedLists.Add(list);
        }

        if (startsGeneration)
        {
            int nextGeneration = Math.Max(list.CurrentGeneration,
                Math.Max(list.CompleteGeneration ?? 0, list.PendingGeneration ?? 0)) + 1;
            generation = nextGeneration;
            list.PendingGeneration = nextGeneration;
            list.LastError = null;
            if (list.CompleteGeneration is null)
            {
                list.CurrentGeneration = nextGeneration;
                list.Status = EntityRelatedListStatus.Partial;
            }
            else
            {
                list.Status = EntityRelatedListStatus.Loading;
            }
        }

        if (generation is not int activeGeneration || list.PendingGeneration != activeGeneration)
            return null;
        if (page.PageNumber > 1)
        {
            var previousPage = context.EntityRelatedPages.Local.SingleOrDefault(stored =>
                stored.Generation == activeGeneration && stored.PageNumber == page.PageNumber - 1
                && (stored.EntityRelatedListId == list.Id || ReferenceEquals(stored.List, list)));
            previousPage ??= context.EntityRelatedPages.SingleOrDefault(stored => stored.EntityRelatedListId == list.Id
                && stored.Generation == activeGeneration && stored.PageNumber == page.PageNumber - 1);
            if (previousPage is null || string.IsNullOrWhiteSpace(previousPage.NextPage)
                || previousPage.NextPage != page.RequestPage)
                return null;
        }

        var storedPage = context.EntityRelatedPages.Local.SingleOrDefault(stored =>
            stored.Generation == activeGeneration && stored.PageNumber == page.PageNumber
            && (stored.EntityRelatedListId == list.Id || ReferenceEquals(stored.List, list)));
        storedPage ??= context.EntityRelatedPages.Include(stored => stored.StoredItems)
            .SingleOrDefault(stored => stored.EntityRelatedListId == list.Id
                && stored.Generation == activeGeneration && stored.PageNumber == page.PageNumber);
        var laterPages = context.EntityRelatedPages.Where(stored => stored.EntityRelatedListId == list.Id
                && stored.Generation == activeGeneration && stored.PageNumber > page.PageNumber)
            .ToList();
        laterPages.AddRange(context.EntityRelatedPages.Local.Where(stored => stored.Generation == activeGeneration
            && stored.PageNumber > page.PageNumber
            && (stored.EntityRelatedListId == list.Id || ReferenceEquals(stored.List, list))
            && !laterPages.Contains(stored)).ToList());
        context.EntityRelatedPages.RemoveRange(laterPages);
        if (storedPage is null)
        {
            storedPage = new EntityRelatedPage
            {
                EntityRelatedListId = list.Id,
                Generation = activeGeneration,
                PageNumber = page.PageNumber,
                List = list,
            };
            context.EntityRelatedPages.Add(storedPage);
        }
        else
        {
            context.EntityRelatedItems.RemoveRange(storedPage.StoredItems);
            storedPage.StoredItems.Clear();
        }

        storedPage.RequestPage = page.RequestPage;
        storedPage.NextPage = page.NextPage;
        storedPage.Total = page.Total;
        storedPage.ETag = page.ETag;
        storedPage.FetchedAt = page.FetchedAt;
        storedPage.FreshUntil = page.FreshUntil;
        storedPage.ExpiresAt = page.ExpiresAt;
        storedPage.NoCache = page.NoCache;
        storedPage.MustRevalidate = page.MustRevalidate;
        storedPage.NoStore = false;

        int position = context.EntityRelatedItems.Count(item => item.EntityRelatedListId == list.Id
            && item.Generation == activeGeneration && item.PageNumber < page.PageNumber)
            + context.EntityRelatedItems.Local.Count(item => item.Generation == activeGeneration
                && item.PageNumber < page.PageNumber && ReferenceEquals(item.Page?.List, list)
                && context.Entry(item).State == EntityState.Added);
        foreach (var item in page.Items.OrderBy(item => item.Position))
        {
            var storedItem = new EntityRelatedItem
            {
                EntityRelatedListId = list.Id,
                Generation = activeGeneration,
                PageNumber = page.PageNumber,
                ExternalId = item.ExternalId,
                RelatedEntityKind = item.RelatedEntityKind,
                Position = position++,
                Name = item.Name,
                Detail = item.Detail,
                ImageUrl = item.ImageUrl,
                Url = item.Url,
                Role = item.Role,
            };
            storedPage.StoredItems.Add(storedItem);
        }

        list.LastAttemptAt = page.FetchedAt;
        list.LastError = null;
        if (list.CurrentGeneration == activeGeneration)
        {
            list.Total = page.Total;
            list.NextPage = page.NextPage;
            list.Status = EntityRelatedListStatus.Partial;
        }

        return activeGeneration;
    }

    public static bool PromoteCompleteRefresh(PaperbunkrDbContext context, ComicMetadataEntityKind ownerKind, int ownerId,
        ComicProvider provider, EntityRelationKind relation, string externalOwnerId, int generation)
    {
        var list = Find(context, ownerKind, ownerId, provider, relation, externalOwnerId).SingleOrDefault();
        if (list is null || list.PendingGeneration != generation) return false;

        var pages = context.EntityRelatedPages.AsNoTracking()
            .Where(page => page.EntityRelatedListId == list.Id && page.Generation == generation)
            .OrderBy(page => page.PageNumber)
            .ToList()
            .Concat(context.EntityRelatedPages.Local.Where(page => page.Generation == generation
                && (page.EntityRelatedListId == list.Id || ReferenceEquals(page.List, list))))
            .GroupBy(page => page.PageNumber)
            .Select(group => group.Last())
            .OrderBy(page => page.PageNumber)
            .ToList();
        if (pages.Count == 0 || pages[0].PageNumber != 1 || !string.IsNullOrWhiteSpace(pages[^1].NextPage))
            return false;

        for (int index = 0; index < pages.Count; index++)
        {
            if (pages[index].PageNumber != index + 1) return false;
            if (index < pages.Count - 1
                && (string.IsNullOrWhiteSpace(pages[index].NextPage)
                    || pages[index + 1].RequestPage != pages[index].NextPage))
                return false;
        }

        context.EntityRelatedPages.RemoveRange(context.EntityRelatedPages.Where(page =>
            page.EntityRelatedListId == list.Id && page.Generation != generation));
        list.CurrentGeneration = generation;
        list.CompleteGeneration = generation;
        list.PendingGeneration = null;
        list.Total = pages[^1].Total ?? pages[0].Total;
        list.NextPage = null;
        list.Status = EntityRelatedListStatus.Complete;
        list.LastAttemptAt = pages.Max(page => page.FetchedAt);
        list.LastError = null;
        return true;
    }

    public static bool FailRefresh(PaperbunkrDbContext context, ComicMetadataEntityKind ownerKind, int ownerId,
        ComicProvider provider, EntityRelationKind relation, string externalOwnerId, int generation, string? error,
        DateTimeOffset failedAt)
    {
        var list = Find(context, ownerKind, ownerId, provider, relation, externalOwnerId).SingleOrDefault();
        if (list is null || list.PendingGeneration != generation) return false;

        list.PendingGeneration = null;
        list.Status = EntityRelatedListStatus.Failed;
        list.LastAttemptAt = failedAt;
        list.LastError = string.IsNullOrWhiteSpace(error) ? null : error.Trim();
        if (list.CurrentGeneration != generation)
            context.EntityRelatedPages.RemoveRange(context.EntityRelatedPages.Where(page =>
                page.EntityRelatedListId == list.Id && page.Generation == generation));
        return true;
    }

    private static IQueryable<EntityRelatedList> Find(PaperbunkrDbContext context, ComicMetadataEntityKind ownerKind,
        int ownerId, ComicProvider provider, EntityRelationKind relation, string externalOwnerId) =>
        context.EntityRelatedLists.Where(list => list.OwnerKind == ownerKind && list.OwnerId == ownerId
            && list.Provider == provider && list.Relation == relation && list.ExternalOwnerId == externalOwnerId.Trim());

    private static IReadOnlyList<EntityRelatedPage> PagesFor(PaperbunkrDbContext context, int listId, int generation)
    {
        var pages = context.EntityRelatedPages.AsNoTracking().Include(page => page.StoredItems)
            .Where(page => page.EntityRelatedListId == listId && page.Generation == generation)
            .OrderBy(page => page.PageNumber)
            .ToList();
        foreach (var page in pages)
            page.Items = page.StoredItems.OrderBy(item => item.Position).ToList();
        return pages;
    }
}
