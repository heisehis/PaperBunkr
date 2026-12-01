namespace Paperbunkr.Data.Entities;

public class EventRelationEvidence
{
    public int Id { get; set; }

    public int EventRelationId { get; set; }

    public EventRelation? EventRelation { get; set; }

    public RelationEvidenceProvider Provider { get; set; }

    public string? ProviderRelationType { get; set; }

    public string? ProviderSourceId { get; set; }

    public decimal Confidence { get; set; }

    public DateTime RetrievedAt { get; set; } = DateTime.UtcNow;
}
