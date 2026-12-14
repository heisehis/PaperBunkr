namespace Paperbunkr.Data.Entities;

[Flags]
public enum EntityEditedFields
{
    None = 0,
    Name = 1,
    Description = 2,
    Aliases = 4,
    RealName = 8,
}

public enum EntityFactKind
{
    RealName = 0,
    Origin = 1,
    Power = 2,
    Creator = 3,
    Team = 4,
    Member = 5,
    Ally = 6,
    Enemy = 7,
    Born = 8,
    Debut = 9,
    Link = 10,
}

public class EntityPageState
{
    public int Id { get; set; }

    public ComicMetadataEntityKind Kind { get; set; }

    public int EntityId { get; set; }

    public bool IsPinned { get; set; }

    public EntityEditedFields Edited { get; set; }

    public DateTime? FactsCheckedAt { get; set; }

    public DateTime? CatalogCheckedAt { get; set; }

    public int? CatalogTotal { get; set; }

    public string? CatalogNextPage { get; set; }
}

public class EntityAlias
{
    public int Id { get; set; }

    public ComicMetadataEntityKind Kind { get; set; }

    public int EntityId { get; set; }

    public string Name { get; set; } = string.Empty;
}

public class EntityFact
{
    public int Id { get; set; }

    public ComicMetadataEntityKind Kind { get; set; }

    public int EntityId { get; set; }

    public EntityFactKind FactKind { get; set; }

    public int Position { get; set; }

    public string Value { get; set; } = string.Empty;

    public string? Detail { get; set; }
}

public class EntityCatalogIssue
{
    public int Id { get; set; }

    public ComicMetadataEntityKind Kind { get; set; }

    public int EntityId { get; set; }

    public ComicProvider Provider { get; set; }

    public int ExternalIssueId { get; set; }

    public int? ExternalSeriesId { get; set; }

    public string SeriesName { get; set; } = string.Empty;

    public int? SeriesStartYear { get; set; }

    public string Number { get; set; } = string.Empty;

    public DateTime? CoverDate { get; set; }

    public DateTime? StoreDate { get; set; }

    public string? ImageUrl { get; set; }
}
