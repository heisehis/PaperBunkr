namespace Paperbunkr.Data.Entities;

public class MediaRelation
{
    public int Id { get; set; }

    public int? SourceSeriesId { get; set; }

    public Series? SourceSeries { get; set; }

    public int? SourceCollectionId { get; set; }

    public Collection? SourceCollection { get; set; }

    public int? TargetSeriesId { get; set; }

    public Series? TargetSeries { get; set; }

    public int? TargetCollectionId { get; set; }

    public Collection? TargetCollection { get; set; }

    public RelationType RelationType { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<RelationEvidence> Evidence { get; set; } = new();
}
