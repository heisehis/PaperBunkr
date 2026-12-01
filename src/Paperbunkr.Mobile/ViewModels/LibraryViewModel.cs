using System.Collections.ObjectModel;
using System.Threading.Channels;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.ViewModels;

public sealed partial class LibraryViewModel : ObservableObject, IThumbnailStore
{
    public const double MinTileWidth = 112;

    public const double TileGap = 12;

    private readonly LibraryService library;
    private readonly IPlatformStorage storage;
    private readonly ThumbnailCache thumbnails;
    private readonly Channel<ComicTileViewModel> thumbnailQueue = Channel.CreateUnbounded<ComicTileViewModel>();

    [ObservableProperty]
    private string? statusMessage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    private bool isBusy;

    [ObservableProperty]
    private PendingQuestion? question;

    [ObservableProperty]
    private int columns = 3;

    public LibraryViewModel(LibraryService library, IPlatformStorage storage, ThumbnailCache? thumbnails = null)
    {
        this.library = library ?? throw new ArgumentNullException(nameof(library));
        this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
        this.thumbnails = thumbnails ?? new ThumbnailCache(library, storage.Paths);
        foreach (var entry in library.Entries)
            Tiles.Add(new ComicTileViewModel(this, entry));
        Tiles.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(CountText));
            RebuildRows();
        };
        RebuildRows();
        if (library.LoadProblem is { } problem)
            StatusMessage = $"Your library file couldn't be read, so it was set aside and the library starts empty. {problem.Reason}";
        else if (library.StartupMessage is { } startupMessage)
            StatusMessage = startupMessage;
        Initialization = ReconcileGrantsAsync();
        ThumbnailWork = ProcessThumbnailsAsync();
        foreach (var tile in Tiles)
            QueueThumbnail(tile);
    }

    public INavigationService? Navigation { get; set; }

    internal IPageDecoder? PageDecoder { get; set; }

    internal TimeProvider? ReaderTime { get; set; }

    public ObservableCollection<ComicTileViewModel> Tiles { get; } = new();

    public ObservableCollection<TileRowViewModel> Rows { get; } = new();

    public bool IsEmpty => Tiles.Count == 0;

    public string CountText => Tiles.Count == 1 ? "1 comic" : $"{Tiles.Count} comics";

    public Task Initialization { get; }

    internal Task ThumbnailWork { get; }

    public IReadOnlyList<string> ReleasedOnStartup { get; private set; } = Array.Empty<string>();

    public void SetAvailableWidth(double width)
    {
        if (!double.IsFinite(width) || width <= 0)
            return;
        Columns = Math.Max(2, (int)Math.Floor((width + TileGap) / (MinTileWidth + TileGap)));
    }

    partial void OnColumnsChanged(int value) => RebuildRows();

    private void RebuildRows()
    {
        Rows.Clear();
        int columns = Math.Max(1, Columns);
        for (int start = 0; start < Tiles.Count; start += columns)
        {
            var cells = new List<object>(columns);
            for (int i = start; i < Math.Min(start + columns, Tiles.Count); i++)
                cells.Add(Tiles[i]);
            while (cells.Count < columns)
                cells.Add(TileFillerViewModel.Instance);
            Rows.Add(new TileRowViewModel(cells));
        }
    }

    partial void OnStatusMessageChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
            Console.WriteLine("[Paperbunkr] " + value);
    }

    private async Task ReconcileGrantsAsync()
    {
        try
        {
            ReleasedOnStartup = await library.ReconcileGrantsAsync();
            Console.WriteLine($"[Paperbunkr] startup: {library.Entries.Count} entries, released {ReleasedOnStartup.Count} unused file grants");
        }
        catch (Exception)
        {
        }
    }

    private void QueueThumbnail(ComicTileViewModel tile) => thumbnailQueue.Writer.TryWrite(tile);

    private async Task ProcessThumbnailsAsync()
    {
        await foreach (var tile in thumbnailQueue.Reader.ReadAllAsync())
        {
            if (!Tiles.Contains(tile))
                continue;
            ThumbnailResult result;
            try
            {
                result = await thumbnails.EnsureAsync(tile.Entry.Id);
            }
            catch (Exception)
            {
                result = new ThumbnailResult(ThumbnailOutcome.Failed, null);
            }
            tile.ApplyThumbnail(result);
        }
    }

    private void DeclinePendingQuestion() => Question?.Answer(false);

    private bool CanAdd() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private async Task AddAsync()
    {
        DeclinePendingQuestion();
        IsBusy = true;
        try
        {
            var picked = await storage.PickComicAsync();
            if (picked is null)
                return;
            var result = await library.AddAsync(picked);
            StatusMessage = result.Outcome switch
            {
                AddOutcome.Added => $"Added “{Name(result.Entry!)}”.",
                AddOutcome.AlreadyInLibrary => $"“{Name(result.Entry!)}” is already in your library.",
                AddOutcome.Reassociated => $"Found “{Name(result.Entry!)}” again. Your place in it is kept.",
                AddOutcome.CouldNotKeepAccess => result.Message,
                AddOutcome.NotAComic => DescribeArchiveError(result.Error),
                _ => result.Message,
            };
            SyncTiles();
        }
        catch (Exception ex)
        {
            StatusMessage = "Couldn't add that file. " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal async Task OpenAsync(ComicTileViewModel tile)
    {
        DeclinePendingQuestion();
        long requestedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        var result = await library.OpenAsync(tile.Entry.Id);
        switch (result.Outcome)
        {
            case OpenOutcome.Opened when Navigation is not null:
                Navigation.NavigateTo(new ReaderViewModel(result.Comic!, library, Navigation, PageDecoder, ReaderTime,
                    onClosed: id => Tiles.FirstOrDefault(t => t.Entry.Id == id)?.Refresh(), openRequestedAt: requestedAt));
                break;
            case OpenOutcome.Opened:
                using (var comic = result.Comic!)
                {
                    string firstPage;
                    try
                    {
                        firstPage = $"page 1 is {comic.Archive.ReadPage(0).Length / 1024} KB";
                    }
                    catch (ArchiveException ex)
                    {
                        firstPage = "page 1 couldn't be read: " + ex.Message;
                    }
                    StatusMessage = $"Opened “{Name(comic.Entry)}”: {comic.Archive.Pages.Count} pages, "
                        + $"{(comic.Direction == ReadingDirection.RightToLeft ? "right to left" : "left to right")}, {firstPage}.";
                }
                break;
            case OpenOutcome.AccessLost:
                StatusMessage = $"Paperbunkr can't reach “{Name(tile.Entry)}” any more. Tap “Find file again” on it to point it at the file. Your place is kept.";
                break;
            default:
                StatusMessage = DescribeArchiveError(result.Error);
                break;
        }
        tile.Refresh();
    }

    internal async Task RelinkAsync(ComicTileViewModel tile)
    {
        DeclinePendingQuestion();
        var picked = await storage.PickComicAsync();
        if (picked is null)
            return;
        var result = await library.RelinkAsync(tile.Entry.Id, picked, AskDifferentFileAsync);
        StatusMessage = result.Outcome switch
        {
            RelinkOutcome.Relinked => $"Found “{Name(tile.Entry)}” again.",
            RelinkOutcome.RelinkedDifferentFile => $"“{Name(tile.Entry)}” now uses the file you picked. Your place was kept where it fits.",
            RelinkOutcome.Declined => "Nothing changed.",
            RelinkOutcome.BelongsToAnotherEntry => $"That file is already in your library as “{Name(result.Entry!)}”.",
            RelinkOutcome.NotAComic => DescribeArchiveError(result.Error),
            _ => result.Message,
        };
        if (result.Outcome == RelinkOutcome.RelinkedDifferentFile)
        {
            thumbnails.Invalidate(tile.Entry.Id);
            tile.ThumbnailState = TileThumbnailState.Loading;
            QueueThumbnail(tile);
        }
        tile.Refresh();
    }

    internal async Task RemoveAsync(ComicTileViewModel tile)
    {
        DeclinePendingQuestion();
        string name = Name(tile.Entry);
        if (!await library.RemoveAsync(tile.Entry.Id))
            return;
        StatusMessage = $"Removed “{name}” from your library. The file itself wasn't touched.";
        Dispatcher.UIThread.Post(() => Tiles.Remove(tile));
    }

    private Task<bool> AskDifferentFileAsync(CatalogEntry entry)
    {
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        string text = $"This looks like a different file from “{Name(entry)}”. Use it anyway?";
        Dispatcher.UIThread.Post(() => Question = new PendingQuestion(text, yes =>
        {
            Question = null;
            answer.TrySetResult(yes);
        }));
        return answer.Task;
    }

    internal void RefreshFromService() => SyncTiles();

    long IThumbnailStore.BudgetBytes => ThumbnailCache.BudgetBytes;

    long IThumbnailStore.SizeOnDisk() => thumbnails.SizeOnDisk();

    async Task<int> IThumbnailStore.ClearAsync()
    {
        int removed = await thumbnails.ClearAsync();
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            foreach (var tile in Tiles)
            {
                tile.ClearThumbnail();
                QueueThumbnail(tile);
            }
        });
        return removed;
    }

    private void SyncTiles()
    {
        foreach (var entry in library.Entries)
        {
            var tile = Tiles.FirstOrDefault(t => t.Entry.Id == entry.Id);
            if (tile is null)
            {
                tile = new ComicTileViewModel(this, entry);
                Tiles.Add(tile);
                QueueThumbnail(tile);
            }
            else
            {
                tile.Refresh();
            }
        }
    }

    internal static string Name(CatalogEntry entry) =>
        !string.IsNullOrWhiteSpace(entry.Series)
            ? (string.IsNullOrWhiteSpace(entry.Number) ? entry.Series : $"{entry.Series} #{entry.Number}")
            : entry.Source.DisplayName;

    internal static string DescribeArchiveError(ArchiveError? error) => error switch
    {
        ArchiveError.NotAnArchive => "That file isn't a CBZ comic.",
        ArchiveError.Empty => "That archive has no pages Paperbunkr can show.",
        ArchiveError.Corrupt => "That archive is damaged or incomplete.",
        ArchiveError.AccessLost => "Paperbunkr couldn't read that file.",
        ArchiveError.NotEnoughSpace => "There isn't enough free space to open that comic from its provider.",
        _ => "That comic couldn't be opened.",
    };
}

public sealed class PendingQuestion
{
    private Action<bool>? answer;

    public PendingQuestion(string text, Action<bool> answer)
    {
        Text = text;
        this.answer = answer;
        YesCommand = new RelayCommand(() => Answer(true));
        NoCommand = new RelayCommand(() => Answer(false));
    }

    public string Text { get; }

    public IRelayCommand YesCommand { get; }

    public IRelayCommand NoCommand { get; }

    public void Answer(bool yes)
    {
        var callback = answer;
        answer = null;
        callback?.Invoke(yes);
    }
}
