using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class HomeScreenViewModelTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public HomeScreenViewModelTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_home_vm_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;

        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        context.GetOrCreateAppSettings().HomeHiddenSections = Paperbunkr.App.Models.HomeSectionKey.NoneHidden;
        context.SaveChanges();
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

    private static (int SeriesId, int IssueId) SeedSeriesWithIssue(string seriesName, int? lastPageRead = null,
        int? pageCount = 100, DateTime? addedTime = null, DateTime? openedTime = null)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = seriesName };
        context.Series.Add(series);
        context.SaveChanges();

        var issue = new Issue
        {
            SeriesId = series.Id,
            LastPageRead = lastPageRead,
            PageCount = pageCount,
            AddedTime = addedTime,
            OpenedTime = openedTime,
        };
        context.Issues.Add(issue);
        context.SaveChanges();

        return (series.Id, issue.Id);
    }

    [Fact]
    public void Construct_PopulatesContinueReading_WithSeriesCardAndCorrectResumeIssue()
    {
        var (_, issueId) = SeedSeriesWithIssue("In Progress", lastPageRead: 30, pageCount: 100, openedTime: DateTime.UtcNow);

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        var card = Assert.Single(vm.ContinueReading);
        Assert.Equal("In Progress", card.Comic!.Series.Name);
        Assert.Equal(issueId, card.ResumeIssueId);
        Assert.True(vm.HasContinueReading);
    }

    [Fact]
    public void Construct_PopulatesContinueReading_WithResumeProgressFractionFromReadPercentage()
    {
        SeedSeriesWithIssue("In Progress", lastPageRead: 30, pageCount: 100, openedTime: DateTime.UtcNow);

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        Assert.Equal(0.31, vm.ContinueReading[0].ResumeProgressFraction, precision: 5);
    }

    [Fact]
    public void OpenContinueReadingCommand_InvokesGoReaderForIssue_WithTheResumeIssueId()
    {
        var (_, issueId) = SeedSeriesWithIssue("In Progress", lastPageRead: 30, pageCount: 100, openedTime: DateTime.UtcNow);
        int? readerIssueId = null;
        var vm = new HomeScreenViewModel(_ => { }, id => readerIssueId = id, _ => { }, (_, _) => { }, (_, _) => { });

        vm.OpenContinueReadingCommand.Execute(vm.ContinueReading[0].ResumeIssueId);

        Assert.Equal(issueId, readerIssueId);
    }

    [Fact]
    public void Construct_PopulatesArrivals_GroupedByDay_NewestFirst()
    {
        SeedSeriesWithIssue("Older", addedTime: DateTime.UtcNow.AddDays(-3));
        SeedSeriesWithIssue("Newer", addedTime: DateTime.UtcNow.AddHours(-1));

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: new MemoryHomePickSkipStore());

        Assert.True(vm.HasArrivals);
        Assert.Equal(new[] { "Newer", "Older" }, vm.ArrivalDays.SelectMany(d => d.Tiles).Select(t => t.Title));
        Assert.Contains("2 comics", vm.ArrivalsSubline);
    }

    [Fact]
    public void OpenArrivalCommand_InvokesGoDetailForSeries_WithTheTilesSeriesId()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Some Series", addedTime: DateTime.UtcNow);
        int? navigatedSeriesId = null;
        var vm = new HomeScreenViewModel(id => navigatedSeriesId = id, _ => { }, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: new MemoryHomePickSkipStore());

        vm.OpenArrivalCommand.Execute(vm.ArrivalDays[0].Tiles[0]);

        Assert.Equal(seriesId, navigatedSeriesId);
    }

    [Fact]
    public void Construct_PopulatesCollections_ExcludingEmptyOnes()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Some Series");
        using (var context = PaperbunkrDb.CreateContext())
        {
            var populated = Paperbunkr.Data.Collections.CollectionService.Create(context, "Favorites");
            Paperbunkr.Data.Collections.CollectionService.AddItems(context, populated.Id, seriesIds: new[] { seriesId });
            Paperbunkr.Data.Collections.CollectionService.Create(context, "Empty One");
        }

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        var card = Assert.Single(vm.Collections);
        Assert.Equal("Favorites", card.Name);
        Assert.Equal(1, card.Count);
        Assert.True(vm.HasCollections);
    }

    [Fact]
    public void OpenCollectionCommand_InvokesGoLibraryWithCollection_WithTheCardsCollectionId()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Some Series");
        int collectionId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var collection = Paperbunkr.Data.Collections.CollectionService.Create(context, "Favorites");
            Paperbunkr.Data.Collections.CollectionService.AddItems(context, collection.Id, seriesIds: new[] { seriesId });
            collectionId = collection.Id;
        }
        int? navigatedCollectionId = null;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { },
            goLibraryWithCollection: id => navigatedCollectionId = id);

        vm.OpenCollectionCommand.Execute(vm.Collections[0]);

        Assert.Equal(collectionId, navigatedCollectionId);
    }

    [Fact]
    public void Construct_PopulatesBecauseYouRead_FromARelatedSeriesTheUserRecentlyOpened()
    {
        var (sourceId, _) = SeedSeriesWithIssue("Source Series", openedTime: DateTime.UtcNow);
        var (targetId, _) = SeedSeriesWithIssue("Target Series");

        using (var context = PaperbunkrDb.CreateContext())
        {
            var relation = new MediaRelation { SourceSeriesId = sourceId, TargetSeriesId = targetId, RelationType = RelationType.Sequel };
            relation.Evidence.Add(new RelationEvidence { MediaRelation = relation, Provider = RelationEvidenceProvider.User, Confidence = 1.0m });
            context.MediaRelations.Add(relation);
            context.SaveChanges();
        }

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        Assert.True(vm.HasBecauseYouRead);
        var row = Assert.Single(vm.BecauseYouRead);
        Assert.Equal("Source Series", row.SeedSeriesName);
        var card = Assert.Single(row.Cards);
        Assert.Equal("Target Series", card.Name);
    }

    [Fact]
    public void Construct_NoData_AllModulesEmpty()
    {
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        Assert.False(vm.HasContinueReading);
        Assert.False(vm.HasArrivals);
        Assert.False(vm.HasCollections);
        Assert.False(vm.HasBecauseYouRead);
        Assert.False(vm.HasPicks);
        Assert.False(vm.HasReadingListSpotlight);
    }

    [Fact]
    public void Construct_PopulatesPicks_WhenAnUnreadIssueExists()
    {
        SeedSeriesWithIssue("Untouched Series");

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: new MemoryHomePickSkipStore());

        Assert.NotEmpty(vm.Picks);
        Assert.NotNull(vm.SelectedPick);
        Assert.True(vm.HasPicks);
        Assert.True(vm.Picks[0].IsOpen);
        Assert.True(vm.Picks[0].IsGroupStart);
    }

    [Fact]
    public void ReadPickCommand_InvokesGoReaderForIssue_WithTheSelectedPicksIssueId()
    {
        SeedSeriesWithIssue("Untouched Series");
        int? readerIssueId = null;
        var vm = new HomeScreenViewModel(_ => { }, id => readerIssueId = id, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: new MemoryHomePickSkipStore());

        vm.ReadPickCommand.Execute(null);

        Assert.NotNull(vm.SelectedPick);
        Assert.Equal(vm.SelectedPick!.IssueId, readerIssueId);
    }

    [Fact]
    public void SelectPickCommand_OpensTheClickedPick_WithoutReading()
    {
        SeedSeriesWithIssue("Series");
        using (var context = PaperbunkrDb.CreateContext())
        {
            for (int i = 0; i < 4; i++)
            {
                var series = new Series { Name = $"Series {i}" };
                context.Series.Add(series);
                context.SaveChanges();
                var issue = new Issue { SeriesId = series.Id };
                issue.MergeFrom(IssueTagField.Genre, new[] { $"Genre{i}" });
                context.Issues.Add(issue);
            }
            context.SaveChanges();
        }
        int? readerIssueId = null;
        var vm = new HomeScreenViewModel(_ => { }, id => readerIssueId = id, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: new MemoryHomePickSkipStore());
        Assert.True(vm.Picks.Count > 1);

        var target = vm.Picks[^1];
        vm.SelectPickCommand.Execute(target);

        Assert.Same(target, vm.SelectedPick);
        Assert.True(target.IsOpen);
        Assert.Single(vm.Picks, p => p.IsOpen);
        Assert.Null(readerIssueId);
    }

    [Fact]
    public void SearchCommand_NavigatesToLibraryWithTheTypedQuery()
    {
        string? capturedQuery = null;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, q => capturedQuery = q, (_, _) => { }, (_, _) => { }) { SearchQuery = "  Batman  " };

        vm.SearchCommand.Execute(null);

        Assert.Equal("Batman", capturedQuery);
    }

    [Fact]
    public void SearchCommand_NoOps_WhenQueryIsBlank()
    {
        bool invoked = false;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => invoked = true, (_, _) => { }, (_, _) => { }) { SearchQuery = "   " };

        vm.SearchCommand.Execute(null);

        Assert.False(invoked);
    }

    [Fact]
    public void GoToLibraryCommand_NavigatesToLibraryWithNoQuery()
    {
        string? capturedQuery = null;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, q => capturedQuery = q, (_, _) => { }, (_, _) => { });

        vm.GoToLibraryCommand.Execute(null);

        Assert.Equal(string.Empty, capturedQuery);
    }

    [Fact]
    public void ReadPickCommand_NoOps_WhenThereAreNoPicks()
    {
        SeedSeriesWithIssue("Finished Series", lastPageRead: 100, pageCount: 100);
        int? readerIssueId = null;
        var vm = new HomeScreenViewModel(_ => { }, id => readerIssueId = id, _ => { }, (_, _) => { }, (_, _) => { }, skipStore: new MemoryHomePickSkipStore());

        var exception = Record.Exception(() => vm.ReadPickCommand.Execute(null));

        Assert.Null(exception);
        Assert.Null(readerIssueId);
    }

    [Fact]
    public void Construct_PopulatesReadingListSpotlight_WhenAnUnreadListExists()
    {
        var (_, issueId) = SeedSeriesWithIssue("List Series");
        using (var context = PaperbunkrDb.CreateContext())
        {
            var list = new ReadingList { Name = "My List" };
            list.Items.Add(new ReadingListItem { IssueId = issueId, SortOrder = 0 });
            context.ReadingLists.Add(list);
            context.SaveChanges();
        }

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        Assert.NotNull(vm.ReadingListSpotlight);
        Assert.Equal("My List", vm.ReadingListSpotlight!.Name);
        Assert.True(vm.HasReadingListSpotlight);
    }

    [Fact]
    public void OpenReadingListSpotlightCommand_InvokesGoReaderForIssueInReadingList_WithTheFirstUnreadItemAndListId()
    {
        var (_, issueId) = SeedSeriesWithIssue("List Series");
        int listId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var list = new ReadingList { Name = "My List" };
            list.Items.Add(new ReadingListItem { IssueId = issueId, SortOrder = 0 });
            context.ReadingLists.Add(list);
            context.SaveChanges();
            listId = list.Id;
        }
        int? readerIssueId = null;
        int? readerListId = null;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (issue, list) => { readerIssueId = issue; readerListId = list; }, (_, _) => { });

        vm.OpenReadingListSpotlightCommand.Execute(null);

        Assert.Equal(issueId, readerIssueId);
        Assert.Equal(listId, readerListId);
    }

    [Fact]
    public void LoadFromDatabase_ReReadsCurrentState()
    {
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });
        Assert.False(vm.HasArrivals);

        SeedSeriesWithIssue("Added After Construct", addedTime: DateTime.UtcNow);
        vm.LoadFromDatabase();

        Assert.True(vm.HasArrivals);
    }

    [Fact]
    public async Task LoadFromDatabaseAsync_ShowsTheSkeletonUntilTheFirstSnapshotLands()
    {
        SeedSeriesWithIssue("Something", addedTime: DateTime.UtcNow);
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { }, loadOnConstruction: false,
            skipStore: new MemoryHomePickSkipStore());
        Assert.False(vm.IsLoading);

        var load = vm.LoadFromDatabaseAsync();
        Assert.True(vm.IsLoading);
        await load;

        Assert.False(vm.IsLoading);
        Assert.NotEmpty(vm.Sections);
    }

    [Fact]
    public async Task LoadFromDatabaseAsync_PopulatesTheSameModulesAsTheSyncLoad()
    {
        SeedSeriesWithIssue("Async Recently Added", addedTime: DateTime.UtcNow);
        SeedSeriesWithIssue("Async In Progress", lastPageRead: 20, pageCount: 100, openedTime: DateTime.UtcNow);

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { },
            loadOnConstruction: false);
        Assert.False(vm.HasArrivals);

        await vm.LoadFromDatabaseAsync();

        Assert.True(vm.HasArrivals);
        Assert.Contains(vm.ArrivalDays.SelectMany(d => d.Tiles), t => t.Title == "Async Recently Added");
        Assert.Single(vm.ContinueReading);
    }

    private static int SeedBook(string title, DateTime? lastOpened = null, int lastChapter = 0,
        bool finished = false, int chapterCount = 10, Paperbunkr.Data.Entities.BookFormat format = Paperbunkr.Data.Entities.BookFormat.Epub)
    {
        using var context = PaperbunkrDb.CreateContext();
        var book = new Paperbunkr.Data.Entities.Book
        {
            Title = title,
            Format = format,
            FilePath = $@"C:\books\{title}.epub",
            AddedTime = DateTime.UtcNow,
            LastOpenedTime = lastOpened,
            LastChapterIndex = lastChapter,
            Finished = finished,
            ChapterCount = chapterCount,
        };
        context.Books.Add(book);
        context.SaveChanges();
        return book.Id;
    }

    [Fact]
    public void ContinueReading_MergesStartedBooksWithComics_NewestFirst()
    {
        SeedBook("Old Progress", lastOpened: new DateTime(2024, 1, 1), lastChapter: 3);
        SeedSeriesWithIssue("Comic In Progress", lastPageRead: 20, pageCount: 100, openedTime: new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc));
        SeedBook("New Progress", lastOpened: new DateTime(2024, 6, 1), lastChapter: 2);
        SeedBook("Finished One", lastOpened: new DateTime(2024, 5, 1), lastChapter: 9, finished: true);
        SeedBook("Never Opened");

        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (_, _) => { });

        Assert.Equal(new[] { "New Progress", "Comic In Progress", "Old Progress" }, vm.ContinueReading.Select(c => c.Title));
        Assert.True(vm.ContinueReading[0].IsBook);
        Assert.False(vm.ContinueReading[1].IsBook);
    }

    [Fact]
    public void OpenResumeCommand_ForABook_InvokesTheBookReader_WithIdAndFormat()
    {
        int id = SeedBook("PDF Novel", lastOpened: DateTime.UtcNow, lastChapter: 1,
            format: Paperbunkr.Data.Entities.BookFormat.Pdf);
        (int Id, Paperbunkr.Data.Entities.BookFormat Format)? captured = null;
        var vm = new HomeScreenViewModel(_ => { }, _ => { }, _ => { }, (_, _) => { }, (bookId, fmt) => captured = (bookId, fmt));

        vm.OpenResumeCommand.Execute(vm.ContinueReading.Single());

        Assert.Equal((id, Paperbunkr.Data.Entities.BookFormat.Pdf), captured);
    }
}
