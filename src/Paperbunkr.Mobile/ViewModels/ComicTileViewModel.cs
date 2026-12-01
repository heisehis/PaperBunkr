using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.ViewModels;

public enum TileThumbnailState
{
    Loading,
    Ready,
    Failed,
}

/// <summary>One cover in the library grid.</summary>
public sealed partial class ComicTileViewModel : ObservableObject
{
    private readonly LibraryViewModel owner;

    [ObservableProperty]
    private string? thumbnailPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder))]
    private TileThumbnailState thumbnailState = TileThumbnailState.Loading;

    public ComicTileViewModel(LibraryViewModel owner, CatalogEntry entry)
    {
        this.owner = owner;
        Entry = entry;
    }

    public CatalogEntry Entry { get; }

    public string Title => LibraryViewModel.Name(Entry);

    public string Meta => IsInaccessible
        ? "Can't reach this file"
        : Entry.Progress.LastPageRead == 0 && Entry.Progress.CurrentPage == 0
            ? $"{Entry.PageCount} pages"
            : $"Page {Entry.Progress.CurrentPage + 1} of {Entry.PageCount}";

    public bool IsInaccessible => Entry.Inaccessible is not null;

    /// <summary>The title shows on the cover while there's no thumbnail (loading, or the page can't be decoded here).</summary>
    public bool ShowPlaceholder => ThumbnailState != TileThumbnailState.Ready;

    /// <summary>What a screen reader announces for the cover button.</summary>
    public string AccessibleName => $"{Title}, {Meta}";

    [RelayCommand]
    private Task OpenAsync() => owner.OpenAsync(this);

    [RelayCommand]
    private Task RelinkAsync() => owner.RelinkAsync(this);

    [RelayCommand]
    private Task RemoveAsync() => owner.RemoveAsync(this);

    /// <summary>The thumbnail file was deleted (Settings > Storage); show the placeholder until it is made again.</summary>
    internal void ClearThumbnail()
    {
        ThumbnailPath = null;
        ThumbnailState = TileThumbnailState.Loading;
        Refresh();
    }

    internal void ApplyThumbnail(ThumbnailResult result)
    {
        switch (result.Outcome)
        {
            case ThumbnailOutcome.Ready:
                // Null first so a regenerated file at the same path is reloaded by the cover control.
                ThumbnailPath = null;
                ThumbnailPath = result.Path;
                ThumbnailState = TileThumbnailState.Ready;
                break;
            case ThumbnailOutcome.Failed:
                ThumbnailPath = null;
                ThumbnailState = TileThumbnailState.Failed;
                break;
            default:
                ThumbnailState = ThumbnailPath is null ? TileThumbnailState.Failed : TileThumbnailState.Ready;
                break;
        }
        Refresh();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Meta));
        OnPropertyChanged(nameof(IsInaccessible));
        OnPropertyChanged(nameof(AccessibleName));
    }
}

/// <summary>An empty cell that pads the last row so every cover keeps the same width.</summary>
public sealed class TileFillerViewModel
{
    public static readonly TileFillerViewModel Instance = new();
}

/// <summary>One row of the grid. The grid is a virtualised list of rows, rebuilt when the column count changes.</summary>
public sealed class TileRowViewModel
{
    public TileRowViewModel(IReadOnlyList<object> cells)
    {
        Cells = cells;
    }

    /// <summary><see cref="ComicTileViewModel"/>s, padded with <see cref="TileFillerViewModel"/> to the column count.</summary>
    public IReadOnlyList<object> Cells { get; }
}
