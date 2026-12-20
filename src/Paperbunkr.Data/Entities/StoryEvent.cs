namespace Paperbunkr.Data.Entities;

public class StoryEvent
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsPinned { get; set; }

    public string? Description { get; set; }

    public string? CoverImageUrl { get; set; }

    public StoryEventCoverSource CoverSource { get; set; }

    public DateTime? DetailsCheckedAt { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public string? ComicVineArcId { get; set; }

    public string? MetronArcId { get; set; }

    public string? VerseDbArcId { get; set; }

    public int? GcdArcId { get; set; }
    public List<EventMetadataState> MetadataStates { get; set; } = new();
    public List<EventDateEndpoint> DateEndpoints { get; set; } = new();
    public List<EventMetadataChange> MetadataChanges { get; set; } = new();

    public int? SpineSeriesId { get; set; }

    public StoryEventOrigin Origin { get; set; }

    public DateTime? IdentityCheckedAt { get; set; }

    public string? IdentityMemberKey { get; set; }

    public string? IdentityConflict { get; set; }

    public string? WikidataQid { get; set; }

    public DateTime? ChronologyCheckedAt { get; set; }

    public DateTime? CompletedNotifiedAt { get; set; }

    public List<StoryEventAlias> Aliases { get; set; } = new();

    public List<EventMembership> Members { get; set; } = new();

    public List<StoryEventTag> Tags { get; set; } = new();

    public List<StoryEventTypeAssignment> TypeAssignments { get; set; } = new();
}
