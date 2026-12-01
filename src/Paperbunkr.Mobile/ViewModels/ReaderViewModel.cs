using Avalonia;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Mobile.Controls;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.ViewModels;

/// <summary>
/// The reader (plan Step 7): one page at a time, fit to screen. Taps on the outer thirds and horizontal swipes turn pages, with their
/// meaning flipped for right-to-left comics; a centre tap shows the chrome (title, page n / N, direction toggle, back). Progress is
/// saved 500 ms after the last page change and at once when the app goes to the background or the reader closes. Direction never
/// changes page order, only which side means "next".
/// </summary>
public sealed partial class ReaderViewModel : ObservableObject, IGlobalNavigationOverlay
{
    public static readonly TimeSpan ProgressDebounce = TimeSpan.FromMilliseconds(500);

    private readonly OpenedComic comic;
    private readonly LibraryService library;
    private readonly INavigationService navigation;
    private readonly PageImageCache pages;
    private readonly ITimer progressTimer;
    private readonly Action<Guid>? onClosed;
    private readonly object progressLock = new();
    private int? pendingProgress;
    private PixelSize screenPixels;
    private bool closed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageLabel))]
    private int currentIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DirectionLabel))]
    [NotifyPropertyChangedFor(nameof(IsRightToLeft))]
    private ReadingDirection direction;

    [ObservableProperty]
    private bool isChromeVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(HasError), nameof(PageImage))]
    private PageSlot? currentSlot;

    /// <summary>Bumped whenever the current slot's image or state changes, so the view re-reads it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(HasError), nameof(PageImage), nameof(ErrorMessage))]
    private int slotVersion;

    public ReaderViewModel(OpenedComic comic, LibraryService library, INavigationService navigation, IPageDecoder? decoder = null,
        TimeProvider? time = null, Action<Guid>? onClosed = null, long? openRequestedAt = null)
    {
        // Measurement (plan Step 10): when the comic was asked for (the tap), and when each page turn started.
        this.openRequestedAt = openRequestedAt ?? System.Diagnostics.Stopwatch.GetTimestamp();
        this.comic = comic ?? throw new ArgumentNullException(nameof(comic));
        this.library = library ?? throw new ArgumentNullException(nameof(library));
        this.navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        this.onClosed = onClosed;
        Title = LibraryViewModel.Name(comic.Entry);
        PageCount = comic.Archive.Pages.Count;
        direction = comic.Direction;
        currentIndex = Math.Clamp(comic.Entry.Progress.CurrentPage, 0, PageCount - 1);
        progressTimer = (time ?? TimeProvider.System).CreateTimer(_ => FlushProgress(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        pages = new PageImageCache(PageCount, comic.Archive.ReadPage, decoder ?? new AvaloniaPageDecoder());
        pages.SlotChanged += slot =>
        {
            if (slot.State is PageState.Unsupported or PageState.Unreadable)
                Console.WriteLine($"[Paperbunkr] reader: page {slot.Index + 1} {slot.State}: {slot.Message}");
            if (slot.Index == CurrentIndex)
            {
                SlotVersion++;
                ReportTiming(slot);
            }
        };
        CurrentSlot = pages.Show(CurrentIndex, screenPixels);
        Console.WriteLine($"[Paperbunkr] reader: opened at page {CurrentIndex + 1} of {PageCount}, {Direction}");
    }

    private readonly long openRequestedAt;
    private bool firstPageReported;
    private long? turnStartedAt;

    /// <summary>Logs time-to-first-page once, and each page turn's wait until its bitmap is ready (0 when it was prefetched).</summary>
    private void ReportTiming(PageSlot? slot)
    {
        if (slot is null || slot.Index != CurrentIndex || slot.State == PageState.Loading)
            return;
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!firstPageReported)
        {
            firstPageReported = true;
            Console.WriteLine($"[Paperbunkr] timing: first page {slot.State} {System.Diagnostics.Stopwatch.GetElapsedTime(openRequestedAt, now).TotalMilliseconds:F0} ms after the open request");
            turnStartedAt = null;
            return;
        }
        if (turnStartedAt is long started)
        {
            turnStartedAt = null;
            Console.WriteLine($"[Paperbunkr] timing: turn to page {slot.Index + 1} {slot.State} after {System.Diagnostics.Stopwatch.GetElapsedTime(started, now).TotalMilliseconds:F1} ms");
        }
    }

    public string Title { get; }

    public int PageCount { get; }

    public Guid EntryId => comic.Entry.Id;

    public string PageLabel => $"{CurrentIndex + 1} / {PageCount}";

    public bool IsRightToLeft => Direction == ReadingDirection.RightToLeft;

    /// <summary>The direction toggle's label: says which way the comic reads now.</summary>
    public string DirectionLabel => IsRightToLeft ? "Right to left" : "Left to right";

    public Bitmap? PageImage => CurrentSlot?.Image?.Bitmap;

    public bool IsLoading => CurrentSlot?.State == PageState.Loading;

    public bool HasError => CurrentSlot?.State is PageState.Unsupported or PageState.Unreadable;

    public string? ErrorMessage => CurrentSlot?.State switch
    {
        PageState.Unsupported => "This page's image format isn't supported on this device.",
        PageState.Unreadable => CurrentSlot.Message ?? "This page couldn't be read. The file may be damaged.",
        _ => null,
    };

    /// <summary>Decoded pages held right now (for tests: never more than three).</summary>
    internal int DecodedPageCount => pages.DecodedCount;

    internal PageImageCache Pages => pages;

    /// <summary>The view reports its size in device pixels; pages are decoded to fit it.</summary>
    public void SetScreenPixels(PixelSize size)
    {
        if (size == screenPixels || size.Width <= 0 || size.Height <= 0)
            return;
        screenPixels = size;
        if (!closed)
            CurrentSlot = pages.Show(CurrentIndex, screenPixels);
    }

    /// <summary>Zoomed past 1:1: ask for a sharper decode of the current page.</summary>
    public void RequestDetail(double zoom)
    {
        if (closed || zoom <= 1.05 || screenPixels.Width <= 0)
            return;
        double factor = Math.Min(zoom, 2.5);
        pages.RequestDetail(CurrentIndex, new PixelSize((int)(screenPixels.Width * factor), (int)(screenPixels.Height * factor)));
    }

    public bool GoNext() => GoTo(CurrentIndex + 1);

    public bool GoPrevious() => GoTo(CurrentIndex - 1);

    /// <summary>A tap on, or swipe towards, a side of the screen. Right means "next" left-to-right and "previous" right-to-left.</summary>
    public bool Turn(PhysicalSide side)
    {
        bool towardsNext = (side == PhysicalSide.Right) != IsRightToLeft;
        return towardsNext ? GoNext() : GoPrevious();
    }

    public bool GoTo(int index)
    {
        if (closed || index < 0 || index >= PageCount || index == CurrentIndex)
            return false;
        CurrentIndex = index;
        turnStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        CurrentSlot = pages.Show(index, screenPixels);
        SlotVersion++;
        ReportTiming(CurrentSlot);
        QueueProgress(index);
        return true;
    }

    [RelayCommand]
    private void ToggleChrome() => IsChromeVisible = !IsChromeVisible;

    /// <summary>The reader's manual choice: stored for this comic and becomes the last-used direction (Step 3 rules).</summary>
    [RelayCommand]
    private void ToggleDirection()
    {
        var next = IsRightToLeft ? ReadingDirection.LeftToRight : ReadingDirection.RightToLeft;
        Console.WriteLine($"[Paperbunkr] reader: direction toggle to {next}");
        library.SetDirectionOverride(comic.Entry.Id, next);
        Direction = next;
    }

    [RelayCommand]
    private void Back() => navigation.GoBack();

    private void QueueProgress(int index)
    {
        lock (progressLock)
            pendingProgress = index;
        progressTimer.Change(ProgressDebounce, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Saves any pending page change now. Safe from any thread.</summary>
    public void FlushProgress()
    {
        int? page;
        lock (progressLock)
        {
            page = pendingProgress;
            pendingProgress = null;
        }
        progressTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (page is int p)
        {
            library.UpdateProgress(comic.Entry.Id, p);
            Console.WriteLine($"[Paperbunkr] reader: progress saved, page {p + 1} of {PageCount}");
        }
    }

    /// <summary>App going to the background: save progress and free every bitmap.</summary>
    public void OnBackgrounded()
    {
        FlushProgress();
        pages.ReleaseAll();
        CurrentSlot = null;
    }

    /// <summary>Back in the foreground: decode the window again.</summary>
    public void OnForegrounded()
    {
        if (!closed)
            CurrentSlot = pages.Show(CurrentIndex, screenPixels);
    }

    /// <summary>Popped from navigation (back button or chrome): save, release, close the archive.</summary>
    public void OnLeaving()
    {
        if (closed)
            return;
        FlushProgress();
        Console.WriteLine("[Paperbunkr] reader: closed");
        closed = true;
        progressTimer.Dispose();
        pages.Dispose();
        comic.Dispose();
        onClosed?.Invoke(comic.Entry.Id);
    }
}
