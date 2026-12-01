namespace Paperbunkr.Data.Entities;

public class ContinuityCharacterLookupNegativeCache
{
    public int Id { get; set; }

    public int CharacterId { get; set; }

    public Character? Character { get; set; }

    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;
}
