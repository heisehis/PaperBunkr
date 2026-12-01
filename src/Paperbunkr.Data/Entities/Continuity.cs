namespace Paperbunkr.Data.Entities;

public class Continuity
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Publisher { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? CompletedNotifiedAt { get; set; }

    public string? WikidataId { get; set; }

    public string? FandomKey { get; set; }

    public string? MetronId { get; set; }

    public string? Designation { get; set; }

    public List<ContinuityMembership> Memberships { get; set; } = new();
}
