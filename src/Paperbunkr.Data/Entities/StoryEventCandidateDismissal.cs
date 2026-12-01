namespace Paperbunkr.Data.Entities;

public class StoryEventCandidateDismissal
{
    public int Id { get; set; }

    public string ArcName { get; set; } = string.Empty;

    public string Publisher { get; set; } = string.Empty;

    public DateTime DismissedAt { get; set; } = DateTime.UtcNow;
}
