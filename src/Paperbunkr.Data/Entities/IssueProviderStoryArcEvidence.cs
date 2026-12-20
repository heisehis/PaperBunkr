namespace Paperbunkr.Data.Entities;

public sealed class IssueProviderStoryArcEvidence
{
    public int Id { get; set; }
    public int IssueId { get; set; }
    public Issue? Issue { get; set; }
    public ComicProvider Provider { get; set; }
    public string ExternalStoryArcId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
