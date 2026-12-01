using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public sealed class BecauseYouReadRow
{
    public required string SeedSeriesName { get; init; }
    public required ObservableCollection<SeriesCardSample> Cards { get; init; }

    public SeriesCardSample? SeedSeries { get; init; }
}
