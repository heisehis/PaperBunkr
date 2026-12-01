using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Time.Testing;
using Paperbunkr.Mobile.Controls;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Tests;

public class PageGestureModelTests
{
    private static PageGestureModel Fitted(double vw = 400, double vh = 800, double pw = 1000, double ph = 1500)
    {
        var m = new PageGestureModel();
        m.Reset(new Size(vw, vh), new Size(pw, ph));
        return m;
    }

    [Fact]
    public void Fit_keeps_the_aspect_and_centres()
    {
        var m = Fitted();
        Assert.Equal(new Size(400, 600), m.FitSize);
        Assert.Equal(new Point(0, 100), m.Offset);
        Assert.False(m.IsZoomed);
        Assert.True(m.AtEdge(PhysicalSide.Left) && m.AtEdge(PhysicalSide.Right));
    }

    [Fact]
    public void Zoom_keeps_the_point_under_the_fingers_and_clamps()
    {
        var m = Fitted();
        m.ZoomAround(2, new Point(200, 400)); // centre of the page
        Assert.Equal(new Size(800, 1200), m.DisplaySize);
        Assert.Equal(new Point(-200, -200), m.Offset);
        m.ZoomAround(50, new Point(200, 400));
        Assert.Equal(PageGestureModel.MaxZoom, m.Zoom);
        m.ZoomAround(0.2, new Point(200, 400));
        Assert.Equal(1, m.Zoom);
        Assert.Equal(new Point(0, 100), m.Offset);
    }

    [Fact]
    public void Pan_stops_at_the_edges_and_reports_the_rest()
    {
        var m = Fitted();
        m.ZoomAround(2, new Point(0, 0));
        Assert.True(m.AtEdge(PhysicalSide.Left));
        Assert.False(m.AtEdge(PhysicalSide.Right));
        var leftover = m.Pan(new Vector(-1000, 0)); // finger left: page moves left until its right edge shows
        Assert.True(m.AtEdge(PhysicalSide.Right));
        Assert.Equal(-600, leftover.X);
    }

    [Fact]
    public void Double_tap_toggles_between_fit_and_two_times()
    {
        var m = Fitted();
        m.ToggleZoom(new Point(100, 300));
        Assert.Equal(2, m.Zoom);
        m.ToggleZoom(new Point(100, 300));
        Assert.Equal(1, m.Zoom);
    }

    [Theory]
    [InlineData(10, TapZone.Left)]
    [InlineData(132, TapZone.Left)]
    [InlineData(200, TapZone.Centre)]
    [InlineData(268, TapZone.Right)]
    [InlineData(399, TapZone.Right)]
    public void Taps_split_the_screen_in_thirds(double x, TapZone zone)
    {
        Assert.Equal(zone, Fitted().ClassifyTap(new Point(x, 400)));
    }

    [Fact]
    public void Swipes_turn_by_side_and_respect_zoom_edges()
    {
        Assert.Equal(PhysicalSide.Right, PageGestureModel.SwipeTurn(new Vector(-120, 10), false, true, true)); // finger left
        Assert.Equal(PhysicalSide.Left, PageGestureModel.SwipeTurn(new Vector(120, -10), false, true, true));
        Assert.Null(PageGestureModel.SwipeTurn(new Vector(-30, 0), false, true, true));   // too short
        Assert.Null(PageGestureModel.SwipeTurn(new Vector(-100, 90), false, true, true)); // too diagonal
        Assert.Null(PageGestureModel.SwipeTurn(new Vector(-120, 0), true, true, false));  // zoomed, right edge not showing: a pan
        Assert.Equal(PhysicalSide.Right, PageGestureModel.SwipeTurn(new Vector(-120, 0), true, false, true));
    }
}

/// <summary>Makes tiny real bitmaps, counts the ones still alive, and fails pages that start with the marker byte.</summary>
internal sealed class CountingDecoder : IPageDecoder
{
    public const byte UnsupportedMarker = 0xEE;
    private int live;

    public int Live => Volatile.Read(ref live);

    public int MaxLive { get; private set; }

    public int Decoded { get; private set; }

    public DecodedPage Decode(byte[] pageBytes, PixelSize target)
    {
        if (pageBytes.Length > 0 && pageBytes[0] == UnsupportedMarker)
            throw new NotSupportedException("fake: unsupported format");
        var bitmap = new WriteableBitmap(new PixelSize(20, 30), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        int now = Interlocked.Increment(ref live);
        lock (this)
        {
            Decoded++;
            MaxLive = Math.Max(MaxLive, now);
        }
        return new DecodedPage(bitmap, () => Interlocked.Decrement(ref live));
    }
}

public class ReaderViewModelTests
{
    private sealed class Rig : IDisposable
    {
        public FakePlatformStorage Storage { get; } = new();
        public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 17, 12, 0, 0, TimeSpan.Zero));
        public CountingDecoder Decoder { get; } = new();
        public LibraryService Library { get; private set; } = null!;
        public NavigationService Navigation { get; } = new(new object());
        public CatalogEntry Entry { get; private set; } = null!;

        public static async Task<Rig> CreateAsync(int pages, int[]? unsupported = null, string manga = "")
        {
            var rig = new Rig();
            string path = rig.Storage.MakeComic("comic.cbz", pages, 1);
            if (unsupported is not null || manga.Length > 0)
                Rewrite(path, pages, unsupported ?? Array.Empty<int>(), manga);
            rig.Library = rig.Storage.OpenLibrary(rig.Clock);
            rig.Storage.NextPicks.Enqueue(path);
            var picked = await rig.Storage.PickComicAsync();
            rig.Entry = (await rig.Library.AddAsync(picked!)).Entry!;
            return rig;
        }

        private static void Rewrite(string path, int pages, int[] unsupported, string manga)
        {
            File.Delete(path);
            using var zip = new System.IO.Compression.ZipArchive(File.Create(path), System.IO.Compression.ZipArchiveMode.Create);
            if (manga.Length > 0)
            {
                using var info = zip.CreateEntry("ComicInfo.xml").Open();
                info.Write(System.Text.Encoding.UTF8.GetBytes($"<ComicInfo><Manga>{manga}</Manga></ComicInfo>"));
            }
            for (int i = 1; i <= pages; i++)
            {
                using var s = zip.CreateEntry($"{i:000}.jpg").Open();
                s.Write(new[] { unsupported.Contains(i - 1) ? CountingDecoder.UnsupportedMarker : (byte)1, (byte)i });
            }
        }

        public async Task<ReaderViewModel> OpenAsync()
        {
            var result = await Library.OpenAsync(Entry.Id);
            var reader = new ReaderViewModel(result.Comic!, Library, Navigation, Decoder, Clock);
            reader.SetScreenPixels(new PixelSize(1080, 2200));
            Navigation.NavigateTo(reader);
            return reader;
        }

        public LibraryService Restarted() =>
            Storage.OpenLibrary(Clock);

        public void Dispose() => Storage.Dispose();
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (int i = 0; !condition() && i < 500; i++)
            await Task.Delay(10);
        Assert.True(condition(), "condition not reached in 5 s");
    }

    [Fact]
    public Task Left_to_right_right_side_is_next_and_stops_at_the_ends() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(3);
        var r = await rig.OpenAsync();
        Assert.Equal(ReadingDirection.LeftToRight, r.Direction);
        Assert.Equal("1 / 3", r.PageLabel);
        Assert.False(r.Turn(PhysicalSide.Left)); // already at the first page
        Assert.True(r.Turn(PhysicalSide.Right));
        Assert.True(r.Turn(PhysicalSide.Right));
        Assert.Equal(2, r.CurrentIndex);
        Assert.False(r.Turn(PhysicalSide.Right)); // last page
        Assert.True(r.Turn(PhysicalSide.Left));
        Assert.Equal("2 / 3", r.PageLabel);
        r.OnLeaving();
    });

    [Fact]
    public Task Right_to_left_flips_the_sides_but_not_the_page_order() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(3, manga: "YesAndRightToLeft");
        var r = await rig.OpenAsync();
        Assert.Equal(ReadingDirection.RightToLeft, r.Direction);
        Assert.False(r.Turn(PhysicalSide.Right)); // "previous" at page 1
        Assert.True(r.Turn(PhysicalSide.Left));   // next
        Assert.Equal(1, r.CurrentIndex);
        Assert.True(r.Turn(PhysicalSide.Right));
        Assert.Equal(0, r.CurrentIndex);
        r.OnLeaving();
    });

    [Fact]
    public Task Direction_toggle_is_saved_for_the_comic_and_becomes_last_used() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(4);
        var r = await rig.OpenAsync();
        r.ToggleDirectionCommand.Execute(null);
        Assert.Equal(ReadingDirection.RightToLeft, r.Direction);
        Assert.Equal("Right to left", r.DirectionLabel);
        Assert.True(r.Turn(PhysicalSide.Left)); // now left means next
        Assert.Equal(1, r.CurrentIndex);
        r.OnLeaving();

        var restarted = rig.Restarted();
        Assert.Equal(ReadingDirection.RightToLeft, restarted.Find(rig.Entry.Id)!.DirectionOverride);
        Assert.Equal(ReadingDirection.RightToLeft, restarted.LastUsedDirection);
    });

    [Fact]
    public Task Progress_is_saved_500ms_after_the_last_turn() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(10);
        var r = await rig.OpenAsync();
        r.GoNext();
        r.GoNext();
        r.GoNext();
        rig.Clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(ReadingProgress.Start, rig.Restarted().Find(rig.Entry.Id)!.Progress); // nothing written yet
        rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(new ReadingProgress(3, 3), rig.Restarted().Find(rig.Entry.Id)!.Progress);

        r.GoPrevious();
        rig.Clock.Advance(ReaderViewModel.ProgressDebounce);
        Assert.Equal(new ReadingProgress(2, 3), rig.Restarted().Find(rig.Entry.Id)!.Progress); // never lowers LastPageRead
        r.OnLeaving();
    });

    [Fact]
    public Task Backgrounding_saves_at_once_and_frees_every_bitmap() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(10);
        var r = await rig.OpenAsync();
        await WaitUntil(() => r.PageImage is not null);
        r.GoNext();

        r.OnBackgrounded();

        Assert.Equal(new ReadingProgress(1, 1), rig.Restarted().Find(rig.Entry.Id)!.Progress);
        Dispatcher.UIThread.RunJobs();
        await WaitUntil(() => rig.Decoder.Live == 0);
        Assert.Equal(0, r.DecodedPageCount);

        r.OnForegrounded();
        await WaitUntil(() => r.PageImage is not null);
        Assert.Equal(1, r.CurrentIndex);
        r.OnLeaving();
    });

    [Fact]
    public Task Never_more_than_three_decoded_pages() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(12);
        var r = await rig.OpenAsync();
        for (int i = 0; i < 11; i++)
        {
            await WaitUntil(() => r.PageImage is not null);
            Assert.InRange(r.DecodedPageCount, 1, 3);
            r.GoNext();
        }
        for (int i = 0; i < 6; i++)
            r.GoPrevious(); // fast turns, no waiting
        await WaitUntil(() => r.PageImage is not null && rig.Decoder.Live <= 3);
        Dispatcher.UIThread.RunJobs();
        // The window holds at most 3 (asserted above on every page). A page can leave the window while its decode is already running
        // (a Skia decode can't be interrupted); that bitmap is disposed the moment it finishes, so at most one extra exists, briefly.
        Assert.InRange(rig.Decoder.MaxLive, 1, 4);
        Assert.True(rig.Decoder.Decoded >= 12);
        r.OnLeaving();
        Dispatcher.UIThread.RunJobs();
        await WaitUntil(() => rig.Decoder.Live == 0);
    });

    [Fact]
    public Task A_page_that_cannot_be_decoded_shows_why_and_turning_still_works() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(4, unsupported: new[] { 1 });
        var r = await rig.OpenAsync();
        r.GoNext();
        await WaitUntil(() => r.HasError);
        Assert.Equal("This page's image format isn't supported on this device.", r.ErrorMessage);
        Assert.Null(r.PageImage);
        Assert.True(r.Turn(PhysicalSide.Right));
        await WaitUntil(() => r.PageImage is not null);
        Assert.False(r.HasError);
        Assert.Equal(2, r.CurrentIndex);
        r.OnLeaving();
    });

    [Fact]
    public Task Back_saves_closes_the_comic_and_returns_to_the_library() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(5);
        var r = await rig.OpenAsync();
        r.GoNext();
        r.GoNext();
        r.BackCommand.Execute(null); // the chrome's back button; the Android back button goes through the same GoBack

        Assert.IsNotType<ReaderViewModel>(rig.Navigation.Current);
        Assert.Equal(new ReadingProgress(2, 2), rig.Restarted().Find(rig.Entry.Id)!.Progress);
        Assert.False(r.GoNext()); // closed

        var again = await rig.OpenAsync(); // reopening resumes where reading stopped
        Assert.Equal(2, again.CurrentIndex);
        again.OnLeaving();
    });

    [Fact]
    public Task Opening_a_cover_from_the_library_shows_the_reader_without_the_app_header() => HeadlessSession.RunAsync(async () =>
    {
        var storage = new FakePlatformStorage();
        using var _s = storage;
        var library = storage.OpenLibrary();
        var vm = new LibraryViewModel(library, storage, new ThumbnailCache(library, storage.Paths, encode: b => new byte[] { 1 }));
        var navigation = new NavigationService(vm);
        vm.Navigation = navigation;
        vm.PageDecoder = new CountingDecoder();
        var shell = new MainViewModel(navigation);
        storage.NextPicks.Enqueue(storage.MakeComic("a.cbz", 6, 1));
        await vm.AddCommand.ExecuteAsync(null);
        var tile = vm.Tiles[0];

        await tile.OpenCommand.ExecuteAsync(null);
        var reader = Assert.IsType<ReaderViewModel>(navigation.Current);
        Assert.False(shell.ShowAppHeader);
        reader.GoNext();
        reader.GoNext();

        Assert.True(navigation.GoBack()); // Android back button path
        Assert.Same(vm, navigation.Current);
        Assert.True(shell.ShowAppHeader);
        Assert.Equal("Page 3 of 6", tile.Meta);
    });

    [Fact]
    public Task Lifecycle_background_saves_and_frees_and_foreground_decodes_again() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(10);
        var r = await rig.OpenAsync();
        var lifecycle = new AppLifecycle(() => rig.Navigation.Current);
        await WaitUntil(() => r.PageImage is not null);
        r.GoNext();
        r.GoNext();

        lifecycle.OnBackground();
        lifecycle.OnBackground(); // Avalonia and the activity can both report it

        Assert.True(lifecycle.IsInBackground);
        Assert.Equal(new ReadingProgress(2, 2), rig.Restarted().Find(rig.Entry.Id)!.Progress); // no 500 ms wait needed
        Assert.Equal(0, r.DecodedPageCount);

        lifecycle.OnForeground();
        await WaitUntil(() => r.PageImage is not null);
        Assert.Equal(2, r.CurrentIndex);
        lifecycle.OnForeground(); // already in the foreground: nothing happens
        r.OnLeaving();
    });

    [Fact]
    public Task Memory_warnings_only_free_bitmaps_when_hidden_or_critical() => HeadlessSession.RunAsync(async () =>
    {
        using var rig = await Rig.CreateAsync(6);
        var r = await rig.OpenAsync();
        var lifecycle = new AppLifecycle(() => rig.Navigation.Current);
        await WaitUntil(() => r.PageImage is not null && r.DecodedPageCount == 2);

        lifecycle.OnTrimMemory(uiHiddenOrWorse: false, critical: false); // moderate/low while reading: keep the page
        Assert.Equal(2, r.DecodedPageCount);

        lifecycle.OnTrimMemory(uiHiddenOrWorse: false, critical: true);  // critical while visible: free, then just the window again
        Assert.Equal(0, r.DecodedPageCount);
        await WaitUntil(() => r.PageImage is not null);

        lifecycle.OnBackground();
        lifecycle.OnTrimMemory(uiHiddenOrWorse: true, critical: false);  // hidden: stays freed
        Assert.Equal(0, r.DecodedPageCount);
        r.OnLeaving();
    });

    [Fact]
    public Task Lifecycle_with_the_library_showing_does_nothing_harmful() => HeadlessSession.RunAsync(() =>
    {
        var lifecycle = new AppLifecycle(() => new LibraryPlaceholderViewModel());
        lifecycle.OnBackground();
        lifecycle.OnTrimMemory(true, true);
        lifecycle.OnForeground();
        Assert.False(lifecycle.IsInBackground);
    });

    [Fact]
    public Task The_whole_page_view_takes_taps_even_beside_a_narrow_page() => HeadlessSession.RunAsync(() =>
    {
        var strip = new WriteableBitmap(new PixelSize(80, 1200), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        var view = new PageView { Source = strip };
        var window = new Avalonia.Controls.Window { Content = view, Width = 400, Height = 800 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        try
        {
            // The strip is drawn ~53 px wide in the middle; the outer thirds are empty and must still be the page view's.
            Assert.Same(view, window.InputHitTest(new Point(380, 400)));
            Assert.Same(view, window.InputHitTest(new Point(20, 400)));
            Assert.Same(view, window.InputHitTest(new Point(200, 400)));

            // A page that couldn't be decoded has no image at all; its message says "tap the sides", so the sides must work.
            view.Source = null;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Same(view, window.InputHitTest(new Point(380, 400)));
            Assert.Same(view, window.InputHitTest(new Point(20, 400)));
        }
        finally
        {
            window.Close();
            strip.Dispose();
        }
    });

    [Fact]
    public Task Taps_and_swipes_on_the_page_view_raise_the_right_requests() => HeadlessSession.RunAsync(() =>
    {
        var view = new PageView { Width = 300, Height = 600 };
        var window = new Avalonia.Controls.Window { Content = view, Width = 300, Height = 600 };
        window.Show();
        view.Measure(new Size(300, 600));
        view.Arrange(new Rect(0, 0, 300, 600));
        var turns = new List<PhysicalSide>();
        int chrome = 0;
        view.TurnRequested += s => turns.Add(s);
        view.ChromeToggleRequested += () => chrome++;
        view.Model.Reset(new Size(300, 600), new Size(100, 150));

        view.HandleSingleTap(new Point(20, 300));
        view.HandleSingleTap(new Point(280, 300));
        view.HandleSingleTap(new Point(150, 300));
        view.FinishDrag(new Vector(-150, 5));
        view.FinishDrag(new Vector(150, 5));

        Assert.Equal(new[] { PhysicalSide.Left, PhysicalSide.Right, PhysicalSide.Right, PhysicalSide.Left }, turns);
        Assert.Equal(1, chrome);

        // Zoomed: edge taps don't turn (the centre still opens the chrome).
        view.Model.ZoomAround(2, new Point(150, 300));
        view.HandleSingleTap(new Point(20, 300));
        view.HandleSingleTap(new Point(150, 300));
        Assert.Equal(4, turns.Count);
        Assert.Equal(2, chrome);
        window.Close();
    });
}

public class PageDecodingTests
{
    private static byte[] Png(int w, int h)
    {
        using var rtb = new RenderTargetBitmap(new PixelSize(w, h));
        using var ms = new MemoryStream();
        rtb.Save(ms, new PngBitmapEncoderOptions());
        return ms.ToArray();
    }

    private static byte[] Jpeg(int w, int h)
    {
        using var rtb = new RenderTargetBitmap(new PixelSize(w, h));
        using var ms = new MemoryStream();
        rtb.Save(ms, new JpegBitmapEncoderOptions { Quality = 80 });
        return ms.ToArray();
    }

    [Fact]
    public Task Real_png_and_jpeg_headers_give_their_sizes() => HeadlessSession.RunAsync(() =>
    {
        Assert.True(Paperbunkr.Mobile.Core.Imaging.ImageHeader.TryGetSize(Png(321, 654), out int w, out int h));
        Assert.Equal((321, 654), (w, h));
        Assert.True(Paperbunkr.Mobile.Core.Imaging.ImageHeader.TryGetSize(Jpeg(1200, 1800), out w, out h));
        Assert.Equal((1200, 1800), (w, h));
    });

    [Theory]
    [InlineData(2000, 3000, 1080, 2200, 1080, 1620)] // ordinary page: fitted by width
    [InlineData(800, 12000, 1080, 2200, 146, 2200)]  // webtoon strip: fitted by height, not 1080 wide x 16200 tall
    [InlineData(4000, 2000, 1080, 2200, 1080, 540)]  // double-page spread
    [InlineData(600, 900, 1080, 2200, 600, 900)]     // small page: never enlarged
    public Task Fit_size_keeps_the_page_inside_the_screen(int pw, int ph, int sw, int sh, int ew, int eh) => HeadlessSession.RunAsync(() =>
    {
        var fit = AvaloniaPageDecoder.FitSize(Png(pw, ph), new PixelSize(sw, sh));
        Assert.Equal(new PixelSize(ew, eh), fit);
    });

    [Fact]
    public Task A_tall_page_decodes_to_fit_the_screen_not_its_width() => HeadlessSession.RunAsync(() =>
    {
        using var page = new AvaloniaPageDecoder().Decode(Png(400, 6000), new PixelSize(1080, 2200));
        Assert.True(page.Bitmap.PixelSize.Height <= 2200, $"decoded {page.Bitmap.PixelSize}");
        Assert.InRange(page.Bitmap.PixelSize.Width, 140, 150);
    });
}
