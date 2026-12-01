namespace Paperbunkr.Data.Entities;

public class StoryEventDuplicateDismissal
{
    public int Id { get; set; }

    public int LowerEventId { get; set; }

    public StoryEvent? LowerEvent { get; set; }

    public int HigherEventId { get; set; }

    public StoryEvent? HigherEvent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
