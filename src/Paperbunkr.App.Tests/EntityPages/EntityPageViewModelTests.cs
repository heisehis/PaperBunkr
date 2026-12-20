using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Views;
using static Paperbunkr.App.Tests.FocusTestHarness;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Tests.EntityPages;

[Collection(nameof(AvaloniaTestCollection))]
public class EntityPageViewModelTests : IDisposable
{
    private readonly string? _oldPath = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _oldImages = EntityImageCache.CacheDirectory;
    private readonly string _oldEvents = StoryEventCoverPaths.CacheDirectory;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"pb_entitypage_{Guid.NewGuid():N}");
    private readonly CoverCacheTestRedirect _covers = new();
    protected readonly int Storm, XMen, Westchester, Claremont, Earth616, Ultimate;

    protected PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_folder, "library.db")}").Options);

    public EntityPageViewModelTests()
    {
        Directory.CreateDirectory(_folder);
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_folder, "library.db");
        EntityImageCache.CacheDirectory = Path.Combine(_folder, "entity-images");
        StoryEventCoverPaths.CacheDirectory = Path.Combine(_folder, "event-covers");
        using var context = Context(); context.Database.EnsureCreated();
        var uncanny = new Series { Name = "Uncanny X-Men", ContentType = ContentType.Comic };
        var ultimate = new Series { Name = "Ultimate X-Men", ContentType = ContentType.Comic };
        for (int n = 1; n <= 8; n++)
        {
            context.Issues.Add(new Issue { Series = n <= 6 ? uncanny : ultimate, Number = n.ToString(), Year = 1980 + n, PageCount = 20, LastPageRead = n == 1 ? 19 : 0,
                Characters = n % 2 == 0 ? "Storm, Wolverine" : "Storm", Teams = "X-Men", Locations = n == 8 ? "Westchester" : null,
                Writer = n <= 6 ? "Claremont" : "Millar", Penciller = "Cockrum", FilePath = $"C:\\fixtures\\issue{n}.cbz" });
        }
        var first = new Continuity { Name = "Earth-616" }; var second = new Continuity { Name = "Ultimate" };
        context.ContinuityMemberships.AddRange(new ContinuityMembership { Series = uncanny, Continuity = first }, new ContinuityMembership { Series = ultimate, Continuity = second });
        context.SaveChanges(); EntityIndexSync.RebuildAll(context);
        context.EventMemberships.Add(new EventMembership { StoryEvent = new StoryEvent { Name = "Phoenix Saga" }, IssueId = uncanny.Issues.First().Id });
        context.SaveChanges();
        Storm = context.Characters.Single(c => c.Name == "Storm").Id; XMen = context.Teams.Single().Id; Westchester = context.Locations.Single().Id;
        Claremont = context.Creators.Single(c => c.Name == "Claremont").Id; Earth616 = first.Id; Ultimate = second.Id;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _oldPath; EntityImageCache.CacheDirectory = _oldImages; StoryEventCoverPaths.CacheDirectory = _oldEvents; _covers.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    protected MetadataEntityDetailScreenViewModel Page() => new(() => { }, _ => { }, _ => { }, Context,
        (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue), action => { action(); return Task.CompletedTask; });

    protected static void Load(MetadataEntityDetailScreenViewModel page, ComicMetadataEntityKind kind, int id)
    {
        page.Load(kind, id); SeriesStructureUiTests.Pump(page.LoadingTask);
    }

    [Fact]
    public void ALocationAfterACreator_HasNoRunsCard()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Creator, Claremont);
        Assert.True(page.HasCareerRuns);

        Load(page, ComicMetadataEntityKind.Location, Westchester);

        Assert.False(page.HasCareerRuns);
        Assert.Empty(page.CareerRuns);
        Assert.False(page.ShowCareerTab);
    }

    [Fact]
    public void CountsAndDetails_ArePluralisedAndHaveNoEmptyParts()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Location, Westchester);
        Assert.Equal("1 appearance · 1 series · 0 read", page.Counts);

        Load(page, ComicMetadataEntityKind.Character, Storm);
        Assert.DoesNotContain(page.Events, e => e.Detail.Contains("·  ·") || e.Detail.Contains("· ·"));
        Assert.Contains(page.Continuities, c => c.Detail == "2 appearances");
    }

    [Fact]
    public void CreatorRoles_AreReadable()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Creator, Claremont);
        Assert.Equal(new[] { "Writer" }, page.Roles.Select(r => r.Role));
    }
    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    public void EveryNewSurface_LaysOut_AndRendersAt1366(string theme)
    {
        using (var context = Context())
        {
            for (int n = 1; n <= 14; n++)
            {
                context.EntityCatalogIssues.Add(new EntityCatalogIssue
                {
                    Kind = ComicMetadataEntityKind.Character, EntityId = Storm, Provider = ComicProvider.Metron, ExternalIssueId = 100 + n, ExternalSeriesId = 5,
                    SeriesName = n < 8 ? "Marauders" : "Uncanny X-Men", Number = (20 + n).ToString(), CoverDate = new DateTime(n < 8 ? 1979 : 1990, 1, 1),
                });
            }

            context.EntityFacts.AddRange(
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = Storm, FactKind = EntityFactKind.Creator, Value = "Claremont" },
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = Storm, FactKind = EntityFactKind.Team, Value = "X-Men" },
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = Storm, FactKind = EntityFactKind.Power, Value = "Weather" },
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = Storm, FactKind = EntityFactKind.Power, Value = "Flight", Position = 1 },
                new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = Storm, FactKind = EntityFactKind.Ally, Value = "Wolverine" });
            context.Characters.Single(c => c.Id == Storm).Description = "Weather witch, thief and later a queen. " + new string('x', 20) + " Her powers answer to her mood, which she has learned to keep very still.";
            context.SaveChanges();
        }

        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, _ => { }, Context, (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var window = new Window { Width = 1302, Height = 768, Content = view }; window.Show(); RunLayout(window);
            page.Load(ComicMetadataEntityKind.Character, Storm); SeriesStructureUiTests.Pump(page.LoadingTask); RunLayout(window);
            string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            void Snap(string name)
            {
                RunLayout(window);
                if (folder is null) return;
                Directory.CreateDirectory(folder);
                using var bitmap = new RenderTargetBitmap(new PixelSize(1302, 768)); bitmap.Render(window);
                bitmap.Save(Path.Combine(folder, $"cast-{name}-{theme}.png"), PngBitmapEncoderOptions.Default);
            }

            Snap("story");
            page.FlipCardCommand.Execute(null);
            Thread.Sleep(400); TestDispatcher.Drain();
            Snap("flipped");
            page.SelectTab(EntityTabIds.Connections); Snap("web");
            Assert.NotEmpty(view.FindControl<Control>("Graph")!.GetVisualDescendants().OfType<Button>());
            page.SelectTab(EntityTabIds.Missing);
            view.FindControl<ScrollViewer>("PageScroller")!.Offset = new Vector(0, 400);
            Snap("missing");
            page.OpenEditCommand.Execute(null); Snap("edit");
            page.CloseEditCommand.Execute(null);
            page.OpenMergeCommand.Execute(null); Snap("merge");
            page.CloseMergeCommand.Execute(null);
            page.AskWantAllCommand.Execute(null); Snap("wantall");
            page.CloseWantAllCommand.Execute(null);
            window.Close();

            var cast = new CastScreenViewModel(Context);
            var screen = new CastScreen { DataContext = cast };
            var castWindow = new Window { Width = 1302, Height = 768, Content = screen }; castWindow.Show();
            cast.Refresh(); SeriesStructureUiTests.Pump(cast.LoadingTask); RunLayout(castWindow);
            Assert.NotEmpty(screen.FindControl<ItemsControl>("EveryoneGrid")!.GetVisualDescendants().OfType<Button>());
            if (folder is not null)
            {
                using var bitmap = new RenderTargetBitmap(new PixelSize(1302, 768)); bitmap.Render(castWindow);
                bitmap.Save(Path.Combine(folder, $"cast-index-{theme}.png"), PngBitmapEncoderOptions.Default);
            }

            castWindow.Close();
        });
    }

    [Fact]
    public void TheKeys_DoWhatTheShortcutsDialogSays()
    {
        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, _ => { }, Context, (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        var opened = new List<int>(); int casts = 0, flips = 0, reads = 0;
        page.OpenEntity = (_, id, _) => opened.Add(id);
        page.OpenCast = () => casts++;
        page.ReadQueue = (_, _) => reads++;
        page.FlipRequested += (_, _) => flips++;
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var input = ReaderTestInput.Create();
            view.InputService = input;
            var window = new Window { Width = 1366, Height = 768, Content = view };
            Paperbunkr.App.Services.Input.InputHost.Attach(window, input);
            window.Show();
            page.Load(ComicMetadataEntityKind.Character, Storm); SeriesStructureUiTests.Pump(page.LoadingTask); RunLayout(window);
            view.FindControl<Button>("BackButton")!.Focus(); RunLayout(window);

            void Key(Avalonia.Input.Key key) { Press(window, key); TestDispatcher.Drain(); RunLayout(window); }

            Key(Avalonia.Input.Key.F); Assert.Equal(1, flips);
            Key(Avalonia.Input.Key.P); Assert.True(page.IsPinned);
            window.KeyPress(Avalonia.Input.Key.D2, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Digit2, "2"); TestDispatcher.Drain(); RunLayout(window); Assert.True(page.ShowAppearancesTab);
            Key(Avalonia.Input.Key.U); Assert.True(page.UnreadOnly);
            Key(Avalonia.Input.Key.R); Assert.Equal(1, reads);
            Key(Avalonia.Input.Key.C); Assert.Equal(1, casts);
            window.KeyPress(Avalonia.Input.Key.OemCloseBrackets, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.BracketRight, "]"); TestDispatcher.Drain(); RunLayout(window); Assert.Single(opened);
            Key(Avalonia.Input.Key.E); Assert.True(page.IsEditDialogOpen);
            window.Close();
        });
    }

    [Fact]
    public async Task WantedFromThePage_AddsAndRemoves_AndTheMenusOfferTheRightThings()
    {
        using (var context = Context())
        {
            for (int n = 1; n <= 3; n++)
            {
                context.EntityCatalogIssues.Add(new EntityCatalogIssue
                {
                    Kind = ComicMetadataEntityKind.Character, EntityId = Storm, Provider = ComicProvider.Metron, ExternalIssueId = 200 + n, ExternalSeriesId = 5,
                    SeriesName = "Marauders", Number = n.ToString(), CoverDate = new DateTime(1979, n, 1),
                });
            }

            context.SaveChanges();
        }

        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);

        page.Missing[0].ToggleCommand.Execute(null);
        Assert.True(page.Missing[0].IsWanted);
        Assert.Equal("Wanted 1", page.MissingWantedLabel);
        page.Missing[0].ToggleCommand.Execute(null);
        Assert.False(page.Missing[0].IsWanted);

        page.AskWantAllCommand.Execute(null);
        Assert.StartsWith("3 issues across 1 series.", page.WantAllSummary);
        await page.ConfirmWantAllCommand.ExecuteAsync(null);
        using (var context = Context())
        {
            Assert.Equal(3, context.WantedIssues.Count());
            Assert.False(Assert.Single(context.WatchedSeries).WatchFutureReleases);
        }
        Assert.False(page.CanWantAll);

        Assert.Equal(new[] { "Remove from Wanted", "View on Metron" }, page.BuildContextMenu(page.Missing[0])!.Select(e => e.Header));
        var cover = page.Timeline.SelectMany(y => y.Covers).First();
        Assert.Equal(new[] { "Read", "Mark read or unread", "Use cover as picture", "Not this character" }, page.BuildContextMenu(cover)!.Select(e => e.Header));
        Assert.Equal(new[] { "Open Uncanny X-Men", "Read from the first appearance", "Save as reading list" }, page.BuildContextMenu(page.SeriesCards[0])!.Select(e => e.Header));
    }

    [Fact]
    public void Pinning_IsRemembered_AndLeadsTheCast()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);
        page.TogglePinCommand.Execute(null);
        Assert.True(page.IsPinned);

        var cast = new CastScreenViewModel(Context, action => { action(); return Task.CompletedTask; });
        cast.Refresh(); SeriesStructureUiTests.Pump(cast.LoadingTask);

        Assert.Equal("Storm", Assert.Single(cast.Pinned).Name);
        Assert.Equal(2, cast.Everyone.Count);
        cast.Search = "wolv";
        Assert.Equal("Wolverine", Assert.Single(cast.Everyone).Name);
        Assert.Empty(cast.Pinned);
    }

    [Fact]
    public void TheTimeline_HasTheShelfByYear_AndASlotForWhatIsMissing()
    {
        using (var context = Context())
        {
            context.EntityCatalogIssues.Add(new EntityCatalogIssue
            {
                Kind = ComicMetadataEntityKind.Character, EntityId = Storm, Provider = ComicProvider.Metron, ExternalIssueId = 99, ExternalSeriesId = 5,
                SeriesName = "Marauders", Number = "1", CoverDate = new DateTime(1975, 3, 1),
            });
            context.SaveChanges();
        }

        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);

        Assert.Equal("1975", page.Timeline[0].Label);
        Assert.Equal(1, page.Timeline[0].Missing);
        Assert.True(page.Timeline[1].IsGap);
        Assert.Equal(8, page.Timeline.Sum(y => y.Covers.Count));
        Assert.True(page.MissingTab.IsVisible);
        Assert.Equal("Marauders #1", Assert.Single(page.Missing).Title);
        page.MissingFilter = MissingFilter.MainSeries;
        Assert.Empty(page.Missing);
        page.ShowMissingOnTimeline = false;
        Assert.Equal(0, page.Timeline.Sum(y => y.Missing));
    }

    [Fact]
    public void Appearances_NarrowBySearchAndStarringRole()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);

        page.AppearanceSearch = "ultimate";
        Assert.Equal(2, page.VisibleAppearances.Count);
        Assert.Equal("2 of 8", page.AppearanceResult);
        page.AppearanceSearch = string.Empty;
        page.StarringOnly = true;
        Assert.True(page.HasNoAppearanceMatches);
    }

    [Fact]
    public void ASpoilerSafeBio_HidesUntilSomethingIsRead_OrItIsAskedFor()
    {
        using (var context = Context())
        {
            context.Characters.Single(c => c.Id == Storm).Description = "Weather.";
            foreach (var issue in context.Issues) issue.LastPageRead = 0;
            context.GetOrCreateAppSettings().CastSpoilerSafeBio = true;
            context.SaveChanges();
        }

        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);

        Assert.True(page.BioHidden);
        Assert.False(page.ShowBio);
        page.RevealBioCommand.Execute(null);
        Assert.True(page.ShowBio);
    }

    [Fact]
    public void NotThisCharacter_EditsTheIssue_AndCanBeUndone()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);
        int issueId;
        using (var context = Context()) issueId = context.Issues.Single(i => i.Number == "2").Id;

        Assert.True(page.RemoveFromIssue(issueId));
        using (var context = Context()) Assert.Equal("Wolverine", context.Issues.Single(i => i.Id == issueId).Characters);

        page.UndoRemoveCommand.Execute(null);
        using (var context = Context()) Assert.Equal("Storm, Wolverine", context.Issues.Single(i => i.Id == issueId).Characters);
    }

    [Fact]
    public void EditedDetails_AreSaved_AndRenamingKeepsTheAppearances()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);
        page.OpenEditCommand.Execute(null);
        page.EditName = "Ororo";
        page.EditDescription = "Weather witch.";

        page.SaveEditCommand.Execute(null);
        SeriesStructureUiTests.Pump(page.LoadingTask);

        Assert.False(page.IsEditDialogOpen);
        Assert.Equal("Ororo", page.Name);
        Assert.Equal("Weather witch.", page.Description);
        Assert.Equal("Appearances 8", page.AppearancesTab.Text);
    }

    [Fact]
    public void Connections_ShowWhatTheTwoShare()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);

        var wolverine = page.GraphNodes.Single(n => n.Tile.Name == "Wolverine");
        page.SelectNodeCommand.Execute(wolverine);

        Assert.Equal(4, page.SharedIssues.Count);
        Assert.Equal("4 shared issues", page.SharedHeading);
    }

    [Fact]
    public void EachLoad_OpensOnTheLeadTab_AndHidesEmptyTabs()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);
        Assert.True(page.ShowOverviewTab);
        Assert.Equal("Appearances 8", page.AppearancesTab.Text);
        page.SelectTab(EntityTabIds.Series);
        Assert.True(page.ShowSeriesTab);

        Load(page, ComicMetadataEntityKind.Creator, Claremont);
        Assert.True(page.ShowCareerTab);
        Assert.False(page.OverviewTab.IsVisible);

        Load(page, ComicMetadataEntityKind.Location, Westchester);
        Assert.True(page.ShowOverviewTab);
        Assert.False(page.EventsTab.IsVisible);
        page.SelectTab(EntityTabIds.Events);
        Assert.True(page.ShowOverviewTab);
    }

    [Fact]
    public void Continue_StartsAtTheFirstUnreadIssueInTheFilter()
    {
        var page = Page(); int read = 0;
        page.ReadQueue = (id, _) => read = id;
        Load(page, ComicMetadataEntityKind.Character, Storm);
        Assert.Equal("Continue · Uncanny X-Men #2", page.PrimaryLabel);

        page.SelectContinuity(Ultimate); SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Equal("Start reading · Ultimate X-Men #7", page.PrimaryLabel);
        page.PrimaryCommand.Execute(null);
        using var context = Context();
        Assert.Equal("7", context.Issues.Find(read)!.Number);
    }

    [Fact]
    public void Appearances_SortAndFilterToUnread()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Character, Storm);
        Assert.Equal(8, page.VisibleAppearances.Count);
        Assert.Equal("Uncanny X-Men #1", page.VisibleAppearances[0].Title);

        page.UnreadOnly = true;
        Assert.Equal(7, page.VisibleAppearances.Count);
        page.SortAppearancesCommand.Execute(AppearanceSort.Newest);
        Assert.Equal("Ultimate X-Men #8", page.VisibleAppearances[0].Title);
        Assert.True(page.SortsByNewest);
        page.SortAppearancesCommand.Execute(AppearanceSort.Series);
        Assert.Equal("Ultimate X-Men #7", page.VisibleAppearances[0].Title);
    }

    [Fact]
    public void RoleChips_NarrowTheCreatorPage_AndKeepTheirCounts()
    {
        using (var context = Context())
        {
            var issue = new Issue { Series = new Series { Name = "Solo", ContentType = ContentType.Comic }, Number = "1", Year = 1990, Writer = "Someone", Penciller = "Claremont", PageCount = 20 };
            context.Issues.Add(issue); context.SaveChanges(); EntityIndexSync.SyncIssue(context, issue.Id);
        }
        var page = Page();
        Load(page, ComicMetadataEntityKind.Creator, Claremont);
        Assert.True(page.ShowRoleChips);
        Assert.Equal(new[] { "All", "Writer 6", "Penciller 1" }, page.RoleChips.Select(c => c.Label));

        page.RoleChips.Single(c => c.Value == "Penciller").ChooseCommand.Execute(null); SeriesStructureUiTests.Pump(page.LoadingTask);

        Assert.Equal("Solo #1", Assert.Single(page.VisibleAppearances).Title);
        Assert.Equal(new[] { "All", "Writer 6", "Penciller 1" }, page.RoleChips.Select(c => c.Label));
        Assert.True(page.RoleChips.Single(c => c.Value == "Penciller").IsSelected);
    }

    [Fact]
    public void RelatedTiles_RankByTogether_OpenWithTheContinuity_AndHaveAMenu()
    {
        var page = Page(); (ComicMetadataEntityKind, int, int?)? opened = null; string? library = null;
        page.OpenEntity = (kind, id, continuity) => opened = (kind, id, continuity);
        page.ShowInLibrary = name => library = name;
        Load(page, ComicMetadataEntityKind.Character, Storm);

        Assert.Equal(new[] { ("X-Men", "8 together"), ("Wolverine", "4 together") }, page.Related.Select(t => (t.Name, t.Caption)));
        page.SelectContinuity(Earth616); SeriesStructureUiTests.Pump(page.LoadingTask);
        var wolverine = page.Related.Single(t => t.Name == "Wolverine");
        page.OpenTileCommand.Execute(wolverine);
        Assert.Equal((ComicMetadataEntityKind.Character, wolverine.Id, (int?)Earth616), opened);

        var menu = page.BuildContextMenu(wolverine)!;
        Assert.Equal(new[] { "Open Wolverine", "Open on the map", "Show in Library", "Pin" }, menu.Select(e => e.Header));
        menu[2].Command!.Execute(null);
        Assert.Equal("Wolverine", library);
        Assert.Contains(page.BuildContextMenu(page.Events[0])!, e => e.Header == "Open on the map");
        Assert.Null(page.BuildContextMenu("something else"));
    }

    [Fact]
    public void ALocationLooksLikeAPlace()
    {
        var page = Page();
        Load(page, ComicMetadataEntityKind.Location, Westchester);
        Assert.True(page.IsWideImage);
        Assert.Equal("Read in order", page.PrimaryLabel);
        Assert.Equal("Who's been here", page.RelatedTitle);
        Assert.Contains(page.Related, t => t.Name == "Storm");
        Assert.False(page.ShowMapInManage);
    }
    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    [InlineData("matrix")]
    public void EveryKind_RendersAt1366_WithItsTabsAndOneScroller(string theme)
    {
        int publisher;
        using (var context = Context())
        {
            var marvel = new Publisher { Name = "Marvel" };
            foreach (var series in context.Series) { series.PublisherEntity = marvel; series.Imprint = series.Name.StartsWith("Ultimate") ? "Ultimate" : "Marvel"; }
            context.SaveChanges(); publisher = marvel.Id;
            var profileFacts = new[]
            {
                (ComicMetadataEntityKind.Team, XMen, EntityFactKind.FormationDate, "1963"),
                (ComicMetadataEntityKind.Team, XMen, EntityFactKind.Headquarters, "Xavier Institute"),
                (ComicMetadataEntityKind.Team, XMen, EntityFactKind.MemberCount, "312"),
                (ComicMetadataEntityKind.Team, XMen, EntityFactKind.SeriesCount, "48"),
                (ComicMetadataEntityKind.Team, XMen, EntityFactKind.Member, "Storm"),
                (ComicMetadataEntityKind.Team, XMen, EntityFactKind.Member, "Wolverine"),
                (ComicMetadataEntityKind.Creator, Claremont, EntityFactKind.BirthDate, "1950-11-25"),
                (ComicMetadataEntityKind.Creator, Claremont, EntityFactKind.Birthplace, "London"),
                (ComicMetadataEntityKind.Creator, Claremont, EntityFactKind.Role, "Writer"),
                (ComicMetadataEntityKind.Creator, Claremont, EntityFactKind.Award, "Will Eisner Hall of Fame"),
                (ComicMetadataEntityKind.Publisher, publisher, EntityFactKind.FoundedYear, "1939"),
                (ComicMetadataEntityKind.Publisher, publisher, EntityFactKind.FirstPublishedYear, "1939"),
                (ComicMetadataEntityKind.Publisher, publisher, EntityFactKind.Headquarters, "New York"),
                (ComicMetadataEntityKind.Publisher, publisher, EntityFactKind.ParentCompany, "Disney"),
                (ComicMetadataEntityKind.Publisher, publisher, EntityFactKind.Website, "https://marvel.com"),
                (ComicMetadataEntityKind.Publisher, publisher, EntityFactKind.Status, "Active"),
            };
            context.EntityFacts.AddRange(profileFacts.Select((fact, index) => new EntityFact
            {
                Kind = fact.Item1, EntityId = fact.Item2, FactKind = fact.Item3, Value = fact.Item4, Position = index,
                SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB,
            }));
            context.SaveChanges();
        }
        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, _ => { }, Context, (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        var kinds = new (ComicMetadataEntityKind Kind, int Id, string[] Tabs)[]
        {
            (ComicMetadataEntityKind.Character, Storm, new[] { "Story", "Appearances 8", "Connections", "Series 2", "Events 1" }),
            (ComicMetadataEntityKind.Team, XMen, new[] { "Story", "Appearances 8", "Connections", "Series 2", "Events 1" }),
            (ComicMetadataEntityKind.Location, Westchester, new[] { "Story", "Appearances 1", "Who's been here", "Series 1" }),
            (ComicMetadataEntityKind.Creator, Claremont, new[] { "Career", "Credits 6", "Collaborators", "Series 1" }),
            (ComicMetadataEntityKind.Publisher, publisher, new[] { "Series 2", "Continuities 2", "Characters 2", "By year" }),
        };
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var window = new Window { Width = 1366, Height = 768, Content = view }; window.Show(); RunLayout(window);
            foreach (var (kind, id, tabs) in kinds)
            {
                page.Load(kind, id); SeriesStructureUiTests.Pump(page.LoadingTask); RunLayout(window);
                var collectorFrame = view.GetVisualDescendants().OfType<Panel>().Single(panel => panel.Name == "Frame");
                var expectedFrame = kind switch
                {
                    ComicMetadataEntityKind.Creator => (Width: 108d, Height: 108d),
                    ComicMetadataEntityKind.Location => (Width: 142d, Height: 82d),
                    _ => (Width: 100d, Height: 142d),
                };
                Assert.Equal(expectedFrame.Width, collectorFrame.Width);
                Assert.Equal(expectedFrame.Height, collectorFrame.Height);
                var strip = view.FindControl<StackPanel>("TabStripPanel")!;
                Assert.Equal(tabs, strip.Children.OfType<Button>().Where(b => b.IsVisible).Select(b => (string)b.Content!));
                Assert.True(view.FindControl<Button>("PrimaryAction")!.IsEffectivelyVisible);
                foreach (string panel in new[] { "OverviewPanel", "CareerPanel", "AppearancesPanel", "SeriesPanel", "EventsPanel", "ContinuitiesPanel", "CharactersPanel" })
                    Assert.DoesNotContain(view.FindControl<Control>(panel)!.GetVisualDescendants().OfType<ScrollViewer>(), s => s.VerticalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled && s.FindAncestorOfType<TextBox>() is null);
                string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
                if (folder is null) continue;
                Directory.CreateDirectory(folder);
                using var bitmap = new RenderTargetBitmap(new PixelSize(1366, 768)); bitmap.Render(window);
                bitmap.Save(Path.Combine(folder, $"entity-{kind.ToString().ToLowerInvariant()}-{theme}.png"), PngBitmapEncoderOptions.Default);
                if (kind == ComicMetadataEntityKind.Character)
                {
                    var manage = view.FindControl<Button>("ManageButton")!;
                    var menu = Assert.IsType<MenuFlyout>(manage.Flyout);
                    Assert.Contains(menu.Items.OfType<MenuItem>(), m => (string?)m.Header == "Change image…");
                    Assert.DoesNotContain(menu.Items, m => m is Paperbunkr.App.Views.CoverPickerView);
                    page.OpenImageDialogCommand.Execute(null); RunLayout(window);
                    Assert.True(page.IsImageDialogOpen);
                    page.CloseImageDialogCommand.Execute(null); RunLayout(window);
                    page.SelectTab(EntityTabIds.Appearances); RunLayout(window);
                    using var grid = new RenderTargetBitmap(new PixelSize(1366, 768)); grid.Render(window);
                    grid.Save(Path.Combine(folder, $"entity-character-appearances-{theme}.png"), PngBitmapEncoderOptions.Default);
                }
            }
            window.Close();
        });
    }
}
