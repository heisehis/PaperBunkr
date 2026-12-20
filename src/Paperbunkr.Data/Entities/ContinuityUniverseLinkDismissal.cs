namespace Paperbunkr.Data.Entities;

public sealed class ContinuityUniverseLinkDismissal
{
    public int Id { get; set; }

    public string MetronUniverseId { get; set; } = string.Empty;

    public string VerseDbUniverseId { get; set; } = string.Empty;

    public DateTime DismissedAt { get; set; }
}
