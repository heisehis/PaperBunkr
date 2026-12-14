using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class HomeScreenPitchViewModelTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public HomeScreenPitchViewModelTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_home_pitch_vm_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;

        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private sealed class FakeToastHost : IToastHost
    {
        public List<ToastRequest> Shown { get; } = new();

        public void Show(ToastRequest toast) => Shown.Add(toast);

        public void Close(ToastRequest toast)
        {
        }
    }

    private static int SeedSeries(string name, params (string? Number, int? Read, DateTime? Opened)[] issues)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = name };
        context.Series.Add(series);
        context.SaveChanges();
        foreach (var (number, read, opened) in issues)
        {
            context.Issues.Add(new Issue { SeriesId = series.Id, Number = number, FilePath = $@"C:\x\{name}\{number}.cbz", LastPageRead = read, PageCount = 100, OpenedTime = opened, AddedTime = DateTime.UtcNow.AddDays(-60) });
        }

        context.SaveChanges();
        return series.Id;
    }

    private static void Settings(Action<AppSettings> edit)
    {
        using var context = PaperbunkrDb.CreateContext();
        edit(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    private static HomeScreenViewModel Make(IToastHost? toasts = null, Func<DateTime>? now = null, Action<int>? reader = null,
        Action<string>? preferences = null, IHomePickSkipStore? store = null)
        => new(_ => { }, reader ?? (_ => { }), _ => { }, (_, _) => { }, (_, _) => { }, toastHost: toasts, localNow: now,
            goPreferencesAnchor: preferences, skipStore: store ?? new MemoryHomePickSkipStore());

    private static void Relate(int sourceId, int targetId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var relation = new MediaRelation { SourceSeriesId = sourceId, TargetSeriesId = targetId, RelationType = RelationType.Sequel };
        relation.Evidence.Add(new RelationEvidence { MediaRelation = relation, Provider = RelationEvidenceProvider.User, Confidence = 1.0m });
        context.MediaRelations.Add(relation);
        context.SaveChanges();
    }

    [Fact]
    public void BookRows_AppearOnlyWithBooks_AndOpenTheBookInTheReader()
    {
        Assert.DoesNotContain(Make().Sections, s => s.Key == HomeSectionKey.BookUpNext);

        int seriesId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var series = new BookSeries { Name = "Dune" };
            context.BookSeries.Add(series);
            context.SaveChanges();
            seriesId = series.Id;
            context.Books.AddRange(
                new Book { Title = "Dune 1", BookSeriesId = seriesId, SeriesIndex = 1, Status = BookReadingStatus.Finished, LastOpenedTime = DateTime.UtcNow.AddDays(-3), Format = BookFormat.Epub, FilePath = @"C:\d1.epub", AddedTime = DateTime.UtcNow.AddDays(-90) },
                new Book { Title = "Dune 2", BookSeriesId = seriesId, SeriesIndex = 2, Format = BookFormat.Epub, FilePath = @"C:\d2.epub", AddedTime = DateTime.UtcNow.AddDays(-90) },
                new Book { Title = "Just added", Format = BookFormat.Epub, FilePath = @"C:
ew.epub", AddedTime = DateTime.UtcNow.AddDays(-1) });
            context.SaveChanges();
        }

        int opened = -1;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (id, _) => opened = id, skipStore: new MemoryHomePickSkipStore());

        Assert.Equal(new[] { "Dune 2" }, vm.BookUpNext.Select(c => c.Title));
        Assert.Equal(new[] { "Just added" }, vm.BookRecentlyAdded.Select(c => c.Title));
        Assert.Contains(vm.Sections, s => s.Key == HomeSectionKey.BookUpNext);

        vm.OpenBookRowCommand.Execute(vm.BookUpNext[0]);
        Assert.Equal(vm.BookUpNext[0].Book!.BookId, opened);
    }

    [Fact]
    public void PullListThisWeek_ShowsThisWeeksFollowedReleases_AndOpensWanted()
    {
        var today = new DateTime(2026, 12, 2);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Paperbunkr.Data.Acquisition.WantedService.TrackVolume(context, new Paperbunkr.Data.ComicVine.ComicVineVolume(10, "Spawn", "Image", 1992, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
            context.PullListReleases.Add(new PullListRelease { ExternalIssueId = 1, SeriesId = 10, SeriesName = "Spawn", IssueNumber = "350", StoreDate = today, FetchedAt = DateTime.UtcNow });
            context.PullListReleases.Add(new PullListRelease { ExternalIssueId = 2, SeriesId = 99, SeriesName = "Batman", IssueNumber = "1", StoreDate = today, FetchedAt = DateTime.UtcNow });
            context.SaveChanges();
        }

        int wanted = 0;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { }, localNow: () => today.AddHours(9), goWanted: () => wanted++);

        Assert.Equal(new[] { "Spawn #350" }, vm.PullListThisWeek.Select(c => c.Title));
        Assert.Contains(vm.Sections, s => s.Key == HomeSectionKey.PullListThisWeek);
        vm.OpenPullListThisWeekCommand.Execute(null);
        Assert.Equal(1, wanted);
    }

    [Fact]
    public void Sections_FollowTheDefaultOrder_LeavingOutAnEmptyNeedsAttention()
    {
        var vm = Make();

        Assert.Equal(
            HomeSectionKey.Default.Where(k => k is not (HomeSectionKey.NeedsAttention or HomeSectionKey.ContinueReading or HomeSectionKey.UpNext or HomeSectionKey.BookUpNext)),
            vm.Sections.Select(s => s.Key));
        Assert.False(vm.AllSectionsHidden);
    }

    [Fact]
    public void Sections_FollowASavedOrder()
    {
        Settings(s => s.HomeSectionOrder = "readingList,recentlyAdded");

        var vm = Make();

        int reading = vm.Sections.Select(s => s.Key).ToList().IndexOf(HomeSectionKey.ReadingList);
        int recent = vm.Sections.Select(s => s.Key).ToList().IndexOf(HomeSectionKey.RecentlyAdded);
        Assert.True(reading < recent);
    }

    [Fact]
    public void HiddenSection_IsLeftOut_AndNeverQueried()
    {
        SeedSeries("Unread", ("1", null, null));
        Settings(s => s.HomeHiddenSections = "spotlight");

        var vm = Make();

        Assert.DoesNotContain(vm.Sections, s => s.Key == HomeSectionKey.Spotlight);
        Assert.Empty(vm.Picks);
    }

    [Fact]
    public void AllSectionsHidden_ShowsTheEmptyLine_AndLinksToPreferences()
    {
        Settings(s => s.HomeHiddenSections = string.Join(",", HomeSectionKey.Default));
        string? anchor = null;

        var vm = Make(preferences: a => anchor = a);
        vm.OpenHomePreferencesCommand.Execute(null);

        Assert.True(vm.AllSectionsHidden);
        Assert.Empty(vm.Sections);
        Assert.Equal("appearance.home", anchor);
    }

    [Fact]
    public void NeedsAttention_ShowsUnderTheSpotlight_AndResumesTheNextIssue()
    {
        Settings(s => s.HomeHiddenSections = HomeSectionKey.NoneHidden);
        SeedSeries("Almost", ("1", 100, DateTime.UtcNow.AddDays(-2)), ("2", null, null));
        int? opened = null;

        var vm = Make(reader: id => opened = id);

        Assert.True(vm.HasNeedsAttention);
        Assert.Equal("1 issue left in Almost", vm.NeedsAttention!.Headline);
        Assert.Equal(HomeSectionKey.NeedsAttention, vm.Sections[1].Key);

        vm.OpenAttentionCommand.Execute(null);
        Assert.Equal(vm.NeedsAttention.Attention.ResumeIssueId, opened);
    }

    [Fact]
    public void NotInterested_RemovesTheCardEverywhere_PersistsIt_AndUndoBringsItBack()
    {
        int source = SeedSeries("Source", ("1", null, DateTime.UtcNow));
        int target = SeedSeries("Target", ("1", null, null));
        Relate(source, target);
        var toasts = new FakeToastHost();
        var vm = Make(toasts);
        var card = vm.BecauseYouRead.Single().Cards.Single();

        vm.NotInterestedCommand.Execute(card);
        TestDispatcher.Drain();

        Assert.Empty(vm.BecauseYouRead);
        vm.LoadFromDatabase();
        Assert.Empty(vm.BecauseYouRead);

        var toast = Assert.Single(toasts.Shown);
        var undo = Assert.Single(toast.Actions!);
        Assert.Equal("Undo", undo.Label);
        undo.Command.Execute(null);
        TestDispatcher.Drain();

        Assert.Equal("Target", vm.BecauseYouRead.Single().Cards.Single().Name);
    }

    [Fact]
    public void BecauseYouReadRow_CarriesTheSeedSeriesForItsLeadCard()
    {
        int source = SeedSeries("Source", ("1", null, DateTime.UtcNow));
        Relate(source, SeedSeries("Target", ("1", null, null)));

        var vm = Make();

        Assert.Equal("Source", vm.BecauseYouRead.Single().SeedSeries!.Name);
    }

    [Theory]
    [InlineData(8, "Good morning")]
    [InlineData(14, "Good afternoon")]
    [InlineData(19, "Good evening")]
    [InlineData(23, "Late-night reading?")]
    public void Greeting_FollowsTheLocalTime(int hour, string expected)
    {
        SeedSeries("Anything", ("1", null, null));
        var vm = Make(now: () => new DateTime(2026, 9, 28, hour, 0, 0));

        Assert.Equal(expected, vm.Greeting);
    }

    [Fact]
    public void SeasonalFlourish_OnlyWhenSwitchedOn_AndInSeason()
    {
        var halloween = new DateTime(2026, 10, 30, 12, 0, 0);
        Assert.False(Make(now: () => halloween).HasSeason);

        Settings(s => s.HomeSeasonalFlourish = true);
        var vm = Make(now: () => halloween);
        Assert.True(vm.HasSeason);
        Assert.Equal("Halloween", vm.SeasonLabel);

        Assert.False(Make(now: () => new DateTime(2026, 8, 1)).HasSeason);
    }

    [Fact]
    public void Picks_FillWithWildcards_WithTheOpenOneFollowingTheIndex()
    {
        for (int i = 0; i < 10; i++)
        {
            SeedSeries($"Series {i}", ("1", null, null));
        }

        var vm = Make();

        Assert.Equal(Paperbunkr.Data.Metadata.TodaysPicksResolver.WildcardMax, vm.Picks.Count);
        Assert.All(vm.Picks, p => Assert.Equal(Paperbunkr.Data.Metadata.PickGroup.Wildcard, p.Pick.Group));
        Assert.True(vm.Picks[0].IsOpen);
        Assert.Single(vm.Picks, p => p.IsOpen);
        Assert.Equal(1, vm.Picks.Count(p => p.IsGroupStart));

        vm.SelectedPickIndex = 2;
        Assert.True(vm.Picks[2].IsOpen);
        Assert.Single(vm.Picks, p => p.IsOpen);
        Assert.Equal("3 / 3", vm.PickPosition);
    }

    [Fact]
    public void ActivatingAClosedPick_OpensIt_AndActivatingTheOpenOne_Reads()
    {
        for (int i = 0; i < 3; i++)
        {
            SeedSeries($"Series {i}", ("1", null, null));
        }

        int? read = null;
        var vm = Make(reader: id => read = id);

        vm.ActivatePickCommand.Execute(vm.Picks[2]);
        Assert.Equal(2, vm.SelectedPickIndex);
        Assert.Null(read);

        vm.ActivatePickCommand.Execute(vm.Picks[2]);
        Assert.Equal(vm.Picks[2].IssueId, read);

        vm.ReadPickCommand.Execute(vm.Picks[0]);
        Assert.Equal(vm.Picks[0].IssueId, read);
    }

    [Fact]
    public void NextAndPrevious_WrapAround()
    {
        for (int i = 0; i < 3; i++)
        {
            SeedSeries($"Series {i}", ("1", null, null));
        }

        var vm = Make();

        vm.PreviousPickCommand.Execute(null);
        Assert.Equal(2, vm.SelectedPickIndex);
        vm.NextPickCommand.Execute(null);
        Assert.Equal(0, vm.SelectedPickIndex);
        Assert.Same(vm.Picks[0], vm.SelectedPick);
    }

    [Fact]
    public void SkipPick_PutsItBackUntilTomorrow_SwapsInASpare_AndUndoRestoresIt()
    {
        for (int i = 0; i < 6; i++)
        {
            SeedSeries($"Series {i}", ("1", null, null));
        }

        var toasts = new FakeToastHost();
        var store = new MemoryHomePickSkipStore();
        var now = new DateTime(2026, 12, 12, 10, 0, 0);
        var vm = Make(toasts, () => now, store: store);
        var skipped = vm.Picks[0];
        int before = vm.Picks.Count;

        vm.SkipPickCommand.Execute(skipped);

        Assert.DoesNotContain(skipped, vm.Picks);
        Assert.Equal(before, vm.Picks.Count);
        Assert.Contains(skipped.SeriesId, store.SkippedSeriesIds(DateOnly.FromDateTime(now)));
        var toast = Assert.Single(toasts.Shown);
        Assert.Equal("Put back until tomorrow", toast.Title);

        Assert.Single(toast.Actions!).Command.Execute(null);

        Assert.Contains(skipped, vm.Picks);
        Assert.Equal(0, vm.Picks.IndexOf(skipped));
        Assert.Empty(store.SkippedSeriesIds(DateOnly.FromDateTime(now)));
        Assert.Equal(before, vm.Picks.Count);
    }

    [Fact]
    public void SkippingEveryPick_ShowsTheFinishedState_AndPackAnotherBringsMoreBooks()
    {
        for (int i = 0; i < 12; i++)
        {
            SeedSeries($"Series {i}", ("1", null, null));
        }

        var vm = Make();
        var firstSet = vm.Picks.Select(p => p.SeriesId).ToHashSet();
        while (vm.Picks.Count > 0)
        {
            vm.SkipPickCommand.Execute(null);
        }

        Assert.True(vm.IsPicksFinished);
        Assert.False(vm.IsAllCaughtUp);

        vm.PackAnotherCommand.Execute(null);

        Assert.True(vm.HasPicks);
        Assert.False(vm.IsPicksFinished);
        Assert.DoesNotContain(vm.Picks, p => firstSet.Contains(p.SeriesId));
    }

    [Fact]
    public void NotInterestedPick_HidesTheSeriesFromRecommendations_AndUndoBringsItBack()
    {
        int source = SeedSeries("Source", ("1", 100, DateTime.UtcNow));
        int target = SeedSeries("Target", ("1", null, null));
        Relate(source, target);
        var toasts = new FakeToastHost();
        var vm = Make(toasts);
        var pick = vm.Picks.Single(p => p.SeriesId == target);
        Assert.Equal(Paperbunkr.Data.Metadata.PickGroup.Try, pick.Pick.Group);
        Assert.Equal("Because you read Source", pick.Reason);

        vm.NotInterestedPickCommand.Execute(pick);
        TestDispatcher.Drain();

        Assert.DoesNotContain(vm.Picks, p => p.SeriesId == target);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Contains(target, Paperbunkr.Data.Metadata.DismissedRecommendations.GetIds(context));
        }

        Assert.Single(toasts.Shown.Single().Actions!).Command.Execute(null);
        TestDispatcher.Drain();

        Assert.Contains(vm.Picks, p => p.SeriesId == target);
    }

    [Fact]
    public void BecauseYouRead_OffersOneSeedAtATime_WithASwitcher()
    {
        int a = SeedSeries("Seed A", ("1", null, DateTime.UtcNow));
        int b = SeedSeries("Seed B", ("1", null, DateTime.UtcNow.AddMinutes(-5)));
        Relate(a, SeedSeries("Target A", ("1", null, null)));
        Relate(b, SeedSeries("Target B", ("1", null, null)));

        var vm = Make();

        Assert.Equal(2, vm.BecauseSeeds.Count);
        Assert.Equal("Seed A", vm.SelectedBecauseRow!.SeedSeriesName);
        Assert.True(vm.BecauseSeeds[0].IsSelected);

        vm.SelectBecauseSeedCommand.Execute(vm.BecauseSeeds[1]);

        Assert.Equal("Seed B", vm.SelectedBecauseRow!.SeedSeriesName);
        Assert.False(vm.BecauseSeeds[0].IsSelected);
        Assert.True(vm.BecauseSeeds[1].IsSelected);
    }

    [Fact]
    public void OptionalSections_StartOff_AndSwitchOnThroughTheLayout()
    {
        SeedSeries("Almost", ("1", 100, DateTime.UtcNow.AddDays(-2)), ("2", null, null));
        var vm = Make();

        Assert.DoesNotContain(vm.Sections, s => s.Key is HomeSectionKey.NeedsAttention or HomeSectionKey.ContinueReading or HomeSectionKey.UpNext);
        Assert.False(vm.HasNeedsAttention);

        Settings(s => s.HomeHiddenSections = HomeSectionKey.NoneHidden);
        vm.LoadFromDatabase();

        Assert.Contains(vm.Sections, s => s.Key == HomeSectionKey.NeedsAttention);
        Assert.Contains(vm.Sections, s => s.Key == HomeSectionKey.UpNext || s.Key == HomeSectionKey.ContinueReading);
    }

    [Fact]
    public void Subline_CountsWhatArrivedSinceMondayAndWhatIsOutThisWeek()
    {
        Assert.Equal("Add some books to get started", Make().Subline);
        Assert.Equal("Welcome", Make().Greeting);

        using (var context = PaperbunkrDb.CreateContext())
        {
            var series = new Series { Name = "Fresh" };
            context.Series.Add(series);
            context.SaveChanges();
            context.Issues.Add(new Issue { SeriesId = series.Id, AddedTime = DateTime.UtcNow });
            context.Issues.Add(new Issue { SeriesId = series.Id, AddedTime = DateTime.UtcNow });
            context.SaveChanges();
        }

        var vm = Make();

        Assert.Equal("2 new since Monday", vm.Subline);
        Assert.False(vm.IsLibraryEmpty);
    }

    [Fact]
    public void PullListSection_ExplainsItself_WhenNothingIsSetUp_AndWhenTheWeekIsQuiet()
    {
        var vm = Make(now: () => new DateTime(2026, 12, 2, 9, 0, 0));
        Assert.True(vm.ShowPullListSetUp);
        Assert.False(vm.ShowPullListQuiet);

        using (var context = PaperbunkrDb.CreateContext())
        {
            Paperbunkr.Data.Acquisition.WantedService.TrackVolume(context, new Paperbunkr.Data.ComicVine.ComicVineVolume(10, "Spawn", "Image", 1992, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
        }

        vm.LoadFromDatabase();

        Assert.False(vm.ShowPullListSetUp);
        Assert.True(vm.ShowPullListQuiet);
    }

    [Fact]
    public void Arrivals_FlagNewOnlyWhatArrivedInTheLastTwoDays()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var fresh = new Series { Name = "Fresh" };
            var stale = new Series { Name = "Stale" };
            context.Series.AddRange(fresh, stale);
            context.SaveChanges();
            context.Issues.Add(new Issue { SeriesId = fresh.Id, AddedTime = DateTime.UtcNow.AddHours(-6) });
            context.Issues.Add(new Issue { SeriesId = stale.Id, AddedTime = DateTime.UtcNow.AddDays(-10) });
            context.SaveChanges();
        }

        var vm = Make();

        var tiles = vm.ArrivalDays.SelectMany(d => d.Tiles).ToList();
        Assert.True(tiles.Single(t => t.Title == "Fresh").IsNew);
        Assert.False(tiles.Single(t => t.Title == "Stale").IsNew);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void CollectionCard_UsesACollage_WhenItHasEnoughCovers(int members, bool collage)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var ids = Enumerable.Range(0, members).Select(i => SeedSeries($"Member {i}", ("1", null, null))).ToArray();
            var collection = CollectionService.Create(context, "Shelf");
            CollectionService.AddItems(context, collection.Id, seriesIds: ids);
        }

        var vm = Make();

        var card = vm.Collections.Single();
        Assert.Equal(collage, card.HasMosaic);
        if (collage)
        {
            Assert.Equal(4, card.MosaicCovers!.Count);
        }
    }
}
