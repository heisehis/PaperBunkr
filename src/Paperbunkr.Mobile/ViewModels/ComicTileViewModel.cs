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

    public bool ShowPlaceholder => ThumbnailState != TileThumbnailState.Ready;

    public string AccessibleName => $"{Title}, {Meta}";

    [RelayCommand]
    private Task OpenAsync() => owner.OpenAsync(this);

    [RelayCommand]
    private Task RelinkAsync() => owner.RelinkAsync(this);

    [RelayCommand]
    private Task RemoveAsync() => owner.RemoveAsync(this);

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

public sealed class TileFillerViewModel
{
    public static readonly TileFillerViewModel Instance = new();
}

public sealed class TileRowViewModel
{
    public TileRowViewModel(IReadOnlyList<object> cells)
    {
        Cells = cells;
    }

    public IReadOnlyList<object> Cells { get; }
}
