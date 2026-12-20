using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.App.Views;
using Paperbunkr.App.Views.EntityPages;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests.EntityPages;

[Collection(nameof(AvaloniaTestCollection))]
public class CastParityTests : IDisposable
{
    private readonly string? _oldPath = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _oldImages = EntityImageCache.CacheDirectory;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"pb_castparity_{Guid.NewGuid():N}");
    private readonly CoverCacheTestRedirect _covers = new();
    private readonly int _storm, _wolverine, _westchester, _solo;

    private PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_folder, "library.db")}").Options);

    public CastParityTests()
    {
        Directory.CreateDirectory(_folder);
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_folder, "library.db");
        EntityImageCache.CacheDirectory = Path.Combine(_folder, "entity-images");
        using var context = Context();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Uncanny X-Men", ContentType = ContentType.Comic };
        for (int n = 1; n <= 6; n++)
        {
            context.Issues.Add(new Issue
            {
                Series = series, Number = n.ToString(), Year = 1980 + n, PageCount = 20, LastPageRead = n == 1 ? 19 : 0, FilePath = $"C:\\fixtures\\p{n}.cbz",
                Characters = n == 6 ? "Storm, Solo" : "Storm, Wolverine", Locations = "Westchester", OpenedTime = n == 2 ? new DateTime(2026, 1, 1) : null,
            });
        }

        context.SaveChanges();
        EntityIndexSync.RebuildAll(context);
        context.EventMemberships.Add(new EventMembership { StoryEvent = new StoryEvent { Name = "Phoenix Saga" }, IssueId = series.Issues.First().Id });
        context.Characters.Single(c => c.Name == "Storm").Description = string.Join(" ", Enumerable.Repeat("Weather answers to her mood and she keeps it still.", 12));
        context.SaveChanges();
        _storm = context.Characters.Single(c => c.Name == "Storm").Id;
        _wolverine = context.Characters.Single(c => c.Name == "Wolverine").Id;
        _solo = context.Characters.Single(c => c.Name == "Solo").Id;
        _westchester = context.Locations.Single().Id;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _oldPath;
        EntityImageCache.CacheDirectory = _oldImages;
        _covers.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    private MetadataEntityDetailScreenViewModel Page(EntityCatalog? catalog = null) =>
        new(() => { }, _ => { }, _ => { }, Context, (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue), null, catalog);

    private void OnScreen(MetadataEntityDetailScreenViewModel page, ComicMetadataEntityKind kind, int id,
        Action<MetadataEntityDetailScreenView, Window> body) => Theming.FoundationStyleTests.WithFoundation("default", () =>
    {
        var view = new MetadataEntityDetailScreenView { DataContext = page };
        var input = ReaderTestInput.Create();
        view.InputService = input;
        var window = new Window { Width = 1366, Height = 768, Content = view };
        InputHost.Attach(window, input);
        window.Show();
        page.Load(kind, id);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        SeriesStructureUiTests.Pump(page.CatalogTask);
        RunLayout(window);
        view.FindControl<ScrollViewer>("PageScroller")!.Offset = default;
        RunLayout(window);
        body(view, window);
        window.Close();
    });

    private static Point Middle(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width * 0.8, control.Bounds.Height * 0.2), window)!.Value;

    [Fact]
    public void TheCard_TiltsFlipsAndSpreads_AndStaysStillWhenMotionIsReduced()
    {
        OnScreen(Page(), ComicMetadataEntityKind.Character, _storm, (view, window) =>
        {
            var card = view.FindControl<CollectorCard>("HeroImage")!;
            var button = card.FindControl<Button>("CardButton")!;
            window.MouseMove(new Point(5, 700));
            window.MouseMove(Middle(button, window));
            RunLayout(window);
            Assert.IsType<Rotate3DTransform>(card.FindControl<Panel>("Tilt")!.RenderTransform);

            Assert.True(card.FindControl<Panel>("Frame")!.IsPointerOver);
            var fans = card.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("cardFan")).ToList();
            Assert.Equal(2, fans.Count);

            int asked = 0;
            ((MetadataEntityDetailScreenViewModel)view.DataContext!).FlipRequested += (_, _) => asked++;
            window.MouseDown(Middle(button, window), MouseButton.Left);
            window.MouseUp(Middle(button, window), MouseButton.Left);
            Assert.Equal(1, asked);
            for (int i = 0; i < 60 && !card.IsFlipped; i++) { Thread.Sleep(20); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); TestDispatcher.Drain(); }
            Assert.True(card.IsFlipped);
            Assert.True(card.FindControl<Border>("Back")!.IsVisible);

            var preference = Paperbunkr.App.Theming.Motion.MotionPolicy.Preference;
            Paperbunkr.App.Theming.Motion.MotionPolicy.SetPreference(MotionPreferenceMode.Reduced);
            try
            {
                var vm = (MetadataEntityDetailScreenViewModel)view.DataContext!;
                vm.FlipCardCommand.Execute(null);
                Assert.False(card.IsFlipped);
                window.MouseMove(new Point(5, 700));
                window.MouseMove(Middle(button, window));
                Assert.Null(card.FindControl<Panel>("Tilt")!.RenderTransform);
            }
            finally { Paperbunkr.App.Theming.Motion.MotionPolicy.SetPreference(preference); }
        });
    }

    [Fact]
    public void TheStage_ShowsCollage_AndPowersOverflowRoutesToFullStoryFactsWithoutFlipping()
    {
        using (var context = Context())
        {
            context.EntityFacts.AddRange(
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _storm, FactKind = EntityFactKind.Power, Value = "Weather" },
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _storm, FactKind = EntityFactKind.Power, Value = "Flight", Position = 1 });
            context.SaveChanges();
        }

        var page = Page();
        int flips = 0;
        page.FlipRequested += (_, _) => flips++;
        OnScreen(page, ComicMetadataEntityKind.Character, _storm, (view, window) =>
        {
            Assert.NotNull(view.FindControl<Border>("StageTint"));
            var toggle = view.FindControl<Button>("BioToggle")!;
            Assert.True(toggle.IsVisible);
            var bio = view.FindControl<TextBlock>("BioText")!;
            double before = bio.Bounds.Height;
            page.ToggleDescriptionCommand.Execute(null);
            RunLayout(window);
            Assert.True(bio.Bounds.Height > before);
            page.ToggleDescriptionCommand.Execute(null);

            var more = page.FactGroups.Single(g => g.Title == "Powers").Chips[^1];
            Assert.Equal("+1", more.Label);
            more.Command!.Execute(null);
            TestDispatcher.Drain();
            RunLayout(window);
            TestDispatcher.Drain();
            RunLayout(window);
            Assert.Equal(EntityTabIds.Overview, page.SelectedTabId);
            var legacyPowers = Assert.Single(page.LegacyProfileRows, row => row.Label == "Powers");
            Assert.Equal("Weather · Flight", legacyPowers.Value);
            var target = view.FindControl<Control>(EntitySectionIds.StoryFacts)!;
            Assert.Same(target, TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement());
            Assert.Equal(0, flips);

            page.ShowFactsRow = false;
            Assert.False(page.HasFacts);
        });

        using var after = Context();
        Assert.False(after.GetOrCreateAppSettings().CastShowFactsRow);
    }

    [Fact]
    public void TheTimeline_WalksWithArrows_AndEnterReads()
    {
        var read = new List<int>();
        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, read.Add, Context, (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        OnScreen(page, ComicMetadataEntityKind.Character, _storm, (view, window) =>
        {
            var covers = view.FindControl<StoryTimeline>("Story")!.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("timelineCover")).ToList();
            covers[0].Focus(NavigationMethod.Directional);
            Press(window, Key.Right);
            RunLayout(window);
            Assert.True(covers[1].IsFocused);
            Press(window, Key.Enter);
            TestDispatcher.Drain();
            Assert.Single(read);
        });
    }

    [Fact]
    public void OneIssue_PromptsForWhatIsMissing_AndEventRowsCountReads()
    {
        using (var context = Context())
        {
            context.EntityCatalogIssues.Add(new EntityCatalogIssue
            {
                Kind = ComicMetadataEntityKind.Character, EntityId = _solo, Provider = ComicProvider.Metron, ExternalIssueId = 1, ExternalSeriesId = 9,
                SeriesName = "Solo", Number = "1", CoverDate = new DateTime(1990, 1, 1),
            });
            context.SaveChanges();
        }

        var page = Page();
        page.Load(ComicMetadataEntityKind.Character, _solo); SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.True(page.ShowOneIssuePrompt, $"Shelf={page.ShelfCount}; missing={page.MissingCount}");
        EntitySectionNavigationRequestedEventArgs? route = null;
        page.SectionNavigationRequested += (_, args) => route = args;
        page.ShowMissingTabCommand.Execute(null);
        Assert.Equal(EntityTabIds.Missing, route?.TabId);
        Assert.Equal(EntitySectionIds.Missing, route?.SectionId);

        page.Load(ComicMetadataEntityKind.Character, _storm); SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Contains("1 read", Assert.Single(page.Events).Detail);
        page.Load(ComicMetadataEntityKind.Location, _westchester); SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.True(page.EventsTab.IsVisible);
        Assert.False(page.MissingTab.IsVisible);
        Assert.False(page.HasRelationData);
    }

    [Fact]
    public void ShowInLibrary_Refresh_TabStepping_AndTheShortcutsDialog()
    {
        string? searched = null;
        var page = Page();
        page.ShowInLibrary = name => searched = name;
        OnScreen(page, ComicMetadataEntityKind.Character, _storm, (view, window) =>
        {
            page.ShowLibraryCommand.Execute(null);
            Assert.Equal("Storm", searched);

            view.FindControl<Button>("BackButton")!.Focus();
            window.KeyPress(Key.PageDown, RawInputModifiers.Control, PhysicalKey.PageDown, null);
            TestDispatcher.Drain(); RunLayout(window);
            Assert.True(page.ShowAppearancesTab);

            var before = page.LoadingTask;
            Press(window, Key.F5);
            TestDispatcher.Drain();
            Assert.NotSame(before, page.LoadingTask);
            SeriesStructureUiTests.Pump(page.LoadingTask);

            page.OpenShortcutsCommand.Execute(null);
            RunLayout(window);
            Assert.True(page.IsShortcutsOpen);
            page.CloseShortcutsCommand.Execute(null);

            var manage = (MenuFlyout)view.FindControl<Button>("ManageButton")!.Flyout!;
            Assert.Equal(new[] { "Change image…", "Reset image", "Refresh profile", "Edit details…", "Merge with another…", "Unmerge", "Open on the map" },
                manage.Items.OfType<MenuItem>().Select(i => i.Header as string).Where(h => h is not null));
        });
    }

    [Fact]
    public void EveryKeyIsInPreferences_AndAControllerCanReachEachPart()
    {
        var actions = InputActionCatalog.CreateWithCoreActions().All.Where(a => a.Id.StartsWith("Cast.", StringComparison.Ordinal)).ToList();
        Assert.Equal(15, actions.Count);

        OnScreen(Page(), ComicMetadataEntityKind.Character, _storm, (view, window) =>
        {
            var focusable = view.GetVisualDescendants().OfType<Button>().Where(b => b.Focusable && b.IsEffectivelyVisible).ToList();
            Assert.Contains(focusable, b => b.Name == "CardButton");
            Assert.Contains(focusable, b => b.Name == "DebutButton");
            Assert.Contains(focusable, b => b.Classes.Contains("tab"));
            Assert.Contains(focusable, b => b.Classes.Contains("timelineCover"));
            ((MetadataEntityDetailScreenViewModel)view.DataContext!).SelectTab(EntityTabIds.Connections);
            RunLayout(window);
            Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("graphNode") && b.Focusable && b.IsEffectivelyVisible);
        });
    }

    private sealed class Unreachable : IEntityCatalogSource
    {
        public Task<CatalogPage> GetEntityIssuesAsync(ComicMetadataEntityKind kind, string externalId, string? page, CancellationToken cancellationToken) =>
            Task.FromException<CatalogPage>(new HttpRequestException("offline"));
    }

    [Fact]
    public async Task MetronBeingUnreachable_LeavesThePageWhole()
    {
        using (var context = Context())
        {
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Character, EntityId = _storm, Provider = ComicProvider.Metron, ExternalId = "4" });
            context.SaveChanges();
        }

        var catalog = new EntityCatalog(Context, (_, _) => new Unreachable());
        Assert.Equal(EntityCatalogOutcome.Failed, await catalog.RefreshAsync(ComicMetadataEntityKind.Character, _storm, false, null, default));

        var page = Page(catalog);
        page.Load(ComicMetadataEntityKind.Character, _storm);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        SeriesStructureUiTests.Pump(page.CatalogTask);

        Assert.StartsWith("Couldn't check", page.CatalogNote);
        Assert.False(page.HasError);
        Assert.Equal(6, page.ShelfCount);
    }

    [Fact]
    public void TheCast_SortsThreeWays_AndShowsAPinBadgeOnHover()
    {
        var cast = new CastScreenViewModel(Context);
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            var screen = new CastScreen { DataContext = cast };
            var window = new Window { Width = 1366, Height = 768, Content = screen };
            window.Show();
            void Load() { SeriesStructureUiTests.Pump(cast.LoadingTask); RunLayout(window); }

            cast.Refresh(); Load();
            Assert.Equal(new[] { "Storm", "Wolverine", "Solo" }, cast.Everyone.Select(c => c.Name));
            cast.SortName = CastScreenViewModel.SortByName; Load();
            Assert.Equal(new[] { "Solo", "Storm", "Wolverine" }, cast.Everyone.Select(c => c.Name));
            cast.SortName = CastScreenViewModel.SortByRecent; Load();
            Assert.Equal("Storm", cast.Everyone[0].Name);

            cast.TogglePinCommand.Execute(cast.Everyone.Single(c => c.Id == _wolverine));
            TestDispatcher.Drain(); Load();
            Assert.Single(cast.Pinned);
            var button = screen.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("castCard") && b.DataContext is CastCard { IsPinned: true });
            Assert.Contains(button.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("castPin") && b.IsEffectivelyVisible);
            window.MouseMove(Middle(button, window));
            RunLayout(window);
            Assert.True(button.IsPointerOver);
            window.Close();
        });
    }

    [Fact]
    public void ChipsAndTheCast_OpenThePage_AndBackReturns()
    {
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            var shell = new MainViewModel();
            shell.GoMetadataEntityByName(ComicMetadataEntityKind.Character, "storm");
            SeriesStructureUiTests.Pump(shell.MetadataEntityDetail.LoadingTask);
            Assert.Equal("metadataEntity", shell.CurrentScreen);
            Assert.Equal("Storm", shell.MetadataEntityDetail.Name);

            shell.MetadataEntityDetail.SelectTab(EntityTabIds.Appearances);
            shell.MetadataEntityDetail.ScrollOffset = 120;
            double restored = -1;
            shell.MetadataEntityDetail.ScrollRestoreRequested += (_, offset) => restored = offset;
            shell.MetadataEntityDetail.OpenTileCommand.Execute(shell.MetadataEntityDetail.Related.Single(t => t.Name == "Wolverine"));
            SeriesStructureUiTests.Pump(shell.MetadataEntityDetail.LoadingTask);
            Assert.Equal("Wolverine", shell.MetadataEntityDetail.Name);
            shell.MetadataEntityDetail.NavigateBackCommand.Execute(null);
            SeriesStructureUiTests.Pump(shell.MetadataEntityDetail.LoadingTask);
            Assert.Equal("Storm", shell.MetadataEntityDetail.Name);
            Assert.True(shell.MetadataEntityDetail.ShowAppearancesTab);
            Assert.Equal(120, restored);

            shell.MetadataEntityDetail.ShowCastCommand.Execute(null);
            SeriesStructureUiTests.Pump(shell.Cast.LoadingTask);
            Assert.True(shell.IsCast);
            Assert.False(shell.ShowShellBreadcrumb);
            shell.Cast.OpenEntity!(ComicMetadataEntityKind.Character, _solo);
            SeriesStructureUiTests.Pump(shell.MetadataEntityDetail.LoadingTask);
            Assert.Equal("Solo", shell.MetadataEntityDetail.Name);
        });
    }
}
