namespace Paperbunkr.Data.Entities;

public sealed class StoryEventTypeAssignment
{
    public int StoryEventId { get; set; }
    public StoryEvent? StoryEvent { get; set; }
    public StoryEventType Type { get; set; }
}
