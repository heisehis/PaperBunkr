namespace Paperbunkr.App.Models;

public sealed class RelatedCollectionChip
{
    public required int CollectionRelationId { get; init; }

    public required int CollectionId { get; init; }

    public required string Name { get; init; }

    public required string RelationTypeLabel { get; init; }
}
