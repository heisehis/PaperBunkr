using Avalonia.Media;

namespace Paperbunkr.App.Models;

public sealed class RelatedGroupSeriesSample
{
    public required string Title { get; init; }
    public required string Name { get; init; }
    public required string Note { get; init; }
    public required IBrush CoverBrush { get; init; }
    public required int SeriesId { get; init; }
}
