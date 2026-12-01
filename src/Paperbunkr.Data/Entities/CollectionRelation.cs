namespace Paperbunkr.Data.Entities;

public class CollectionRelation
{
    public int Id { get; set; }

    public int SourceCollectionId { get; set; }

    public Collection? SourceCollection { get; set; }

    public int TargetCollectionId { get; set; }

    public Collection? TargetCollection { get; set; }

    public RelationType RelationType { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
