namespace Paperbunkr.Data.Entities;

public class EventRelation
{
    public int Id { get; set; }

    public int SourceEventId { get; set; }

    public StoryEvent? SourceEvent { get; set; }

    public int TargetEventId { get; set; }

    public StoryEvent? TargetEvent { get; set; }

    public RelationType RelationType { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<EventRelationEvidence> Evidence { get; set; } = new();
}
