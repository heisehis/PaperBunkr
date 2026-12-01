using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public sealed class BookCardGroup
{
    public required string Header { get; init; }

    public int? BookSeriesId { get; init; }

    public required ObservableCollection<BookCardSample> Items { get; init; }

    public string CountLabel
    {
        get
        {
            int ghosts = 0;
            foreach (var item in Items)
            {
                if (item.IsGhost)
                {
                    ghosts++;
                }
            }

            int owned = Items.Count - ghosts;
            return ghosts == 0 ? owned.ToString(System.Globalization.CultureInfo.CurrentCulture) : $"{owned} of {Items.Count} · {ghosts} missing";
        }
    }

    public bool IsSeries => BookSeriesId is not null;
}
