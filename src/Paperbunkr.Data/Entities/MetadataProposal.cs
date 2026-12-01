namespace Paperbunkr.Data.Entities;

public class MetadataProposal
{
    public int Id { get; set; }

    public int? IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int? SeriesId { get; set; }

    public Series? Series { get; set; }

    public MetadataProposalField Field { get; set; }

    public string? CurrentValue { get; set; }

    public string? ProposedValue { get; set; }

    public MetadataProposalSource Source { get; set; }

    public ExternalMetadataProvider? ProviderKey { get; set; }

    public decimal Confidence { get; set; }

    public MetadataProposalStatus Status { get; set; } = MetadataProposalStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }

    public DateTime? ReviewedAt { get; set; }
}
