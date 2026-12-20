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
    Ability = 11,
    Weakness = 12,
    Equipment = 13,
    Gender = 14,
    Birthday = 15,
    Race = 16,
    Birthplace = 17,
    Occupation = 18,
    Height = 19,
    Weight = 20,
    Citizenship = 21,
    Education = 22,
    EyeColor = 23,
    HairColor = 24,
    Role = 25,
    Alias = 26,
    LocalizedName = 27,
    OriginalLanguage = 28,
    AlterEgo = 29,
    IsRealPerson = 30,
    RightsStatus = 31,
    Description = 32,
    ImageUrl = 33,
    AppearanceCount = 34,
    SeriesCount = 35,
    TeamCount = 36,
    StoryArcCount = 37,
    FormationDate = 38,
    DisbandedDate = 39,
    Headquarters = 40,
    MemberCount = 41,
    PublicListCount = 42,
    BirthDate = 43,
    DeathDate = 44,
    Country = 45,
    Award = 46,
    FoundedYear = 47,
    FirstPublishedYear = 48,
    ParentCompany = 49,
    Website = 50,
    Status = 51,
    Publisher = 52,
    CreditCount = 53,
    CharacterCount = 54,
}

public enum EntityFactSourceKind
{
    ExistingLegacy = 0,
    Provider = 1,
    User = 2,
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

    public int? Count { get; set; }

    public string? LanguageCode { get; set; }

    public bool IsOriginalLanguage { get; set; }

    public EntityFactSourceKind SourceKind { get; set; }

    public ComicProvider? SourceProvider { get; set; }

    public bool IsUserEdited { get; set; }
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
