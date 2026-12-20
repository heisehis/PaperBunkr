namespace Paperbunkr.Data.Entities;

public sealed class IssueUniverseEvidence
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue Issue { get; set; } = null!;

    public ComicProvider Provider { get; set; }

    public string ExternalUniverseId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}
