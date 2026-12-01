namespace Paperbunkr.App.Models;

public sealed class RelatedSeriesChip
{
    public required int MediaRelationId { get; init; }

    public required int SeriesId { get; init; }

    public required string Name { get; init; }

    public required string RelationTypeLabel { get; init; }
}
