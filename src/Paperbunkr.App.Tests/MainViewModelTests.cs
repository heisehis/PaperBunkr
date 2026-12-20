using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using System.Linq;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
[Trait("Speed", "Slow")]
public class MainViewModelTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;
    private readonly CoverCacheTestRedirect _coverRedirect;

    public MainViewModelTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_mainvm_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;

        _coverRedirect = new CoverCacheTestRedirect();

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        _coverRedirect.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Escape_NoDialogActive_NoOps()
    {
        var vm = new MainViewModel();

        vm.EscapeCommand.Execute(null);

        Assert.True(vm.IsHome);
    }

    [Fact]
    public void Escape_MigrationOverlayOpen_ClosesIt()
    {
        var vm = new MainViewModel();
        vm.IsMigrationOverlayOpen = true;

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsMigrationOverlayOpen);
    }

    [Fact]
    public void Escape_IssuePropertiesOverlayOpen_ClosesOverlay_LeavingUnderlyingScreenAlone()
    {
        var vm = new MainViewModel();
        vm.IsIssuePropertiesOverlayOpen = true;

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsIssueProperties);
        Assert.True(vm.IsHome);
    }

    [Fact]
    public void Escape_BulkIssuePropertiesOverlayOpen_ClosesOverlay_LeavingUnderlyingScreenAlone()
    {
        var vm = new MainViewModel();
        vm.IsBulkIssuePropertiesOverlayOpen = true;

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsBulkIssueProperties);
        Assert.True(vm.IsHome);
    }

    [Fact]
    public void Escape_IssuePropertiesOverlayOpen_AfterOpeningFromDetail_ReloadsThatSeriesAndStaysOnDetail()
    {
        var (seriesId, issueId) = SeedSeriesWithIssue("Overlay Reload Series");
        var vm = new MainViewModel();
        vm.Detail.LoadSeries(seriesId);
        vm.CurrentScreen = "detail";

        vm.Detail.Tabs.EditIssuePropertiesCommand.Execute(new Paperbunkr.App.Models.IssueCardSample
        {
            Id = issueId,
            Title = "#1",
            CoverBrush = Avalonia.Media.Brushes.Gray,
        });
        Assert.True(vm.IsIssuePropertiesOverlayOpen);
        Assert.True(vm.IsDetail);

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsIssuePropertiesOverlayOpen);
        Assert.True(vm.IsDetail);
    }

    [Fact]
    public void GoLibrary_ReloadsFromDatabase_PickingUpDataAddedAfterConstruction()
    {
        var vm = new MainViewModel();
        Assert.Equal(0, vm.Library.AllSeriesCount);

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(options))
        {
            context.Series.Add(new Paperbunkr.Data.Entities.Series { Name = "Late-Arriving Series" });
            context.SaveChanges();
        }

        vm.GoLibraryCommand.Execute(null);

        Assert.Equal(1, vm.Library.AllSeriesCount);
    }

    [Fact]
    public void GoLibrary_WithDirtyIssueProperties_PromptsInsteadOfNavigating()
    {
        var vm = new MainViewModel();
        vm.IsIssuePropertiesOverlayOpen = true;
        vm.IssueProperties.Title = "Unsaved Edit";

        vm.GoLibraryCommand.Execute(null);

        Assert.True(vm.IsDiscardConfirmOpen);
        Assert.True(vm.IsIssueProperties);
        Assert.False(vm.IsLibrary);
    }

    [Fact]
    public void GoLibrary_WithCleanIssueProperties_NavigatesImmediately_NoPrompt()
    {
        var vm = new MainViewModel();
        vm.IsIssuePropertiesOverlayOpen = true;

        vm.GoLibraryCommand.Execute(null);

        Assert.False(vm.IsDiscardConfirmOpen);
        Assert.True(vm.IsLibrary);
    }

    [Fact]
    public void ConfirmDiscard_RunsThePendingNavigation()
    {
        var vm = new MainViewModel();
        vm.IsIssuePropertiesOverlayOpen = true;
        vm.IssueProperties.Title = "Unsaved Edit";
        vm.GoLibraryCommand.Execute(null);
        Assert.True(vm.IsDiscardConfirmOpen);

        vm.ConfirmDiscardCommand.Execute(null);

        Assert.False(vm.IsDiscardConfirmOpen);
        Assert.True(vm.IsLibrary);
    }

    [Fact]
    public void CancelDiscard_StaysPut_AndDropsThePendingNavigation()
    {
        var vm = new MainViewModel();
        vm.IsIssuePropertiesOverlayOpen = true;
        vm.IssueProperties.Title = "Unsaved Edit";
        vm.GoLibraryCommand.Execute(null);
        Assert.True(vm.IsDiscardConfirmOpen);

        vm.CancelDiscardCommand.Execute(null);

        Assert.False(vm.IsDiscardConfirmOpen);
        Assert.True(vm.IsIssueProperties);
        Assert.False(vm.IsLibrary);
    }

    [Fact]
    public void GoLibrary_WithDirtyBulkIssueProperties_PromptsInsteadOfNavigating()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        int issueId;
        using (var context = new PaperbunkrDbContext(options))
        {
            var series = new Paperbunkr.Data.Entities.Series { Name = "Test Series" };
            context.Series.Add(series);
            context.SaveChanges();
            var issue = new Paperbunkr.Data.Entities.Issue { SeriesId = series.Id, Number = "1", Publisher = "DC Comics" };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
        }

        var vm = new MainViewModel();
        vm.BulkIssueProperties.Load(new[] { issueId });
        vm.BulkIssueProperties.MainFields.Single(f => f.Label == "Publisher").Value = "Vertigo";
        vm.IsBulkIssuePropertiesOverlayOpen = true;

        vm.GoLibraryCommand.Execute(null);

        Assert.True(vm.IsDiscardConfirmOpen);
        Assert.True(vm.IsBulkIssueProperties);
    }

    private (int SeriesId, int IssueId) SeedSeriesWithIssue(string seriesName, string? filePath = null)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        var series = new Paperbunkr.Data.Entities.Series { Name = seriesName };
        context.Series.Add(series);
        context.SaveChanges();
        var issue = new Paperbunkr.Data.Entities.Issue { SeriesId = series.Id, Number = "1", FilePath = filePath };
        context.Issues.Add(issue);
        context.SaveChanges();
        return (series.Id, issue.Id);
    }

    [Fact]
    public void GoReaderForIssue_FromLibrary_BackReturnsToLibrary_NotDetail()
    {
        SeedSeriesWithIssue("Library Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        var row = Assert.Single(vm.Library.IssueList.Rows);

        vm.Library.IssueList.OpenIssueCommand.Execute(row);
        Assert.True(vm.IsReader);

        vm.Reader.GoBackCommand.Execute(null);

        Assert.True(vm.IsLibrary);
        Assert.False(vm.IsDetail);
    }

    [Fact]
    public void GoReaderForIssue_FromHome_BackReturnsToHome_NotDetail()
    {
        var (_, issueId) = SeedSeriesWithIssue("Home Series");
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(options))
        {
            var issue = context.Issues.Find(issueId)!;
            issue.LastPageRead = 3;
            issue.PageCount = 10;
            issue.OpenedTime = DateTime.UtcNow;
            context.SaveChanges();
        }

        var vm = new MainViewModel();
        vm.GoHomeCommand.Execute(null);
        vm.Home.LoadFromDatabase();
        var card = Assert.Single(vm.Home.ContinueReading);

        vm.Home.OpenContinueReadingCommand.Execute(card.ResumeIssueId);
        Assert.True(vm.IsReader);

        vm.Reader.GoBackCommand.Execute(null);

        Assert.True(vm.IsHome);
        Assert.False(vm.IsDetail);
    }

    [Fact]
    public void GoReaderForIssue_FromDetail_BackStillReturnsToDetail()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Detail Series");
        var vm = new MainViewModel();
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        Assert.True(vm.IsDetail);

        vm.Detail.ContinueCommand.Execute(null);
        Assert.True(vm.IsReader);

        vm.Reader.GoBackCommand.Execute(null);

        Assert.True(vm.IsDetail);
    }

    [Fact]
    public void Escape_OnADetailPage_LeavesItForThePreviousScreen()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Escape Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        Assert.True(vm.IsDetail);

        vm.EscapeCommand.Execute(null);

        Assert.True(vm.IsLibrary);
    }

    [Fact]
    public void Escape_OnADetailPageWithNowhereToGoBack_DoesNothing()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Escape Series Two");
        var vm = new MainViewModel();
        vm.Detail.LoadSeries(seriesId);
        vm.CurrentScreen = "detail";
        Assert.False(vm.CanNavigateBack);

        vm.EscapeCommand.Execute(null);

        Assert.True(vm.IsDetail);
    }

    [Fact]
    public void GoEvents_FromHome_IsForward_NotReversed()
    {
        var vm = new MainViewModel();
        Assert.True(vm.IsHome);

        vm.GoEventsCommand.Execute(null);

        Assert.True(vm.IsEvents);
        Assert.False(vm.IsTransitionReversed);
    }

    [Fact]
    public void GoHome_FromEvents_IsReversed()
    {
        var vm = new MainViewModel();
        vm.GoEventsCommand.Execute(null);
        Assert.True(vm.IsEvents);

        vm.GoHomeCommand.Execute(null);

        Assert.True(vm.IsHome);
        Assert.True(vm.IsTransitionReversed);
    }

    [Fact]
    public void GoReader_NotInRailOrder_LeavesIsTransitionReversedUnchanged()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Reader Order Series");
        var vm = new MainViewModel();
        vm.GoEventsCommand.Execute(null);
        vm.GoHomeCommand.Execute(null);
        Assert.True(vm.IsTransitionReversed);

        vm.Detail.LoadSeries(seriesId);
        vm.CurrentScreen = "detail";
        vm.Detail.ContinueCommand.Execute(null);

        Assert.True(vm.IsReader);
        Assert.True(vm.IsTransitionReversed);
    }

    [Theory]
    [InlineData("reader", true)]
    [InlineData("bookReader", true)]
    [InlineData("pdfReader", true)]
    [InlineData("library", false)]
    [InlineData("detail", false)]
    [InlineData("home", false)]
    public void IsInReader_TrueOnEveryReadingScreen_FalseElsewhere(string screen, bool expected)
    {
        var vm = new MainViewModel();

        vm.CurrentScreen = screen;

        Assert.Equal(expected, vm.IsInReader);
    }

    [Fact]
    public void ToggleNavRailPin_PersistsToAppSettings()
    {
        var vm = new MainViewModel();
        Assert.False(vm.NavRailPinned);

        vm.ToggleNavRailPinCommand.Execute(null);

        Assert.True(vm.NavRailPinned);
        Assert.True(vm.IsNavRailExpanded);

        using var context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options);
        Assert.True(context.GetOrCreateAppSettings().NavRailPinned);
    }

    private int SeedBook(string title)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        var book = new Paperbunkr.Data.Entities.Book { Title = title };
        context.Books.Add(book);
        context.SaveChanges();
        return book.Id;
    }

    private int SeedCollection(string name)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        var collection = new Paperbunkr.Data.Entities.Collection { Name = name };
        context.Collections.Add(collection);
        context.SaveChanges();
        return collection.Id;
    }

    [Fact]
    public void NavigateBack_InitialState_CanNotGoBack()
    {
        var vm = new MainViewModel();

        Assert.False(vm.CanNavigateBack);
        Assert.False(vm.CanNavigateForward);
    }

    [Fact]
    public void GoDetailForSeries_TwiceInARow_PushesTwoEntries_BackReturnsToFirst()
    {
        var (seriesA, _) = SeedSeriesWithIssue("Series A");
        var (seriesB, _) = SeedSeriesWithIssue("Series B");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);

        vm.Library.GoToSeriesCommand.Execute(seriesA);
        Assert.True(vm.CanNavigateBack);
        vm.Library.GoToSeriesCommand.Execute(seriesB);
        Assert.True(vm.CanNavigateBack);

        vm.NavigateBackCommand.Execute(null);

        Assert.True(vm.IsDetail);
        Assert.Equal("Series A", vm.Detail.HeaderTitle);
        Assert.True(vm.CanNavigateForward);
        Assert.True(vm.CanNavigateBack);
    }

    [Fact]
    public void NavigateBack_PastFirstDrillDownEntry_ReturnsToRootScreen()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Root Return Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        Assert.True(vm.IsDetail);

        vm.NavigateBackCommand.Execute(null);

        Assert.True(vm.IsLibrary);
        Assert.False(vm.CanNavigateBack);
        Assert.True(vm.CanNavigateForward);
    }

    [Fact]
    public void NavigateForward_AfterBack_ReturnsToTheSameEntry()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Forward Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        vm.NavigateBackCommand.Execute(null);
        Assert.True(vm.IsLibrary);

        vm.NavigateForwardCommand.Execute(null);

        Assert.True(vm.IsDetail);
        Assert.Equal("Forward Series", vm.Detail.HeaderTitle);
        Assert.False(vm.CanNavigateForward);
    }

    [Fact]
    public void LateralNavigation_ResetsHistory_EvenWithADrillDownChainInProgress()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Reset Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        Assert.True(vm.CanNavigateBack);

        vm.GoBooksCommand.Execute(null);

        Assert.False(vm.CanNavigateBack);
        Assert.False(vm.CanNavigateForward);
    }

    [Fact]
    public void BreadcrumbTrail_ReflectsPushedEntries()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Breadcrumb Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);

        vm.Library.GoToSeriesCommand.Execute(seriesId);

        Assert.Equal("Library", vm.RootScreenLabel);
        var entry = Assert.Single(vm.BreadcrumbTrail);
        Assert.Equal(seriesId, entry.EntityId);
        Assert.True(vm.ShowBreadcrumb);
    }

    [Fact]
    public void ShowBreadcrumb_IsFalse_OnLateralScreens()
    {
        var vm = new MainViewModel();

        Assert.False(vm.ShowBreadcrumb);

        vm.GoLibraryCommand.Execute(null);

        Assert.False(vm.ShowBreadcrumb);
    }

    [Fact]
    public void ShowBreadcrumb_IsFalse_InReader_EvenThoughItIsADrillDownScreen()
    {
        var (_, issueId) = SeedSeriesWithIssue("No Breadcrumb In Reader Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);

        vm.OpenDeepLink(new Paperbunkr.App.Services.NavigationCliTarget("issue", issueId));

        Assert.True(vm.IsReader);
        Assert.False(vm.ShowBreadcrumb);
    }

    [Fact]
    public void OpenDeepLink_Series_NavigatesToDetail()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Deep Link Series");
        var vm = new MainViewModel();

        vm.OpenDeepLink(new Paperbunkr.App.Services.NavigationCliTarget("series", seriesId));

        Assert.True(vm.IsDetail);
        Assert.Equal("Deep Link Series", vm.Detail.HeaderTitle);
    }

    [Fact]
    public void OpenDeepLink_Issue_NavigatesToReader()
    {
        var (_, issueId) = SeedSeriesWithIssue("Deep Link Issue Series");
        var vm = new MainViewModel();

        vm.OpenDeepLink(new Paperbunkr.App.Services.NavigationCliTarget("issue", issueId));

        Assert.True(vm.IsReader);
    }

    [Fact]
    public void OpenDeepLink_Book_NavigatesToBookDetail()
    {
        int bookId = SeedBook("Deep Link Book");
        var vm = new MainViewModel();

        vm.OpenDeepLink(new Paperbunkr.App.Services.NavigationCliTarget("book", bookId));

        Assert.True(vm.IsBookDetail);
    }

    [Fact]
    public void OpenDeepLink_Collection_NavigatesToLibraryWithCollectionSelected()
    {
        int collectionId = SeedCollection("Deep Link Collection");
        var vm = new MainViewModel();

        vm.OpenDeepLink(new Paperbunkr.App.Services.NavigationCliTarget("collection", collectionId));

        Assert.True(vm.IsLibrary);
    }

    [Fact]
    public void OpenFilePath_AlreadyInLibrary_OpensExistingIssue_WithoutImporting()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"paperbunkr_openfilepath_existing_{Guid.NewGuid():N}.cbz");
        SeedSeriesWithIssue("Open File Existing Series", filePath);
        var vm = new MainViewModel();

        vm.OpenFilePath(filePath);

        Assert.True(vm.IsReader);

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        Assert.Equal(1, context.Issues.Count());
    }

    [Fact]
    public void OpenFilePath_ComicNotInLibrary_IsReadWithoutBeingAdded()
    {
        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_openfilepath_new_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string file = CbzFixture.Create(Path.Combine(root, "Kilo Station 001 (2020).cbz"), pageCount: 1);
        var vm = new MainViewModel();

        try
        {
            vm.OpenFilePath(file);

            Assert.True(vm.IsReader);
            Assert.Equal("Add to library", vm.Reader.LibraryActionLabel);
            Assert.False(vm.Reader.HasLibrary);

            var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
            using var context = new PaperbunkrDbContext(options);
            Assert.False(context.Issues.Any(i => i.FilePath == file));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void OpenFilePath_UnsupportedExtension_FallsBackWithoutCrashing()
    {
        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_openfilepath_unsupported_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "notes.txt");
        File.WriteAllText(file, "not a comic");
        var vm = new MainViewModel();

        try
        {
            var exception = Record.Exception(() => vm.OpenFilePath(file));

            Assert.Null(exception);
            Assert.True(vm.IsHome, $"CurrentScreen={vm.CurrentScreen}");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void OpenBookFilePath_AlreadyInLibrary_OpensExistingBook_WithoutImporting()
    {
        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_openbookfilepath_existing_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string filePath = Path.Combine(root, "novel.epub");
        EpubFixture.Create(filePath, title: "Open Book File Existing");
        SeedBook("Open Book File Existing", filePath, Paperbunkr.Data.Entities.BookFormat.Epub);
        var vm = new MainViewModel();

        try
        {
            vm.OpenBookFilePath(filePath, Paperbunkr.Data.Entities.BookFormat.Epub);

            Assert.True(vm.IsBookReader);

            var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
            using var context = new PaperbunkrDbContext(options);
            Assert.Equal(1, context.Books.Count());
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void OpenBookFilePath_NewSupportedFile_ImportsAndOpens()
    {
        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_openbookfilepath_new_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "novel.epub");
        EpubFixture.Create(file, title: "Open On Launch Novel");
        var vm = new MainViewModel();

        try
        {
            vm.OpenBookFilePath(file, Paperbunkr.Data.Entities.BookFormat.Epub);

            Assert.True(vm.IsBookReader);

            var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
            using var context = new PaperbunkrDbContext(options);
            Assert.True(context.Books.Any(b => b.FilePath == file));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void OpenBookFilePath_UnparsableFile_FallsBackWithoutCrashing()
    {
        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_openbookfilepath_bad_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "notes.epub");
        File.WriteAllText(file, "not a real epub");
        var vm = new MainViewModel();

        try
        {
            var exception = Record.Exception(() => vm.OpenBookFilePath(file, Paperbunkr.Data.Entities.BookFormat.Epub));

            Assert.Null(exception);
            Assert.True(vm.IsHome, $"CurrentScreen={vm.CurrentScreen}");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    private void SeedBook(string title, string filePath, Paperbunkr.Data.Entities.BookFormat format)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.Books.Add(new Paperbunkr.Data.Entities.Book { Title = title, FilePath = filePath, Format = format, AddedTime = DateTime.UtcNow });
        context.SaveChanges();
    }

    [Fact]
    public void RestoreLastScreen_NoPriorSession_DefaultsToHome()
    {
        var vm = new MainViewModel();

        vm.RestoreLastScreen();

        Assert.True(vm.IsHome);
    }

    [Fact]
    public void RestoreLastScreen_LastScreenWasDetailOfDeletedSeries_FallsBackToHome()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(options))
        {
            var settings = context.GetOrCreateAppSettings();
            settings.LastScreenKey = "detail";
            settings.LastScreenEntityId = 99999;
            context.SaveChanges();
        }

        var vm = new MainViewModel();
        vm.RestoreLastScreen();

        Assert.True(vm.IsHome);
    }

    [Fact]
    public void RestoreLastScreen_LastScreenWasDetailOfExistingSeries_RestoresIt()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Restore Series");
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(options))
        {
            var settings = context.GetOrCreateAppSettings();
            settings.LastScreenKey = "detail";
            settings.LastScreenEntityId = seriesId;
            context.SaveChanges();
        }

        var vm = new MainViewModel();
        vm.RestoreLastScreen();

        Assert.True(vm.IsDetail);
        Assert.Equal("Restore Series", vm.Detail.HeaderTitle);
    }

    [Fact]
    public void RestoreLastScreen_WithRestoreSessionOnStartupOff_GoesHome_IgnoringPersistedScreen()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Ignored Restore Series");
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(options))
        {
            var settings = context.GetOrCreateAppSettings();
            settings.LastScreenKey = "detail";
            settings.LastScreenEntityId = seriesId;
            settings.RestoreSessionOnStartup = false;
            context.SaveChanges();
        }

        var vm = new MainViewModel();
        vm.RestoreLastScreen();

        Assert.True(vm.IsHome);
        Assert.False(vm.IsDetail);
    }

    [Fact]
    public void GoDetailForSeries_PersistsLastScreenToAppSettings()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Persist Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);

        vm.Library.GoToSeriesCommand.Execute(seriesId);

        using var context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options);
        var settings = context.GetOrCreateAppSettings();
        Assert.Equal("detail", settings.LastScreenKey);
        Assert.Equal(seriesId, settings.LastScreenEntityId);
    }

    [Fact]
    public void NavigateBack_WithUnsavedIssuePropertiesEdit_PromptsInsteadOfNavigatingImmediately()
    {
        var (seriesId, issueId) = SeedSeriesWithIssue("Guarded Series");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        vm.IssueProperties.Load(issueId);
        vm.IsIssuePropertiesOverlayOpen = true;
        vm.IssueProperties.Title = "Changed Title";
        Assert.True(vm.IssueProperties.HasUnsavedChanges());

        vm.NavigateBackCommand.Execute(null);

        Assert.True(vm.IsDiscardConfirmOpen);
        Assert.True(vm.IsDetail);
    }

    [Fact]
    public void OpenWelcomeOverlay_SetsIsOpenAndForwardsCeDetected()
    {
        var vm = new MainViewModel();

        vm.OpenWelcomeOverlayCommand.Execute(true);

        Assert.True(vm.IsWelcomeOverlayOpen);
        Assert.True(vm.Welcome.CeInstallDetected);
    }

    [Fact]
    public void CloseWelcomeOverlay_PersistsWelcomeScreenShown_AndOpensTourOfferFirstTimeOnly()
    {
        var vm = new MainViewModel();
        vm.OpenWelcomeOverlayCommand.Execute(false);

        vm.Welcome.SkipCommand.Execute(null);

        Assert.False(vm.IsWelcomeOverlayOpen);
        Assert.True(vm.IsTourOfferOpen);
        using (var context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options))
        {
            var settings = context.GetOrCreateAppSettings();
            Assert.True(settings.WelcomeScreenShown);
            Assert.True(settings.WelcomeTourOffered);
        }

        vm.IsTourOfferOpen = false;
        vm.OpenWelcomeOverlayCommand.Execute(false);
        vm.Welcome.SkipCommand.Execute(null);

        Assert.False(vm.IsTourOfferOpen);
    }

    [Fact]
    public void TakeTour_ClosesOfferAndOpensWelcomeTour()
    {
        var vm = new MainViewModel();
        vm.IsTourOfferOpen = true;

        vm.TakeTourCommand.Execute(null);

        Assert.False(vm.IsTourOfferOpen);
        Assert.True(vm.IsWelcomeTourOverlayOpen);
        Assert.True(vm.IsHome);
    }

    [Fact]
    public void DeclineTour_ClosesOfferWithoutOpeningWelcomeTour()
    {
        var vm = new MainViewModel();
        vm.IsTourOfferOpen = true;

        vm.DeclineTourCommand.Execute(null);

        Assert.False(vm.IsTourOfferOpen);
        Assert.False(vm.IsWelcomeTourOverlayOpen);
    }

    [Fact]
    public void Escape_WelcomeOverlayOpen_ClosesIt()
    {
        var vm = new MainViewModel();
        vm.OpenWelcomeOverlayCommand.Execute(false);

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsWelcomeOverlayOpen);
    }

    [Fact]
    public void Escape_TourOfferOpen_DeclinesIt()
    {
        var vm = new MainViewModel();
        vm.IsTourOfferOpen = true;

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsTourOfferOpen);
    }

    [Fact]
    public void Escape_WelcomeTourOverlayOpen_ClosesIt()
    {
        var vm = new MainViewModel();
        vm.TakeTourCommand.Execute(null);

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsWelcomeTourOverlayOpen);
    }

    [Fact]
    public void CycleScreenForward_FromHome_GoesToInsights()
    {
        var vm = new MainViewModel();

        vm.CycleScreenForwardCommand.Execute(null);

        Assert.True(vm.IsInsights);
    }

    [Fact]
    public void CycleScreenForward_FromLastScreen_WrapsToFirst()
    {
        var vm = new MainViewModel();
        vm.GoPreferencesCommand.Execute(null);

        vm.CycleScreenForwardCommand.Execute(null);

        Assert.True(vm.IsHome);
    }

    [Fact]
    public void CycleScreenBack_FromHome_WrapsToLastScreen()
    {
        var vm = new MainViewModel();

        vm.CycleScreenBackCommand.Execute(null);

        Assert.True(vm.IsPreferences);
    }

    [Fact]
    public void CycleScreenBack_FromInsights_ReturnsToHome()
    {
        var vm = new MainViewModel();
        vm.GoInsightsCommand.Execute(null);

        vm.CycleScreenBackCommand.Execute(null);

        Assert.True(vm.IsHome);
    }

    [Fact]
    public void CycleScreenForward_OnDrillDownScreen_NoOps()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Series A");
        var vm = new MainViewModel();
        vm.GoLibraryCommand.Execute(null);
        vm.Library.GoToSeriesCommand.Execute(seriesId);
        Assert.True(vm.IsDetail);

        vm.CycleScreenForwardCommand.Execute(null);

        Assert.True(vm.IsDetail);
    }

    [Fact]
    public void OpenQuickOpen_ShowsTheOverlay_AndPopulatesResults()
    {
        SeedSeriesWithIssue("Palette Series");
        var vm = new MainViewModel();

        vm.OpenQuickOpenCommand.Execute(null);

        Assert.True(vm.IsQuickOpenOverlayOpen);
        Assert.NotEmpty(vm.QuickOpen.Results);
    }

    [Fact]
    public void OpenQuickOpen_NoOps_WhileAnEditorOverlayIsUp()
    {
        var vm = new MainViewModel();
        vm.OpenNewReadingListDialogCommand.Execute(null);
        Assert.True(vm.IsNewReadingListDialogOpen);

        vm.OpenQuickOpenCommand.Execute(null);

        Assert.False(vm.IsQuickOpenOverlayOpen);
    }

    [Fact]
    public void QuickOpen_ActivatingASeries_NavigatesToItsDetailScreen_AndClosesTheOverlay()
    {
        var (seriesId, _) = SeedSeriesWithIssue("Batman Beyond");
        var vm = new MainViewModel();
        vm.OpenQuickOpenCommand.Execute(null);
        vm.QuickOpen.Query = "batman beyond";

        var seriesRow = vm.QuickOpen.Results.First(r => r.Kind == Paperbunkr.App.Models.QuickOpenKind.Series);
        vm.QuickOpen.SelectedIndex = vm.QuickOpen.Results.IndexOf(seriesRow);
        vm.QuickOpen.ActivateSelected();

        Assert.True(vm.IsDetail);
        Assert.False(vm.IsQuickOpenOverlayOpen);
    }

    [Fact]
    public void QuickOpen_ActivatingAScreenRow_NavigatesThere()
    {
        var vm = new MainViewModel();
        vm.OpenQuickOpenCommand.Execute(null);
        vm.QuickOpen.Query = "preferences";

        var row = vm.QuickOpen.Results.First(r => r.Kind == Paperbunkr.App.Models.QuickOpenKind.Screen);
        vm.QuickOpen.SelectedIndex = vm.QuickOpen.Results.IndexOf(row);
        vm.QuickOpen.ActivateSelected();

        Assert.True(vm.IsPreferences);
    }

    [Fact]
    public void QuickOpen_ActivatingAnActionRow_RunsIt()
    {
        var vm = new MainViewModel();
        vm.OpenQuickOpenCommand.Execute(null);
        vm.QuickOpen.Query = "new reading list";

        var row = vm.QuickOpen.Results.First(r => r.Kind == Paperbunkr.App.Models.QuickOpenKind.Action);
        vm.QuickOpen.SelectedIndex = vm.QuickOpen.Results.IndexOf(row);
        vm.QuickOpen.ActivateSelected();

        Assert.True(vm.IsNewReadingListDialogOpen);
    }

    [Fact]
    public void Escape_ClosesQuickOpen()
    {
        var vm = new MainViewModel();
        vm.OpenQuickOpenCommand.Execute(null);
        Assert.True(vm.IsQuickOpenOverlayOpen);

        vm.EscapeCommand.Execute(null);

        Assert.False(vm.IsQuickOpenOverlayOpen);
    }

    [Fact]
    public void FollowLink_WithPluginGroupedReview_NavigatesToSmartLists()
    {
        var vm = new MainViewModel();

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.PluginGroupedReview, "some-plugin|some-command"));

        Assert.Equal("smart", vm.CurrentScreen);
    }

    [Fact]
    public void FollowLink_WithLibraryHealthPreferencesPayload_OpensPreferencesOnLibraryTabAndScrollsToHealthAnchor()
    {
        var vm = new MainViewModel();
        string? anchor = null;
        vm.Preferences.ScrollToAnchorRequested += a => anchor = a;

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.Preferences, "LibraryHealth"));

        Assert.True(vm.IsPreferences);
        Assert.True(vm.Preferences.IsLibrarySection);
        Assert.Equal("library.health", anchor);
    }

    [Fact]
    public void NeedsReview_IsTheSameInstanceHostedByPreferences()
    {
        var vm = new MainViewModel();

        Assert.Same(vm.NeedsReview, vm.Preferences.NeedsReview);
    }

    [Fact]
    public void MigrationOverlay_ReviewInLibraryHealth_ClosesOverlayAndScrollsToHealthAnchor()
    {
        var vm = new MainViewModel();
        string? anchor = null;
        vm.Preferences.ScrollToAnchorRequested += a => anchor = a;
        vm.OpenMigrationOverlayCommand.Execute(null);
        Assert.True(vm.IsMigrationOverlayOpen);

        vm.Migration.ReviewInLibraryHealthCommand.Execute(null);

        Assert.False(vm.IsMigrationOverlayOpen);
        Assert.True(vm.IsPreferences);
        Assert.True(vm.Preferences.IsLibrarySection);
        Assert.Equal("library.health", anchor);
    }

    [Fact]
    public void FollowLink_WithLibraryHealthFilesPayload_LandsOnTheFilesTab()
    {
        var vm = new MainViewModel();

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.Preferences, "LibraryHealth/Files"));

        Assert.True(vm.IsPreferences);
        Assert.True(vm.Preferences.IsLibrarySection);
        Assert.True(vm.Preferences.IsLibraryHealthFilesTab);
    }

    [Fact]
    public void FollowLink_WithLibraryHealthReviewDuplicatesPayload_OpensTheDuplicatesSection()
    {
        var vm = new MainViewModel();
        string? anchor = null;
        vm.Preferences.ScrollToAnchorRequested += a => anchor = a;

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.Preferences, "LibraryHealth/Review/Duplicates"));

        Assert.True(vm.Preferences.IsLibraryHealthReviewTab);
        Assert.True(vm.Preferences.LibraryHealthSections.Duplicates.IsOpen);
        Assert.Equal("library.healthDuplicates", anchor);
    }

    [Fact]
    public void FollowLink_WithAnUnknownLibraryHealthPayload_StillOpensTheCard()
    {
        var vm = new MainViewModel();
        string? anchor = null;
        vm.Preferences.ScrollToAnchorRequested += a => anchor = a;

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.Preferences, "LibraryHealth/Nowhere/Nothing"));

        Assert.True(vm.Preferences.IsLibrarySection);
        Assert.Equal("library.health", anchor);
    }

    [Fact]
    public void TheDuplicateAndMissingFileAlerts_UseTheSpecificPayloads()
    {
        Assert.Equal("LibraryHealth/Review/Duplicates", Paperbunkr.App.Services.DuplicateAlertHelper.DuplicateAlertPayload);
    }

    [Fact]
    public void FollowLink_WithLegacyMigrationReviewKind_LandsOnLibraryHealth()
    {
        var vm = new MainViewModel();
        string? anchor = null;
        vm.Preferences.ScrollToAnchorRequested += a => anchor = a;

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.MigrationReview));

        Assert.False(vm.IsMigrationOverlayOpen);
        Assert.True(vm.IsPreferences);
        Assert.Equal("library.health", anchor);
    }

    [Fact]
    public void FollowLink_WithAdvancedPreferencesPayload_OpensPreferencesOnAdvancedSection()
    {
        var vm = new MainViewModel();

        vm.ActivityCenter.FollowLinkCommand.Execute(new Paperbunkr.App.Models.ActivityLink(Paperbunkr.App.Models.ActivityLinkKind.Preferences, "Advanced"));

        Assert.True(vm.IsPreferences);
        Assert.True(vm.Preferences.IsAdvancedSection);
    }

    [Theory]
    [InlineData("reader")]
    [InlineData("bookReader")]
    [InlineData("pdfReader")]
    public void CurrentScreenChanged_IntoAndOutOfReaderScreens_DoesNotThrow(string readerScreenKey)
    {
        var vm = new MainViewModel();

        vm.CurrentScreen = readerScreenKey;
        Assert.True(vm.IsInReader);

        vm.CurrentScreen = "home";
        Assert.False(vm.IsInReader);
    }

    [Fact]
    public void IsMatrixRainVisible_FalseByDefault_AndWhileInReader()
    {
        var vm = new MainViewModel();

        Assert.False(vm.IsMatrixRainVisible);

        vm.CurrentScreen = "reader";

        Assert.False(vm.IsMatrixRainVisible);
    }

    [Fact]
    public void IsMatrixRainVisible_FollowsMatrixRainEnabledPreference_WhileMatrixThemeActive()
    {
        var themeService = new Paperbunkr.App.Services.ThemeService();
        string previousTheme = themeService.GetActiveThemeKey();
        bool previousRain = themeService.GetMatrixRainEnabled();
        try
        {
            themeService.ApplyTheme("matrix");
            themeService.SetMatrixRainEnabled(true);
            var vm = new MainViewModel();
            Assert.True(vm.IsMatrixThemeActive);
            Assert.True(vm.IsMatrixRainVisible);

            vm.Preferences.MatrixRainEnabled = false;
            Assert.False(vm.IsMatrixRainVisible);

            vm.Preferences.MatrixRainEnabled = true;
            Assert.True(vm.IsMatrixRainVisible);
        }
        finally
        {
            themeService.SetMatrixRainEnabled(previousRain);
            themeService.ApplyTheme(previousTheme);
        }
    }
}
