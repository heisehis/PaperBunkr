namespace Paperbunkr.Data.Entities;

public class StoryEventVerificationNegativeCache
{
    public int Id { get; set; }

    public string ArcName { get; set; } = string.Empty;

    public string Publisher { get; set; } = string.Empty;

    public ArcVerificationSource Source { get; set; }

    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;
}
