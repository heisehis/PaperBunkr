namespace Paperbunkr.Data.Entities;

public class HealthFindingDismissal
{
    public int Id { get; set; }

    public string Kind { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string? Label { get; set; }

    public DateTime DismissedAt { get; set; }
}
