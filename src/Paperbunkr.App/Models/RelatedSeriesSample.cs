using Avalonia.Media;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed class RelatedSeriesSample
{
    public required string Title { get; init; }
    public required string Name { get; init; }
    public required string Note { get; init; }
    public required IBrush CoverBrush { get; init; }
    public required MediaRelationEndpointKind Kind { get; init; }
    public int? RelatedSeriesId { get; init; }
    public int? RelatedCollectionId { get; init; }
    public required int MediaRelationId { get; init; }
}
