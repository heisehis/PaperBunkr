using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.Mobile.Controls;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;
using Paperbunkr.Mobile.Views;

namespace Paperbunkr.Mobile.Tests;

public class LibraryViewModelTests
{
    /// <summary>A fake "decoder": any page becomes a tiny payload that depends on the page, so a regenerated thumbnail differs.</summary>
    private static byte[]? FakeEncode(byte[] page) => new byte[] { 1, 2, 3, page[0], page[1] };

    private static (LibraryViewModel Vm, FakePlatformStorage Storage, LibraryService Library) Create(
        Func<byte[], byte[]?>? encode = null, long budget = ThumbnailCache.BudgetBytes)
    {
        var storage = new FakePlatformStorage();
        var library = storage.OpenLibrary();
        var thumbnails = new ThumbnailCache(library, storage.Paths, budget, encode ?? FakeEncode);
        return (new LibraryViewModel(library, storage, thumbnails), storage, library);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (int i = 0; !condition() && i < 500; i++)
            await Task.Delay(10); // the dispatcher keeps running while we wait
        Assert.True(condition(), "condition not reached in 5 s");
    }

    private static async Task<ComicTileViewModel> AddAsync(LibraryViewModel vm, FakePlatformStorage storage, string path)
    {
        storage.NextPicks.Enqueue(path);
        await vm.AddCommand.ExecuteAsync(null);
        return vm.Tiles.Single(t => t.Entry.Source.DisplayName == Path.GetFileName(path));
    }

    [Fact]
    public Task Adding_a_comic_shows_a_tile_a_message_and_then_its_thumbnail() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        Assert.True(vm.IsEmpty);

        var tile = await AddAsync(vm, storage, storage.MakeComic("Akira 01.cbz", 5, 1));

        Assert.False(vm.IsEmpty);
        Assert.Equal("1 comic", vm.CountText);
        Assert.Equal("Akira 01.cbz", tile.Title);
        Assert.Equal("5 pages", tile.Meta);
        Assert.Equal("Added “Akira 01.cbz”.", vm.StatusMessage);
        await WaitUntil(() => tile.ThumbnailState == TileThumbnailState.Ready);
        Assert.Equal(storage.Paths.ThumbnailPath(tile.Entry.Id), tile.ThumbnailPath);
        Assert.True(File.Exists(tile.ThumbnailPath));
        Assert.False(tile.ShowPlaceholder);
    });

    [Fact]
    public Task A_cover_that_cannot_be_decoded_shows_the_placeholder() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create(_ => null);
        using var _s = storage;
        var tile = await AddAsync(vm, storage, storage.MakeComic("a.cbz", 3, 1));
        await WaitUntil(() => tile.ThumbnailState == TileThumbnailState.Failed);
        Assert.True(tile.ShowPlaceholder);
        Assert.Null(tile.ThumbnailPath);
    });

    [Fact]
    public Task A_cancelled_pick_changes_nothing() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        storage.NextPicks.Enqueue(null);
        await vm.AddCommand.ExecuteAsync(null);
        Assert.True(vm.IsEmpty);
        Assert.Null(vm.StatusMessage);
    });

    [Fact]
    public Task Adding_the_same_file_twice_says_so() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        string path = storage.MakeComic("a.cbz", 3, 1);
        await AddAsync(vm, storage, path);
        await AddAsync(vm, storage, path);
        Assert.Single(vm.Tiles);
        Assert.Equal("“a.cbz” is already in your library.", vm.StatusMessage);
    });

    [Fact]
    public Task Opening_a_moved_file_marks_the_tile_and_finding_it_again_restores_it() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        string path = storage.MakeComic("a.cbz", 4, 1);
        var tile = await AddAsync(vm, storage, path);

        await tile.OpenCommand.ExecuteAsync(null);
        Assert.StartsWith("Opened “a.cbz”: 4 pages, left to right, page 1 is", vm.StatusMessage);

        string moved = Path.Combine(storage.Downloads, "moved.cbz");
        File.Move(path, moved);
        await tile.OpenCommand.ExecuteAsync(null);
        Assert.True(tile.IsInaccessible);
        Assert.Equal("Can't reach this file", tile.Meta);
        Assert.Equal("a.cbz, Can't reach this file", tile.AccessibleName);

        storage.NextPicks.Enqueue(moved);
        await tile.RelinkCommand.ExecuteAsync(null);
        Assert.False(tile.IsInaccessible);
        Assert.Equal("Found “moved.cbz” again.", vm.StatusMessage); // the tile now shows the file's current name
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Relinking_to_a_different_file_asks_first(bool useIt) => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        string path = storage.MakeComic("a.cbz", 10, 1);
        var tile = await AddAsync(vm, storage, path);
        await WaitUntil(() => tile.ThumbnailState == TileThumbnailState.Ready);
        byte[] oldThumb = File.ReadAllBytes(tile.ThumbnailPath!);
        File.Delete(path);
        await tile.OpenCommand.ExecuteAsync(null);
        storage.NextPicks.Enqueue(storage.MakeComic("b.cbz", 4, 2));

        var relink = tile.RelinkCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.Question is not null);
        Assert.Equal("This looks like a different file from “a.cbz”. Use it anyway?", vm.Question!.Text);
        (useIt ? vm.Question.YesCommand : vm.Question.NoCommand).Execute(null);
        await relink;

        Assert.Null(vm.Question);
        if (useIt)
        {
            Assert.False(tile.IsInaccessible);
            Assert.Equal("4 pages", tile.Meta);
            await WaitUntil(() => tile.ThumbnailState == TileThumbnailState.Ready && File.Exists(tile.ThumbnailPath));
            Assert.NotEqual(oldThumb, File.ReadAllBytes(tile.ThumbnailPath!)); // regenerated from the new file
        }
        else
        {
            Assert.True(tile.IsInaccessible);
            Assert.Equal("Nothing changed.", vm.StatusMessage);
        }
    });

    [Fact]
    public Task Remove_releases_the_grant_deletes_the_thumbnail_and_drops_the_tile_after_the_tap() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        string path = storage.MakeComic("a.cbz", 3, 1);
        var tile = await AddAsync(vm, storage, path);
        await WaitUntil(() => tile.ThumbnailState == TileThumbnailState.Ready);
        string thumb = tile.ThumbnailPath!;

        await tile.RemoveCommand.ExecuteAsync(null);
        Assert.Single(vm.Tiles); // deferred one dispatcher tick (detach-during-routed-event rule)
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(vm.Tiles);
        Assert.Empty(vm.Rows);
        Assert.Equal(new[] { "content://fake/a.cbz" }, storage.Released);
        Assert.False(File.Exists(thumb));
        Assert.True(File.Exists(path));
        Assert.StartsWith("Removed “a.cbz” from your library.", vm.StatusMessage);
    });

    [Fact]
    public Task Startup_gives_back_grants_no_entry_uses() => HeadlessSession.RunAsync(async () =>
    {
        var storage = new FakePlatformStorage();
        using var _s = storage;
        storage.LeakGrant("content://fake/orphan.cbz");
        var library = storage.OpenLibrary();

        var vm = new LibraryViewModel(library, storage, new ThumbnailCache(library, storage.Paths, encode: FakeEncode));
        await vm.Initialization;

        Assert.Equal(new[] { "content://fake/orphan.cbz" }, vm.ReleasedOnStartup);
        Assert.Empty(await storage.ListHeldAsync());
    });

    [Fact]
    public Task Starting_another_action_declines_an_open_question() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        string path = storage.MakeComic("a.cbz", 10, 1);
        var tile = await AddAsync(vm, storage, path);
        File.Delete(path);
        await tile.OpenCommand.ExecuteAsync(null);
        storage.NextPicks.Enqueue(storage.MakeComic("b.cbz", 4, 2));

        var relink = tile.RelinkCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.Question is not null);

        // The reader taps Add instead of answering: the question goes away as a "no", the relink finishes, the add proceeds.
        storage.NextPicks.Enqueue(storage.MakeComic("c.cbz", 3, 3));
        await vm.AddCommand.ExecuteAsync(null);
        await relink;

        Assert.Null(vm.Question);
        Assert.True(tile.IsInaccessible);
        Assert.Contains("content://fake/b.cbz", storage.Released);
        Assert.Equal(2, vm.Tiles.Count);
        Assert.DoesNotContain("content://fake/b.cbz", await storage.ListHeldAsync());
    });

    [Theory]
    [InlineData(379, 3)]  // phone portrait, 16 dp gutters
    [InlineData(300, 2)]  // narrow phone: never fewer than 2
    [InlineData(760, 6)]  // phone landscape
    [InlineData(1200, 9)] // tablet landscape
    public Task Columns_follow_the_available_width(double width, int expected) => HeadlessSession.RunAsync(() =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        vm.SetAvailableWidth(width);
        Assert.Equal(expected, vm.Columns);
    });

    [Fact]
    public Task Rows_pad_the_last_row_so_covers_keep_one_width() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        for (int i = 0; i < 4; i++)
            await AddAsync(vm, storage, storage.MakeComic($"c{i}.cbz", 2, i));
        vm.SetAvailableWidth(379);

        Assert.Equal(2, vm.Rows.Count);
        Assert.Equal(3, vm.Rows[1].Cells.Count);
        Assert.IsType<ComicTileViewModel>(vm.Rows[1].Cells[0]);
        Assert.Same(TileFillerViewModel.Instance, vm.Rows[1].Cells[1]);
    });

    private static Window Show(LibraryViewModel vm, double width = 412, double height = 915)
    {
        var window = new Window
        {
            Content = new MainView { DataContext = new MainViewModel(new NavigationService(vm)) },
            Width = width,
            Height = height,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return window;
    }

    private static string[] VisibleButtonTexts(Visual root) => root.GetVisualDescendants()
        .OfType<Button>()
        .Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 0)
        .Select(b => b.Content as string ?? AutomationProperties.GetName(b) ?? "")
        .ToArray();

    [Fact]
    public Task An_unreachable_tile_says_so_on_the_cover_and_offers_Find_file_again() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        string path = storage.MakeComic("a.cbz", 4, 1);
        var tile = await AddAsync(vm, storage, path);
        var window = Show(vm);
        try
        {
            Assert.Equal(new[] { "Add comic", "a.cbz, 4 pages", "More actions for a.cbz" }, VisibleButtonTexts(window));

            File.Delete(path);
            await tile.OpenCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(new[] { "Add comic", "a.cbz, Can't reach this file", "More actions for a.cbz", "Find file again" },
                VisibleButtonTexts(window));
            Assert.Contains("Can't reach this file", window.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Touch_targets_on_a_tile_are_at_least_48dp() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        await AddAsync(vm, storage, storage.MakeComic("a.cbz", 4, 1));
        var window = Show(vm);
        try
        {
            foreach (var button in window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
            {
                string name = button.Content as string ?? AutomationProperties.GetName(button) ?? "?";
                Assert.True(button.Bounds.Width >= 48 && button.Bounds.Height >= 48, $"{name} is {button.Bounds.Size}");
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Only_the_rows_on_screen_are_realised() => HeadlessSession.RunAsync(async () =>
    {
        var (vm, storage, _) = Create();
        using var _s = storage;
        for (int i = 0; i < 60; i++)
            await AddAsync(vm, storage, storage.MakeComic($"c{i:00}.cbz", 1, i));
        var window = Show(vm);
        try
        {
            int realisedCovers = window.GetVisualDescendants().OfType<CoverImage>().Count();
            Assert.Equal(20, vm.Rows.Count);
            Assert.InRange(realisedCovers, 3, 30); // a phone screen shows ~4 rows of 3; never all 60
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Cover_image_releases_its_bitmap_when_it_leaves_the_screen() => HeadlessSession.RunAsync(async () =>
    {
        string dir = Path.Combine(Path.GetTempPath(), "pb-cover-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "t.png");
            using (var rtb = new RenderTargetBitmap(new PixelSize(30, 45)))
                rtb.Save(file, new PngBitmapEncoderOptions());
            var cover = new CoverImage { FilePath = file };
            var window = new Window { Content = cover };
            window.Show();
            await WaitUntil(() => cover.HasBitmap);

            window.Content = null; // detached, as virtualisation does to an off-screen row
            Assert.False(cover.HasBitmap);
            window.Close();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    });

    [Fact]
    public Task Real_thumbnail_encoding_shrinks_to_the_thumbnail_width_as_JPEG() => HeadlessSession.RunAsync(() =>
    {
        byte[] page;
        using (var rtb = new RenderTargetBitmap(new PixelSize(1200, 1800)))
        using (var ms = new MemoryStream())
        {
            rtb.Save(ms, new PngBitmapEncoderOptions());
            page = ms.ToArray();
        }

        byte[]? jpeg = ThumbnailCache.EncodeWithAvalonia(page, ThumbnailCache.ThumbnailWidth);

        Assert.NotNull(jpeg);
        Assert.Equal(new byte[] { 0xFF, 0xD8 }, jpeg!.Take(2)); // JPEG start-of-image marker
        using var back = new Bitmap(new MemoryStream(jpeg));
        Assert.Equal(ThumbnailCache.ThumbnailWidth, back.PixelSize.Width);
        Assert.Equal(540, back.PixelSize.Height);
        Assert.Null(ThumbnailCache.EncodeWithAvalonia(new byte[] { 1, 2, 3, 4 }, 360)); // not an image: fails cleanly
    });

    [Fact]
    public Task Thumbnail_folder_stays_under_its_budget_dropping_the_least_recently_used() => HeadlessSession.RunAsync(async () =>
    {
        // Each fake thumbnail is 1000 bytes; a 2500-byte budget keeps two.
        var (vm, storage, library) = Create(_ => new byte[1000], budget: 2500);
        using var _s = storage;
        var a = await AddAsync(vm, storage, storage.MakeComic("a.cbz", 1, 1));
        await WaitUntil(() => a.ThumbnailState == TileThumbnailState.Ready);
        await Task.Delay(30);
        var b = await AddAsync(vm, storage, storage.MakeComic("b.cbz", 1, 2));
        await WaitUntil(() => b.ThumbnailState == TileThumbnailState.Ready);
        await Task.Delay(30);
        var cache = new ThumbnailCache(library, storage.Paths, 2500, _ => new byte[1000]);
        await cache.EnsureAsync(a.Entry.Id); // a is used again, so b is now the least recently used
        await Task.Delay(30);
        var c = await AddAsync(vm, storage, storage.MakeComic("c.cbz", 1, 3));
        await WaitUntil(() => c.ThumbnailState == TileThumbnailState.Ready);

        Assert.True(File.Exists(storage.Paths.ThumbnailPath(a.Entry.Id)));
        Assert.False(File.Exists(storage.Paths.ThumbnailPath(b.Entry.Id)));
        Assert.True(File.Exists(storage.Paths.ThumbnailPath(c.Entry.Id)));
    });
}
