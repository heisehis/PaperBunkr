using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public class SeriesCardGroup
{
    public required string Header { get; init; }

    public required ObservableCollection<SeriesCardSample> Items { get; init; }
}
