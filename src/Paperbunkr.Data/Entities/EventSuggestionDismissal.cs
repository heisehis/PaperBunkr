namespace Paperbunkr.Data.Entities;

public class EventSuggestionDismissal
{
    public int Id { get; set; }

    public int StoryEventId { get; set; }

    public StoryEvent? StoryEvent { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public DateTime DismissedAt { get; set; } = DateTime.UtcNow;
}
