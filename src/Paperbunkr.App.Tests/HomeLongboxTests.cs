using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.Home;
using Paperbunkr.App.Views;
using Paperbunkr.App.Views.Home;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class HomeLongboxTests : IDisposable
{
    private readonly string? _original = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"pb_home_longbox_{Guid.NewGuid():N}");
    private readonly string _db;
    private readonly CoverCacheTestRedirect _cover = new();

    public HomeLongboxTests()
    {
        Directory.CreateDirectory(_folder);
        _db = Path.Combine(_folder, "home.db");
        PaperbunkrDbContext.DatabasePathOverride = _db;
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _original;
        _cover.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private static void SeedLibrary()
    {
        using var context = PaperbunkrDb.CreateContext();
        var now = DateTime.UtcNow;
        foreach (var (name, read, added) in new[]
                 {
                     ("Night Courier", 3, now.AddDays(-80)), ("Salt and Static", 0, now.AddHours(-3)), ("Orbit Hunters", 0, now.AddDays(-40)),
                     ("Midnight Four", 0, now.AddDays(-60)), ("Glass Fleet", 1, now.AddDays(-2)), ("Iron Orchard", 0, now.AddDays(-30)),
                 })
        {
            var series = new Series { Name = name };
            context.Series.Add(series);
            context.SaveChanges();
            for (int i = 1; i <= 4; i++)
            {
                context.Issues.Add(new Issue
                {
                    SeriesId = series.Id,
                    Number = i.ToString(),
                    FilePath = $@"C:\x\{name}\{i}.cbz",
                    PageCount = 20,
                    LastPageRead = i <= read ? 20 : null,
                    OpenedTime = i <= read ? now.AddDays(-2) : null,
                    AddedTime = added,
                });
            }
        }

        context.SaveChanges();
    }

    private static void RenderIn(string theme, Action body) => PinnedThread.Run(() =>
    {
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            using var styles = AppStyles();
            using var tokens = AppResources();
            body();
        });
        return 0;
    });

    private static HomeScreenViewModel NewVm(IHomePickSkipStore? store = null) =>
        new(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: store ?? new MemoryHomePickSkipStore());

    [Fact]
    public void Upgrade_SwitchesTheOptionalSectionsOffOnce_AndKeepsTheUsersOtherChoices()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.GetOrCreateAppSettings().HomeHiddenSections = "collections";
            context.SaveChanges();
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            HomeLayoutUpgrade.Run(context, _folder);
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            var hidden = context.GetOrCreateAppSettings().HomeHiddenSections!.Split(',');
            Assert.Equal(new[] { "collections", "needsAttention", "continueReading", "upNext" }.OrderBy(x => x), hidden.OrderBy(x => x));
            context.GetOrCreateAppSettings().HomeHiddenSections = HomeSectionKey.NoneHidden;
            context.SaveChanges();
        }

        Assert.True(File.Exists(Path.Combine(_folder, HomeLayoutUpgrade.MarkerName)));
        using (var context = PaperbunkrDb.CreateContext())
        {
            HomeLayoutUpgrade.Run(context, _folder);
            Assert.Equal(HomeSectionKey.NoneHidden, context.GetOrCreateAppSettings().HomeHiddenSections);
        }
    }

    [Fact]
    public void SkipStore_RemembersSkipsForTheDayOnly_AndRestoreForgetsThem()
    {
        var store = new HomePickSkipStore(_folder);
        var day = new DateOnly(2026, 12, 12);

        store.Skip(5, day);
        store.Skip(9, day);
        store.Skip(5, day);

        Assert.True(new HomePickSkipStore(_folder).SkippedSeriesIds(day).SetEquals(new[] { 5, 9 }));
        Assert.Empty(store.SkippedSeriesIds(day.AddDays(1)));

        store.Restore(5, day);
        Assert.True(store.SkippedSeriesIds(day).SetEquals(new[] { 9 }));
    }

    [Fact]
    public void ContextMenus_OfferTheRightActionsForEachKindOfItem()
    {
        SeedLibrary();
        var vm = NewVm();
        var provider = new HomeContextMenuProvider(vm);

        var pick = provider.BuildContextMenu(vm.Picks[0])!;
        Assert.Equal(new[] { "Read now", "Open details", "Show in Library", null, "Not today", "Not interested in this series" }, pick.Select(e => e.Header));
        Assert.Equal(vm.Picks[0].Sample.SeriesName, provider.BuildContextMenuHeading(vm.Picks[0])!.Title);

        var tile = vm.ArrivalDays.SelectMany(d => d.Tiles).First();
        Assert.Equal(new[] { "Read", "Open series", "Show in Library" }, provider.BuildContextMenu(tile)!.Select(e => e.Header));
        Assert.Null(provider.BuildContextMenu("something else"));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    [InlineData("tokyo_midnight")]
    public void Home_AtTheMinimumWindow_ShowsTheHeaderAndTheOpenPickWithoutScrolling(string theme)
    {
        SeedLibrary();
        RenderIn(theme, () =>
        {
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
            window.Show();
            vm.GoHomeCommand.Execute(null);
            vm.Home.LoadFromDatabase();
            RunLayout(window);

            var home = window.GetVisualDescendants().OfType<HomeScreen>().Single();
            var header = home.GetVisualDescendants().OfType<HomeHeader>().Single();
            Assert.True(header.IsEffectivelyVisible);
            Assert.Contains(vm.Home.Greeting, new[] { "Good morning", "Good afternoon", "Good evening", "Late-night reading?" });
            var search = home.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "SearchBox");
            Assert.True(search.IsEffectivelyVisible);
            Assert.True(search.Bounds.Width >= 180);

            var comics = home.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("comic")).ToList();
            Assert.Equal(vm.Home.Picks.Count, comics.Count);
            var open = Assert.Single(comics, b => b.Classes.Contains("open"));
            Assert.True(open.IsEffectivelyVisible);
            var topLeft = open.TranslatePoint(default, home)!.Value;
            Assert.True(topLeft.Y + 330 <= home.Bounds.Height, $"open comic bottom {topLeft.Y + 330} vs screen {home.Bounds.Height}");

            var reason = home.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == vm.Home.SelectedPick!.Reason);
            Assert.True(reason.IsEffectivelyVisible);
            Assert.Contains(home.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("groupTab") && b.IsEffectivelyVisible
                && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == vm.Home.Picks[0].GroupLabel));

            string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
                var rtb = new RenderTargetBitmap(new PixelSize(1366, 768));
                rtb.Render(window);
                rtb.Save(Path.Combine(outDir, $"home-longbox-{theme}.png"), PngBitmapEncoderOptions.Default);
            }

            window.Close();
        });
    }

    private static void SeedEverySection()
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().HomeHiddenSections = HomeSectionKey.NoneHidden;
        context.SaveChanges();
        var series = context.Series.OrderBy(x => x.Id).ToList();
        var collection = Paperbunkr.Data.Collections.CollectionService.Create(context, "Favourites");
        Paperbunkr.Data.Collections.CollectionService.AddItems(context, collection.Id, seriesIds: series.Take(3).Select(x => x.Id).ToArray());
        var list = new ReadingList { Name = "Winter reading", Description = "Cold-weather stories in the order they hang together." };
        foreach (var issue in context.Issues.Where(i => i.SeriesId == series[2].Id).OrderBy(i => i.Id).ToList())
        {
            list.Items.Add(new ReadingListItem { IssueId = issue.Id, SortOrder = list.Items.Count });
        }

        context.ReadingLists.Add(list);
        var relation = new MediaRelation { SourceSeriesId = series[0].Id, TargetSeriesId = series[3].Id, RelationType = RelationType.Sequel };
        relation.Evidence.Add(new RelationEvidence { MediaRelation = relation, Provider = RelationEvidenceProvider.User, Confidence = 1.0m });
        context.MediaRelations.Add(relation);
        var bookSeries = new BookSeries { Name = "Dune" };
        context.BookSeries.Add(bookSeries);
        context.SaveChanges();
        context.Books.AddRange(
            new Book { Title = "Dune 1", BookSeriesId = bookSeries.Id, SeriesIndex = 1, Status = BookReadingStatus.Finished, LastOpenedTime = DateTime.UtcNow.AddDays(-3), Format = BookFormat.Epub, FilePath = @"C:\d1.epub", AddedTime = DateTime.UtcNow.AddDays(-90) },
            new Book { Title = "Dune 2", BookSeriesId = bookSeries.Id, SeriesIndex = 2, Format = BookFormat.Epub, FilePath = @"C:\d2.epub", AddedTime = DateTime.UtcNow.AddDays(-90) },
            new Book { Title = "Just added", Format = BookFormat.Epub, FilePath = @"C:\new.epub", AddedTime = DateTime.UtcNow.AddHours(-5) });
        var today = DateTime.Today;
        Paperbunkr.Data.Acquisition.WantedService.TrackVolume(context, new Paperbunkr.Data.ComicVine.ComicVineVolume(10, "Salt and Static", "Image", 1992, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
        context.PullListReleases.Add(new PullListRelease { ExternalIssueId = 1, SeriesId = 10, SeriesName = "Salt and Static", IssueNumber = "9", StoreDate = today, FetchedAt = DateTime.UtcNow });
        context.SaveChanges();
    }

    [Fact]
    public void FullPage_RendersEverySectionWithItsHeading()
    {
        SeedLibrary();
        SeedEverySection();
        RenderIn("default", () =>
        {
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1366, Height = 2900 };
            window.Show();
            vm.GoHomeCommand.Execute(null);
            vm.Home.LoadFromDatabase();
            RunLayout(window);
            TestDispatcher.Drain();
            RunLayout(window);

            var home = window.GetVisualDescendants().OfType<HomeScreen>().Single();
            var keys = vm.Home.Sections.Select(x => x.Key).ToList();
            Assert.Equal(HomeSectionKey.Default.Count, keys.Count);
            foreach (var section in vm.Home.Sections)
            {
                var heading = home.GetVisualDescendants().OfType<TextBlock>()
                    .FirstOrDefault(t => t.Text == section.Title && t.IsEffectivelyVisible && t.Bounds.Width > 0);
                Assert.True(heading is not null, $"no visible heading for {section.Key} ({section.Title})");
            }

            var oversize = home.GetVisualDescendants().OfType<Control>()
                .Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.GetVisualAncestors().OfType<ScrollViewer>().Count(sv => sv.Name != "PageScroller") == 0)
                .Where(c => c.TranslatePoint(new Point(c.Bounds.Width, 0), home) is { } r && r.X > home.Bounds.Width + 1)
                .Select(c => c.GetType().Name)
                .Distinct()
                .ToList();
            Assert.True(oversize.Count == 0, "wider than the screen: " + string.Join(", ", oversize));

            string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
                var rtb = new RenderTargetBitmap(new PixelSize(1366, 2900));
                rtb.Render(window);
                rtb.Save(Path.Combine(outDir, "home-longbox-full.png"), PngBitmapEncoderOptions.Default);
            }

            window.Close();
        });
    }

    [Fact]
    public void Customise_OpensFromTheHeader_ListsEverySection_AndKeysDoNotLeakIntoSearch()
    {
        SeedLibrary();
        RenderIn("default", () =>
        {
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
            window.Show();
            vm.GoHomeCommand.Execute(null);
            vm.Home.LoadFromDatabase();
            RunLayout(window);

            var home = window.GetVisualDescendants().OfType<HomeScreen>().Single();
            var button = home.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CustomizeButton");
            button.Command!.Execute(null);
            TestDispatcher.Drain();
            RunLayout(window);

            Assert.True(vm.Home.IsCustomizeOpen);
            Assert.Equal(HomeSectionKey.Default.Count, vm.Home.Customize.Sections.Count);
            Assert.Equal(vm.Home.Customize.Sections.Count(r => r.IsVisible), vm.Home.Customize.Map.Count);
            Assert.Single(vm.Home.Customize.Map, b => b.FoldAfter);

            var spotlightRow = vm.Home.Customize.Sections.Single(r => r.Key == HomeSectionKey.Spotlight);
            for (int i = 0; i < 4; i++)
            {
                vm.Home.Customize.MoveDownCommand.Execute(spotlightRow);
                TestDispatcher.Drain();
            }

            Assert.Equal(4, vm.Home.Customize.Sections.IndexOf(spotlightRow));
            Assert.Equal(HomeSectionKey.Spotlight, vm.Home.Sections[1].Key);

            string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
                var rtb = new RenderTargetBitmap(new PixelSize(1366, 768));
                rtb.Render(window);
                rtb.Save(Path.Combine(outDir, "home-longbox-customise.png"), PngBitmapEncoderOptions.Default);
            }

            vm.Home.CloseCustomizeCommand.Execute(null);
            window.Close();
        });
    }

    [Fact]
    public void LongboxKeyboard_FlipsWithTheArrowKeys_AndSkipsWithS()
    {
        SeedLibrary();
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                var previous = InputServiceLocator.Current;
                InputServiceLocator.Current = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
                try
                {
                    var vm = new MainViewModel();
                    var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
                    window.Show();
                    vm.GoHomeCommand.Execute(null);
                    vm.Home.LoadFromDatabase();
                    RunLayout(window);

                    int before = vm.Home.Picks.Count;
                    Assert.True(before >= 3);
                    var open = window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("comic") && b.Classes.Contains("open"));
                    open.Focus(NavigationMethod.Directional);
                    RunLayout(window);

                    Press(window, Key.Right);
                    TestDispatcher.Drain();
                    Assert.Equal(1, vm.Home.SelectedPickIndex);

                    Press(window, Key.S);
                    TestDispatcher.Drain();
                    RunLayout(window);
                    Assert.Equal(before - 1, vm.Home.Picks.Count);
                    window.Close();
                }
                finally
                {
                    InputServiceLocator.Current = previous;
                }
            });
            return 0;
        });
    }
}
