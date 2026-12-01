namespace Paperbunkr.Data.Entities;

public class StoryEventTag
{
    public int Id { get; set; }
    public int StoryEventId { get; set; }
    public StoryEvent? StoryEvent { get; set; }
    public string Value { get; set; } = string.Empty;
    public string Category { get; set; } = "Event";
    public IssueTagWeight Weight { get; set; }
}
