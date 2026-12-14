using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.App.Views.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ReaderLongboxTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_longbox_test_{Guid.NewGuid():N}.db");
    private readonly string _cbzPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_longbox_test_{Guid.NewGuid():N}.cbz");
    private readonly int _issueId;

    public ReaderLongboxTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
        CbzFixture.Create(_cbzPath, pageCount: 9, pageSize: _ => new System.Drawing.Size(400, 600));
        var series = new Series { Name = "Longbox" };
        context.Series.Add(series);
        context.SaveChanges();
        var issue = new Issue { SeriesId = series.Id, Number = "1", FilePath = _cbzPath };
        context.Issues.Add(issue);
        context.SaveChanges();
        context.IssueBookmarks.Add(new IssueBookmark { IssueId = issue.Id, PageNumber = 4, Label = "Here" });
        context.SaveChanges();
        _issueId = issue.Id;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string path in new[] { _dbPath, _cbzPath })
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
            }
        }
    }

    private ReaderScreenViewModel Load()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issueId);
        return vm;
    }

    [Fact]
    public void ThePanel_HoldsOneTabAtATime_AndTheInfoPanelFollowsIt()
    {
        var vm = Load();

        vm.ShowPanelCommand.Execute(ReaderPanelTab.Image);
        Assert.True(vm.IsPanelOpen);
        Assert.True(vm.IsDrawerOpen);

        vm.ToggleInfoPanelCommand.Execute(null);
        Assert.Equal(ReaderPanelTab.Info, vm.PanelTab);
        Assert.True(vm.Info.IsOpen);
        Assert.False(vm.IsDrawerOpen);

        vm.SelectPanelTabCommand.Execute(ReaderPanelTab.View);
        Assert.False(vm.Info.IsOpen);

        Assert.True(vm.TryCloseOverlay());
        Assert.False(vm.IsPanelOpen);
        Assert.False(vm.TryCloseOverlay());
    }

    [Fact]
    public void AllPages_ListsEveryPage_AndFiltersToBookmarks()
    {
        var vm = Load();

        vm.ToggleAllPagesCommand.Execute(null);
        Assert.True(vm.IsAllPagesOpen);
        Assert.Equal(9, vm.AllPageTiles.Count);
        Assert.True(vm.IsKeyboardOverlayOpen);

        vm.SetPageFilterCommand.Execute(ReaderPageFilter.Bookmarked);
        Assert.Equal(5, Assert.Single(vm.AllPageTiles).PageNumber);

        vm.OpenPageTileCommand.Execute(vm.AllPageTiles[0]);
        Assert.False(vm.IsAllPagesOpen);
        Assert.Equal(4, vm.CurrentPageIndex);
    }

    [Fact]
    public void VisitSettings_ChangeThePage_AndGoIntoASavedProfile_WithoutTouchingTheStoredSettings()
    {
        var vm = Load();

        vm.SetVisitBackgroundCommand.Execute("#0E0E12");
        vm.TogglePageMarginCommand.Execute(null);
        vm.SetPageFrameCommand.Execute(ReaderPageFrameStyle.PaperEdge);

        Assert.Equal(ReaderPageFrameStyle.PaperEdge, vm.PageFrameStyle);
        var state = vm.CaptureProfileState();
        Assert.Equal("#0E0E12", state!.BackgroundColor);
        Assert.Equal(ImageBackgroundMode.Color, state.ImageBackgroundMode);
        Assert.Equal(ReaderPageFrameStyle.PaperEdge, state.PageFrameStyle);

        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        Assert.NotEqual("#0E0E12", settings.BackgroundColor);
        Assert.Equal(ReaderPageFrameStyle.None, settings.ReaderPageFrameStyle);
    }

    [Fact]
    public void Rating_FromTheReader_IsStored_AndTheSameStarClearsIt()
    {
        var vm = Load();

        vm.RateCommand.Execute("4");
        Assert.Equal(4, vm.IssueRating);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(4f, context.Issues.Single().Rating);
        }

        vm.RateCommand.Execute("4");
        Assert.Equal(0, vm.IssueRating);
        using var after = PaperbunkrDb.CreateContext();
        Assert.Null(after.Issues.Single().Rating);
    }

    [Fact]
    public void TheNewKeys_Bookmark_OpenAllPagesAndSettings_AndListTheShortcuts()
    {
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            using var styles = FocusTestHarness.AppStyles();
            using var tokens = FocusTestHarness.AppResources();
            var vm = new ReaderScreenViewModel(goBack: () => { }, ReaderTestInput.Create());
            var (window, screen, _) = ReaderScreenTestHost.Open(vm, _issueId);
            try
            {
                ReaderScreenTestHost.Press(window, Key.B);
                TestDispatcher.Drain();
                Assert.True(vm.IsCurrentPageBookmarked);

                ReaderScreenTestHost.Press(window, Key.S);
                TestDispatcher.Drain();
                Assert.True(vm.IsDrawerOpen);
                vm.TryCloseOverlay();
                TestDispatcher.Drain();
                screen.PageCanvasControl.Focus();

                ReaderScreenTestHost.Press(window, Key.T);
                TestDispatcher.Drain();
                Assert.True(vm.IsAllPagesOpen);
                vm.TryCloseOverlay();
                TestDispatcher.Drain();
                screen.PageCanvasControl.Focus();

                vm.ToggleShortcutListCommand.Execute(null);
                Assert.Contains(vm.ShortcutRows, r => r.Label == "All pages" && r.Keys == "T");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheScrubber_FansOutPagesOnHover_AndAClickJumps()
    {
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            using var styles = FocusTestHarness.AppStyles();
            using var tokens = FocusTestHarness.AppResources();
            var vm = new ReaderScreenViewModel(goBack: () => { }, ReaderTestInput.Create());
            var (window, screen, _) = ReaderScreenTestHost.Open(vm, _issueId);
            try
            {
                vm.ShowChrome = true;
                TestDispatcher.Drain();
                window.UpdateLayout();
                var scrubber = screen.GetVisualDescendants().OfType<ReaderScrubber>().Single();

                scrubber.Hover(6);
                Assert.True(scrubber.IsFanOpen);
                Assert.Equal(6, scrubber.HoverPage);
                scrubber.CloseFan();
                Assert.False(scrubber.IsFanOpen);

                var at = Avalonia.VisualExtensions.TranslatePoint(scrubber, new Avalonia.Point(scrubber.Bounds.Width * 7.5 / 9, scrubber.Bounds.Height / 2), window)!.Value;
                Avalonia.Headless.HeadlessWindowExtensions.MouseDown(window, at, MouseButton.Left);
                Avalonia.Headless.HeadlessWindowExtensions.MouseUp(window, at, MouseButton.Left);
                TestDispatcher.Drain();

                Assert.Equal(7, vm.CurrentPageIndex);
            }
            finally
            {
                window.Close();
            }
        });
    }

}
