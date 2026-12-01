namespace Paperbunkr.Data.Entities;

public class ReadingList
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public string? Source { get; set; }

    public string? ArcId { get; set; }

    public string? ArcName { get; set; }

    public string? Description { get; set; }

    public string? CoverImageUrl { get; set; }

    public ReadingListType Type { get; set; } = ReadingListType.User;

    public bool FollowArc { get; set; }

    public DateTime? LastFollowedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public int? StoryEventId { get; set; }

    public StoryEvent? StoryEvent { get; set; }

    public int? FolderId { get; set; }

    public ReadingListFolder? Folder { get; set; }

    public int? ContinuityId { get; set; }

    public Continuity? Continuity { get; set; }

    public ContinuityOrderKind? ContinuityOrderKind { get; set; }

    public List<ReadingListItem> Items { get; set; } = new();

    public List<ReadingListTag> Tags { get; set; } = new();
}
