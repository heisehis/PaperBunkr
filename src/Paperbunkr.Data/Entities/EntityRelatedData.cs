using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace Paperbunkr.Data.Entities;

public enum EntityRelationKind
{
    Teams = 0,
    Characters = 1,
    Series = 2,
    Credits = 3,
}

public enum EntityRelatedListStatus
{
    Idle = 0,
    Loading = 1,
    Partial = 2,
    Complete = 3,
    Failed = 4,
}

public class EntityRelatedList
{
    public int Id { get; set; }

    public ComicMetadataEntityKind OwnerKind { get; set; }

    public int OwnerId { get; set; }

    public ComicProvider Provider { get; set; }

    public EntityRelationKind Relation { get; set; }

    public string ExternalOwnerId { get; set; } = string.Empty;

    public int CurrentGeneration { get; set; }

    public int? CompleteGeneration { get; set; }

    public int? PendingGeneration { get; set; }

    public int? Total { get; set; }

    public string? NextPage { get; set; }

    public EntityRelatedListStatus Status { get; set; }

    public DateTimeOffset? LastAttemptAt { get; set; }

    public string? LastError { get; set; }

    [NotMapped]
    public bool IsComplete => CompleteGeneration is not null && CompleteGeneration == CurrentGeneration;

    public ICollection<EntityRelatedPage> StoredPages { get; set; } = new List<EntityRelatedPage>();

    [NotMapped]
    public IReadOnlyList<EntityRelatedPage> Pages { get; set; } = Array.Empty<EntityRelatedPage>();

    [NotMapped]
    public IReadOnlyList<EntityRelatedPage> PendingPages { get; set; } = Array.Empty<EntityRelatedPage>();

    [NotMapped]
    public IReadOnlyList<EntityRelatedItem> Items { get; set; } = Array.Empty<EntityRelatedItem>();
}

public class EntityRelatedPage
{
    public int Id { get; set; }

    public int EntityRelatedListId { get; set; }

    public int Generation { get; set; }

    public int PageNumber { get; set; }

    public string? RequestPage { get; set; }

    public string? NextPage { get; set; }

    public int? Total { get; set; }

    public string? ETag { get; set; }

    public DateTimeOffset FetchedAt { get; set; }

    public DateTimeOffset? FreshUntil { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public bool NoCache { get; set; }

    public bool MustRevalidate { get; set; }

    [NotMapped]
    public bool NoStore { get; set; }

    public EntityRelatedList? List { get; set; }

    [NotMapped]
    public IReadOnlyList<EntityRelatedItem> Items { get; set; } = Array.Empty<EntityRelatedItem>();

    public ICollection<EntityRelatedItem> StoredItems { get; set; } = new List<EntityRelatedItem>();
}

public class EntityRelatedItem
{
    public int Id { get; set; }

    public int EntityRelatedListId { get; set; }

    public int Generation { get; set; }

    public int PageNumber { get; set; }

    public string ExternalId { get; set; } = string.Empty;

    public ComicMetadataEntityKind RelatedEntityKind { get; set; }

    public int Position { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Detail { get; set; }

    public string? ImageUrl { get; set; }

    public string? Url { get; set; }

    public string? Role { get; set; }

    public EntityRelatedPage? Page { get; set; }
}
