namespace Paperbunkr.Data.Entities;

public class EventArcSnapshot
{
    public int Id { get; set; }

    public int StoryEventId { get; set; }

    public StoryEvent? StoryEvent { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string ArcId { get; set; } = string.Empty;

    public DateTime FetchedAt { get; set; }

    public int? ReportedCount { get; set; }

    public bool IsComplete { get; set; }

    public string IssuesJson { get; set; } = "[]";
}
