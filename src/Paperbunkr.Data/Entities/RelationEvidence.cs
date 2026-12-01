namespace Paperbunkr.Data.Entities;

public class RelationEvidence
{
    public int Id { get; set; }

    public int MediaRelationId { get; set; }

    public MediaRelation? MediaRelation { get; set; }

    public RelationEvidenceProvider Provider { get; set; }

    public string? ProviderRelationType { get; set; }

    public string? ProviderSourceId { get; set; }

    public decimal Confidence { get; set; }

    public DateTime RetrievedAt { get; set; } = DateTime.UtcNow;
}
