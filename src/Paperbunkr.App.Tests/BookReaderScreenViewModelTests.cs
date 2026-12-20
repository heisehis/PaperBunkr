using Avalonia;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class BookReaderScreenViewModelTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;
    private readonly string _epubPath;

    public BookReaderScreenViewModelTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Database.EnsureCreated();

        _epubPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_test_{Guid.NewGuid():N}.epub");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        PaperbunkrDbContext.DatabasePathOverride = null;
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
            if (File.Exists(_epubPath)) File.Delete(_epubPath);
        }
        catch (IOException)
        {
        }
    }

    private int AddBook(bool firstChapterEmpty, bool firstChapterCoverImageOnly = false, bool withParts = false)
    {
        EpubFixture.Create(_epubPath, firstChapterEmpty: firstChapterEmpty, firstChapterCoverImageOnly: firstChapterCoverImageOnly, withParts: withParts);
        using var context = new PaperbunkrDbContext(_dbOptions);
        var book = new Book { Title = "Test", FilePath = _epubPath, Format = BookFormat.Epub, AddedTime = DateTime.UtcNow };
        context.Books.Add(book);
        context.SaveChanges();
        return book.Id;
    }

    private BookReaderScreenViewModel CreateViewModel(int bookId)
    {
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        var vm = new BookReaderScreenViewModel(() => { });
        vm.LoadBook(bookId);
        vm.UpdateViewportSize(new Size(700, 800));
        return vm;
    }

    [Fact]
    public void LoadBook_NormalFirstChapter_ShowsItsHtml()
    {
        int bookId = AddBook(firstChapterEmpty: false);

        var vm = CreateViewModel(bookId);

        Assert.False(string.IsNullOrWhiteSpace(vm.CurrentChapterHtml));
        Assert.Equal("The Beginning", vm.ChapterTitle);
    }

    [Fact]
    public void LoadBook_EmptyFirstChapter_SkipsToFirstChapterWithContent()
    {
        int bookId = AddBook(firstChapterEmpty: true);

        var vm = CreateViewModel(bookId);

        Assert.False(string.IsNullOrWhiteSpace(vm.CurrentChapterHtml));
        Assert.Equal("The End", vm.ChapterTitle);
    }

    [Fact]
    public void LoadBook_CoverChapterHasResolvedImage_DoesNotSkipIt()
    {
        int bookId = AddBook(firstChapterEmpty: false, firstChapterCoverImageOnly: true);

        var vm = CreateViewModel(bookId);

        Assert.Equal("The Beginning", vm.ChapterTitle);
        Assert.Contains("data:image", vm.CurrentChapterHtml);
    }

    [Fact]
    public void RecomputeCurrentPage_OnLoad_SetsReadingPositionAnnouncementToChapterTitle()
    {
        int bookId = AddBook(firstChapterEmpty: false);

        var vm = CreateViewModel(bookId);

        Assert.Equal("The Beginning", vm.ReadingPositionAnnouncement);
    }

    [Fact]
    public void GoToChapter_UpdatesReadingPositionAnnouncement()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.GoToChapterCommand.Execute(vm.TableOfContents[1]);

        Assert.Equal("The End", vm.ReadingPositionAnnouncement);
    }

    [Fact]
    public void AnnounceReadingPositionCommand_BuildsChapterOfTotalString()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.AnnounceReadingPositionCommand.Execute(null);
        Assert.Equal("Chapter 1 of 2: The Beginning", vm.ReadingPositionAnnouncement);

        vm.GoToChapterCommand.Execute(vm.TableOfContents[1]);
        vm.AnnounceReadingPositionCommand.Execute(null);
        Assert.Equal("Chapter 2 of 2: The End", vm.ReadingPositionAnnouncement);
    }

    [Fact]
    public void LoadBook_WithStartPosition_OpensThereInsteadOfResuming()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var book = context.Books.Single(b => b.Id == bookId);
            book.LastChapterIndex = 0;
            context.SaveChanges();
        }

        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        var vm = new BookReaderScreenViewModel(() => { });
        vm.LoadBook(bookId, new Paperbunkr.App.Models.BookPosition(1));
        vm.UpdateViewportSize(new Size(700, 800));

        Assert.Equal("The End", vm.ChapterTitle);
    }

    [Fact]
    public void LoadBook_WithOutOfRangeStartChapter_ClampsWithoutThrowing()
    {
        int bookId = AddBook(firstChapterEmpty: false);

        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        var vm = new BookReaderScreenViewModel(() => { });
        vm.LoadBook(bookId, new Paperbunkr.App.Models.BookPosition(99));
        vm.UpdateViewportSize(new Size(700, 800));

        Assert.Equal("The End", vm.ChapterTitle);
    }

    [Fact]
    public void LoadBook_NoStartPosition_StillResumesFromSavedChapter()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var book = context.Books.Single(b => b.Id == bookId);
            book.LastChapterIndex = 1;
            context.SaveChanges();
        }

        var vm = CreateViewModel(bookId);

        Assert.Equal("The End", vm.ChapterTitle);
    }

    [Fact]
    public void GoToChapter_TableOfContents_MarksSelectedChapterActive()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.GoToChapterCommand.Execute(vm.TableOfContents[1]);

        Assert.True(vm.TableOfContents[1].IsActive);
        Assert.False(vm.TableOfContents[0].IsActive);
        Assert.Equal("The End", vm.ChapterTitle);
    }

    [Fact]
    public void GoToChapter_PersistsPosition_SoReopeningTheBookResumesThere()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.GoToChapterCommand.Execute(vm.TableOfContents[1]);

        var reopened = CreateViewModel(bookId);
        Assert.Equal("The End", reopened.ChapterTitle);
    }

    [Fact]
    public void LoadBook_NeverOpened_StartsAtTheBeginningNotAnArbitraryOffset()
    {
        int bookId = AddBook(firstChapterEmpty: false);

        var vm = CreateViewModel(bookId);

        Assert.Equal("The Beginning", vm.ChapterTitle);
    }

    [Fact]
    public void ToggleBookmark_AddsThenRemoves_ReflectedInBookmarksListAndFlag()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.ToggleBookmarkCommand.Execute(null);

        Assert.True(vm.IsCurrentPositionBookmarked);
        Assert.Single(vm.Bookmarks);
        Assert.Equal("The Beginning", vm.Bookmarks[0].ChapterTitle);
        Assert.NotEmpty(vm.Bookmarks[0].Excerpt);

        vm.ToggleBookmarkCommand.Execute(null);

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.False(vm.IsCurrentPositionBookmarked);
        Assert.Empty(vm.Bookmarks);
    }

    [Fact]
    public void Bookmark_SurvivesReopeningTheBook()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);
        vm.ToggleBookmarkCommand.Execute(null);

        var reopened = CreateViewModel(bookId);

        Assert.Single(reopened.Bookmarks);
    }

    [Fact]
    public void GoToBookmark_NavigatesToItsChapterAndClosesTheDrawer()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);
        vm.GoToChapterCommand.Execute(vm.TableOfContents[1]);
        vm.ToggleBookmarkCommand.Execute(null);
        vm.GoToChapterCommand.Execute(vm.TableOfContents[0]);
        vm.OpenBookmarksCommand.Execute(null);

        vm.GoToBookmarkCommand.Execute(vm.Bookmarks[0]);

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Equal("The End", vm.ChapterTitle);
        Assert.False(vm.IsBookmarksOpen);
    }

    [Fact]
    public void DeleteBookmark_RemovesItAndClearsTheFlagIfAtThatPosition()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);
        vm.ToggleBookmarkCommand.Execute(null);
        var bookmark = vm.Bookmarks[0];

        vm.DeleteBookmarkCommand.Execute(bookmark);

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(vm.Bookmarks);
        Assert.False(vm.IsCurrentPositionBookmarked);
    }

    [Fact]
    public void Search_FindsMatchInAnotherChapter_AndCanNavigateToIt()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.SearchQuery = "quietly";

        Assert.Single(vm.SearchResults);
        Assert.Equal("The End", vm.SearchResults[0].ChapterTitle);
        Assert.False(vm.HasNoSearchResults);

        string? expectedBlock = vm.SearchResults[0].BlockId;
        Assert.NotNull(expectedBlock);
        string? restored = null;
        vm.PositionRestoreRequested += id => restored = id;

        vm.GoToSearchResultCommand.Execute(vm.SearchResults[0]);

        Assert.Equal("The End", vm.ChapterTitle);
        Assert.False(vm.IsSearchOpen);
        Assert.Equal(expectedBlock, restored);
    }

    [Fact]
    public void FindSearchBlock_PicksTheBlockHoldingTheMatch_InDocumentOrder()
    {
        var blocks = new List<(string Id, string Text)>
        {
            ("pb-p1", "Chapter One"),
            ("pb-p2", "The cat sat on the mat."),
            ("pb-p3", "Later, the cat sat on the mat again."),
        };

        Assert.Equal(1, BookReaderScreenViewModel.FindSearchBlock(blocks, "The cat sat on the mat.", 4, 3, -1));
        Assert.Equal(2, BookReaderScreenViewModel.FindSearchBlock(blocks, "Later, the cat sat on the mat again.", 11, 3, 1));
        Assert.Equal(-1, BookReaderScreenViewModel.FindSearchBlock(blocks, "A dog barked.", 2, 3, -1));
    }

    [Fact]
    public void Search_NoMatches_SetsEmptyStateFlag()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.SearchQuery = "xyzzy";

        Assert.Empty(vm.SearchResults);
        Assert.True(vm.HasNoSearchResults);
    }

    [Fact]
    public void Search_ShortQuery_DoesNotSearchOrShowEmptyState()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.SearchQuery = "a";

        Assert.Empty(vm.SearchResults);
        Assert.False(vm.HasNoSearchResults);
    }

    private Book ReadBook(int id)
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        return context.Books.Single(b => b.Id == id);
    }

    [Fact]
    public void LoadBook_PopulatesChapterCount_FromTheSource()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        CreateViewModel(bookId);

        Assert.Equal(2, ReadBook(bookId).ChapterCount);
    }

    [Fact]
    public void LoadBook_ClearsFinished_WhenReopeningForReading()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.Books.Single(b => b.Id == bookId).Finished = true;
            context.SaveChanges();
        }

        CreateViewModel(bookId);

        Assert.False(ReadBook(bookId).Finished);
    }

    [Fact]
    public void NextPage_PastTheEndOfTheLastChapter_MarksFinished()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        for (int i = 0; i < 12; i++)
        {
            vm.NextPageCommand.Execute(null);
        }

        Assert.True(ReadBook(bookId).Finished);
        Assert.True(vm.IsFinishStageOpen);
        Assert.Equal(bookId, vm.FinishedBook?.BookId);
        vm.FinishRating = 4;
        Assert.Equal(4, ReadBook(bookId).Rating);
    }

    [Fact]
    public void ReaderToolsExpand_AndMarkFinished_ExposeApprovedActions()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.ToggleToolsCommand.Execute(null);
        Assert.True(vm.IsToolsExpanded);
        vm.MarkFinishedCommand.Execute(null);

        Assert.True(ReadBook(bookId).Finished);
        Assert.True(vm.IsFinishStageOpen);
        Assert.False(vm.IsToolsExpanded);
    }

    [Fact]
    public void Selection_KeepsFullTextForCopy_AndClearsOnCancel()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);
        string selected = new('a', 200);

        vm.OnWebViewSelectionCompleted("pb-p1", 0, selected.Length, selected, new Rect());
        Assert.Equal(selected, vm.SelectedText);
        vm.CancelHighlightPopupCommand.Execute(null);
        Assert.Equal(string.Empty, vm.SelectedText);
    }

    [Fact]
    public void ReloadAndClose_EndEachReadingSessionOnce()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        var recorder = new CountingRecorder();
        var vm = new BookReaderScreenViewModel(() => { }, recorder);

        vm.LoadBook(bookId);
        vm.LoadBook(bookId);
        vm.CloseCommand.Execute(null);
        vm.CloseCommand.Execute(null);

        Assert.Equal(2, recorder.SessionUpdates);
    }

    private sealed class CountingRecorder : IReadingEventRecorder
    {
        public int SessionUpdates { get; private set; }
        public event Action? ReadingEventRecorded { add { } remove { } }
        public void RecordOpened(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre) { }
        public void RecordFinished(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre, int? pagesRead) { }
        public void UpdateSessionPages(ReadingItemType itemType, int itemId, int pagesRead) => SessionUpdates++;
    }

    [Fact]
    public void LoadBook_WithNoOverride_SeedsSettingsFromGlobalAppSettingsDefaults()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var settings = context.GetOrCreateAppSettings();
            settings.BookReaderFontSize = 22;
            settings.BookReaderTheme = BookTheme.Sepia;
            context.SaveChanges();
        }

        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        Assert.Equal(22, vm.Settings.FontSize);
        Assert.Equal(BookTheme.Sepia, vm.Settings.Theme);
    }

    [Fact]
    public void CloseFontSheet_PersistsCurrentSettingsAsBookOverride()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.OpenFontSheetCommand.Execute(null);
        vm.Settings.FontSize = 24;
        vm.Settings.Theme = BookTheme.OledBlack;
        vm.CloseFontSheetCommand.Execute(null);

        var book = ReadBook(bookId);
        Assert.Equal(24, book.FontSizeOverride);
        Assert.Equal(BookTheme.OledBlack, book.ThemeOverride);
    }

    [Fact]
    public void LoadBook_WithAnOverride_TakesPriorityOverTheGlobalDefault()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().BookReaderFontSize = 17;
            var book = context.Books.Single(b => b.Id == bookId);
            book.FontSizeOverride = 20;
            context.SaveChanges();
        }

        var vm = CreateViewModel(bookId);

        Assert.Equal(20, vm.Settings.FontSize);
    }

    [Fact]
    public void SwitchingBooksInTheSameReader_DoesNotLeakOneBooksOverrideIntoAnother()
    {
        int firstBookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(firstBookId);
        vm.OpenFontSheetCommand.Execute(null);
        vm.Settings.FontSize = 26;
        vm.CloseFontSheetCommand.Execute(null);

        string secondEpubPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_test_{Guid.NewGuid():N}.epub");
        EpubFixture.Create(secondEpubPath);
        int secondBookId;
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var second = new Book { Title = "Second", FilePath = secondEpubPath, Format = BookFormat.Epub, AddedTime = DateTime.UtcNow };
            context.Books.Add(second);
            context.SaveChanges();
            secondBookId = second.Id;
        }

        try
        {
            vm.LoadBook(secondBookId);

            Assert.NotEqual(26, vm.Settings.FontSize);
            Assert.Null(ReadBook(secondBookId).FontSizeOverride);
            Assert.Equal(26, ReadBook(firstBookId).FontSizeOverride);
        }
        finally
        {
            File.Delete(secondEpubPath);
        }
    }

    [Fact]
    public void SwitchingBooksInTheSameReader_PopulatesTheSecondBooksHtml_NotStaleOrEmpty()
    {
        int firstBookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(firstBookId);

        string secondEpubPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_test_{Guid.NewGuid():N}.epub");
        EpubFixture.Create(secondEpubPath, title: "Second Book");
        int secondBookId;
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var second = new Book { Title = "Second Book", FilePath = secondEpubPath, Format = BookFormat.Epub, AddedTime = DateTime.UtcNow };
            context.Books.Add(second);
            context.SaveChanges();
            secondBookId = second.Id;
        }

        try
        {
            vm.LoadBook(secondBookId);

            Assert.Equal("The Beginning", vm.ChapterTitle);
            Assert.False(string.IsNullOrWhiteSpace(vm.CurrentChapterHtml));
        }
        finally
        {
            File.Delete(secondEpubPath);
        }
    }

    [Fact]
    public void AutoHideChromeToggle_WritesThroughToGlobalAppSettings_Immediately()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.AutoHideChromeToggle = false;

        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.False(context.GetOrCreateAppSettings().BookReaderAutoHideChrome);
    }

    [Fact]
    public void PickHighlightColor_AfterASelection_CreatesAPersistedHighlight()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        vm.OnWebViewSelectionCompleted("pb-p1", 0, 5, "Hello", new Avalonia.Rect(0, 0, 40, 20));
        vm.PickHighlightColorCommand.Execute(BookHighlightColor.Green);

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Single(vm.Highlights);
        Assert.Equal(BookHighlightColor.Green, vm.Highlights[0].Color);
        Assert.False(vm.IsHighlightPopupOpen);

        using var context = new PaperbunkrDbContext(_dbOptions);
        var entity = context.BookHighlights.Single();
        Assert.Equal("pb-p1", entity.BlockId);
        Assert.Equal(0, entity.StartOffset);
        Assert.Equal(5, entity.Length);
        Assert.Equal(BookHighlightColor.Green, entity.Color);
    }

    [Fact]
    public void DeleteHighlight_RemovesItFromCollectionAndDatabase()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);
        vm.OnWebViewSelectionCompleted("pb-p1", 0, 5, "Hello", new Avalonia.Rect());
        vm.PickHighlightColorCommand.Execute(BookHighlightColor.Yellow);
        var highlight = vm.Highlights[0];

        vm.DeleteHighlightCommand.Execute(highlight);

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(vm.Highlights);
        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Empty(context.BookHighlights);
    }

    [Fact]
    public void PickHighlightColor_WhileEditingAnExistingHighlight_UpdatesItInPlace()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);
        vm.OnWebViewSelectionCompleted("pb-p1", 0, 5, "Hello", new Avalonia.Rect());
        vm.PickHighlightColorCommand.Execute(BookHighlightColor.Yellow);
        var created = vm.Highlights[0];

        vm.OnWebViewHighlightTapped(created.Id, new Avalonia.Rect());
        Assert.True(vm.IsEditingExistingHighlight);

        vm.PickHighlightColorCommand.Execute(BookHighlightColor.Blue);

        Assert.Single(vm.Highlights);
        Assert.Equal(created.Id, vm.Highlights[0].Id);
        Assert.Equal(BookHighlightColor.Blue, vm.Highlights[0].Color);
    }

    [Fact]
    public void LoadBook_ReflectsPersistedHighlights_AfterReopening()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var firstVm = CreateViewModel(bookId);
        firstVm.OnWebViewSelectionCompleted("pb-p1", 0, 5, "Hello", new Avalonia.Rect());
        firstVm.PickHighlightColorCommand.Execute(BookHighlightColor.Pink);

        var reopened = CreateViewModel(bookId);

        var highlight = Assert.Single(reopened.Highlights);
        Assert.Equal("pb-p1", highlight.BlockId);
        Assert.Equal(0, highlight.StartOffset);
        Assert.Equal(5, highlight.Length);
        Assert.Equal(BookHighlightColor.Pink, highlight.Color);
    }

    [Fact]
    public void TocGroups_NoPartTitles_EachChapterIsItsOwnUngroupedEntry()
    {
        int bookId = AddBook(firstChapterEmpty: false);
        var vm = CreateViewModel(bookId);

        Assert.Equal(vm.TableOfContents.Count, vm.TocGroups.Count);
        Assert.All(vm.TocGroups, g =>
        {
            Assert.Null(g.PartTitle);
            Assert.Single(g.Chapters);
        });
    }

    [Fact]
    public void TocGroups_ChaptersUnderAPart_AreGroupedTogether()
    {
        int bookId = AddBook(firstChapterEmpty: false, withParts: true);
        var vm = CreateViewModel(bookId);

        Assert.Equal(2, vm.TocGroups.Count);
        Assert.Null(vm.TocGroups[0].PartTitle);
        Assert.Single(vm.TocGroups[0].Chapters);
        Assert.Equal("Part One", vm.TocGroups[1].PartTitle);
        Assert.Equal(2, vm.TocGroups[1].Chapters.Count);
    }

    [Fact]
    public void TocGroups_CollapsingAGroup_PersistsAcrossChapterNavigation()
    {
        int bookId = AddBook(firstChapterEmpty: false, withParts: true);
        var vm = CreateViewModel(bookId);
        var partGroup = vm.TocGroups.Single(g => g.PartTitle == "Part One");

        partGroup.ToggleExpandedCommand.Execute(null);
        Assert.False(partGroup.IsExpanded);

        vm.GoToChapterCommand.Execute(vm.TableOfContents[0]);

        var rebuiltPartGroup = vm.TocGroups.Single(g => g.PartTitle == "Part One");
        Assert.False(rebuiltPartGroup.IsExpanded);
        Assert.Equal(2, rebuiltPartGroup.Chapters.Count);
    }
}
