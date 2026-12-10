using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ReaderScreenViewModelTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;
    private readonly string _issue1Path;
    private readonly string _issue2Path;
    private readonly string _issue3Path;
    private readonly string _issue4Path;
    private readonly int _seriesId;
    private readonly int _issue1Id;
    private readonly int _issue2Id;
    private readonly int _issue3Id;
    private readonly int _otherSeriesId;
    private readonly int _issue4Id;

    public ReaderScreenViewModelTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;

        _issue1Path = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_issue1_{Guid.NewGuid():N}.cbz");
        _issue2Path = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_issue2_{Guid.NewGuid():N}.cbz");
        _issue3Path = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_issue3_{Guid.NewGuid():N}.cbz");
        _issue4Path = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_issue4_{Guid.NewGuid():N}.cbz");
        CbzFixture.Create(_issue1Path, pageCount: 3);
        CbzFixture.Create(_issue2Path, pageCount: 2);
        CbzFixture.Create(_issue4Path, pageCount: 1);

        CbzFixture.Create(_issue3Path, pageCount: 6, pageSize: i => i == 3 ? new System.Drawing.Size(96, 64) : new System.Drawing.Size(64, 96));

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        var series = new Series { Name = "Test Series" };
        context.Series.Add(series);
        context.SaveChanges();
        _seriesId = series.Id;

        var issue1 = new Issue { SeriesId = series.Id, Number = "1", FilePath = _issue1Path };
        var issue2 = new Issue { SeriesId = series.Id, Number = "2", FilePath = _issue2Path };
        var issue3 = new Issue { SeriesId = series.Id, Number = "0", FilePath = _issue3Path };
        context.Issues.AddRange(issue1, issue2, issue3);
        context.SaveChanges();
        _issue1Id = issue1.Id;
        _issue2Id = issue2.Id;
        _issue3Id = issue3.Id;

        var otherSeries = new Series { Name = "Other Series" };
        context.Series.Add(otherSeries);
        context.SaveChanges();
        _otherSeriesId = otherSeries.Id;

        var issue4 = new Issue { SeriesId = otherSeries.Id, Number = "1", FilePath = _issue4Path };
        context.Issues.Add(issue4);
        context.SaveChanges();
        _issue4Id = issue4.Id;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
            if (File.Exists(_issue1Path)) File.Delete(_issue1Path);
            if (File.Exists(_issue2Path)) File.Delete(_issue2Path);
            if (File.Exists(_issue3Path)) File.Delete(_issue3Path);
            if (File.Exists(_issue4Path)) File.Delete(_issue4Path);
        }
        catch (IOException)
        {
        }
    }

    private static int CreateReadingList(params int[] issueIdsInOrder)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = new ReadingList { Name = "Test List", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        context.ReadingLists.Add(list);
        context.SaveChanges();

        for (int i = 0; i < issueIdsInOrder.Length; i++)
        {
            context.ReadingListItems.Add(new ReadingListItem { ReadingListId = list.Id, IssueId = issueIdsInOrder[i], SortOrder = i });
        }
        context.SaveChanges();
        return list.Id;
    }

    private static int CreatePlaceholderIssue()
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = "Placeholder Series" };
        context.Series.Add(series);
        context.SaveChanges();

        var issue = new Issue { SeriesId = series.Id, Number = "1", IsPlaceholder = true, FileIsMissing = true };
        context.Issues.Add(issue);
        context.SaveChanges();
        return issue.Id;
    }

    private static void SetAutoNavigateComics(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().AutoNavigateComics = value;
        context.SaveChanges();
    }

    private static void SetOpenLastPage(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().OpenLastPage = value;
        context.SaveChanges();
    }

    private static void SetReverseRtlNavigation(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().ReverseRtlNavigation = value;
        context.SaveChanges();
    }

    private static void SetHighQualityPageDisplay(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().HighQualityPageDisplay = value;
        context.SaveChanges();
    }

    private static void SetResetZoomOnPageChange(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().ResetZoomOnPageChange = value;
        context.SaveChanges();
    }

    private static void SetMouseWheelSpeed(double value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().MouseWheelSpeed = value;
        context.SaveChanges();
    }

    private static void SetPageTransitionSettings(PageTransitionStyle style, int durationMs)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.PageTransitionStyle = style;
        settings.PageTransitionDurationMs = durationMs;
        context.SaveChanges();
    }

    private static void SetDefaultPageLayoutMode(PageLayoutMode mode)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().DefaultPageLayoutMode = mode;
        context.SaveChanges();
    }

    private void SetSeriesPageLayoutMode(PageLayoutMode? mode)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.Series.Find(_seriesId)!.PageLayoutMode = mode;
        context.SaveChanges();
    }

    private void SetIssuePageLayoutModeOverride(int issueId, PageLayoutMode? mode)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.Issues.Find(issueId)!.PageLayoutModeOverride = mode;
        context.SaveChanges();
    }

    private static void SetDefaultPageFitMode(ImageFitMode value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().DefaultPageFitMode = value;
        context.SaveChanges();
    }

    private static void SetDefaultAutoRotate(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().DefaultAutoRotate = value;
        context.SaveChanges();
    }

    private static void SetImageBackgroundMode(ImageBackgroundMode value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().ImageBackgroundMode = value;
        context.SaveChanges();
    }

    private static void SetBackgroundColor(string value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().BackgroundColor = value;
        context.SaveChanges();
    }

    private static void SetPageMargin(bool enabled, double percentWidth)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.PageMarginEnabled = enabled;
        settings.PageMarginPercentWidth = percentWidth;
        context.SaveChanges();
    }

    private void SetSeriesReadingMode(ReadingMode mode)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.Series.First(s => s.Id == _seriesId).ReadingMode = mode;
        context.SaveChanges();
    }

    private string? _longIssuePath;

    private void TryDeleteLongIssue()
    {
        try
        {
            if (_longIssuePath is not null && File.Exists(_longIssuePath)) File.Delete(_longIssuePath);
        }
        catch (IOException)
        {
        }
    }

    private int CreateLongIssue()
    {
        _longIssuePath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_long_{Guid.NewGuid():N}.cbz");
        CbzFixture.Create(_longIssuePath, pageCount: 12);
        using var context = PaperbunkrDb.CreateContext();
        var issue = new Issue { SeriesId = _seriesId, Number = "5", FilePath = _longIssuePath };
        context.Issues.Add(issue);
        context.SaveChanges();
        return issue.Id;
    }

    private int CreateReadLongIssue(ReadingStatus seriesStatus)
    {
        int issueId = CreateLongIssue();
        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Find(issueId)!;
        issue.PageCount = 12;
        issue.LastPageRead = 11;
        context.Series.Find(_seriesId)!.ReadingStatus = seriesStatus;
        context.SaveChanges();
        return issueId;
    }

    [Fact]
    public void ReadIssue_StaysRead_WhenOpenedAndPagedBack()
    {
        try
        {
            int issueId = CreateReadLongIssue(ReadingStatus.Completed);
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(issueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);
            vm.FlushPendingPositionSave();

            Assert.Equal("PAGE 3 / 12", vm.PageLabel);
            using var context = PaperbunkrDb.CreateContext();
            var issue = context.Issues.Find(issueId)!;
            Assert.Equal(11, issue.LastPageRead);
            Assert.True(issue.HasBeenRead());
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ReadIssue_InAReReadingSeries_TracksThePositionAgain()
    {
        try
        {
            int issueId = CreateReadLongIssue(ReadingStatus.ReReading);
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(issueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);
            vm.FlushPendingPositionSave();

            using var context = PaperbunkrDb.CreateContext();
            Assert.Equal(2, context.Issues.Find(issueId)!.LastPageRead);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void JumpBack_ThumbnailJumpOverThreshold_ShowsChip_AndReturnRestoresThePage()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[10]);

            Assert.Equal("PAGE 11 / 12", vm.PageLabel);
            Assert.True(vm.HasJumpBack);
            Assert.Equal("Back to page 1", vm.JumpBackLabel);

            vm.JumpBackCommand.Execute(null);

            Assert.Equal("PAGE 1 / 12", vm.PageLabel);
            Assert.False(vm.HasJumpBack);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void JumpBack_OnlyAppearsForJumpsBeyondTheThreshold(int targetPage, bool expectChip)
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[targetPage]);

            Assert.Equal(expectChip, vm.HasJumpBack);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void JumpBack_ClearsOnTheNextPageTurn_AndOnExpiry()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[10]);
            vm.NextPageCommand.Execute(null);
            Assert.False(vm.HasJumpBack);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[0]);
            Assert.True(vm.HasJumpBack);
            vm.OnJumpBackExpired(null, EventArgs.Empty);
            Assert.False(vm.HasJumpBack);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void JumpBack_KeepsOnlyTheMostRecentOrigin()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[8]);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[0]);

            Assert.Equal("Back to page 9", vm.JumpBackLabel);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void JumpBack_IsARegisteredRemappableCommand()
    {
        Assert.Contains(InputActions.Core, i => i.Id == InputActionIds.JumpBack);
    }

    private static readonly Paperbunkr.App.Services.Reader.Panels.PagePanels TwoPanels = new(
        [new Paperbunkr.App.Services.Reader.Panels.PanelRect(0.05, 0.05, 0.9, 0.42), new Paperbunkr.App.Services.Reader.Panels.PanelRect(0.05, 0.53, 0.9, 0.42)], true);

    private static void WaitFor(Func<bool> condition)
    {
        for (int i = 0; i < 300 && !condition(); i++)
        {
            TestDispatcher.Drain();
            Thread.Sleep(10);
        }

        TestDispatcher.Drain();
    }

    [Fact]
    public void GuidedView_IsOffByDefault_AndTogglesInPagedMode()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            Assert.False(vm.IsGuidedView);

            vm.ToggleGuidedViewCommand.Execute(null);
            Assert.True(vm.IsGuidedView);

            vm.ToggleGuidedViewCommand.Execute(null);
            Assert.False(vm.IsGuidedView);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_RefusesInContinuousMode_AndInDoublePageLayout_WithAToast()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            var toasts = new List<ToastRequest>();
            vm.ToastRequested += toasts.Add;
            vm.LoadIssue(CreateLongIssue());
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

            vm.ToggleGuidedViewCommand.Execute(null);

            Assert.False(vm.IsGuidedView);
            Assert.Equal("Guided view is for paged reading", Assert.Single(toasts).Title);

            vm.SetReadingModeCommand.Execute(ReadingMode.LeftToRight);
            SetSeriesPageLayoutMode(PageLayoutMode.Double);
            vm.RefreshDisplaySettings();
            toasts.Clear();

            vm.ToggleGuidedViewCommand.Execute(null);

            Assert.False(vm.IsGuidedView);
            Assert.Equal("Guided view needs single-page layout", Assert.Single(toasts).Title);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_DetectsThePanelsOfThePageOnScreen_InTheBackground()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { }) { PanelAnalyzer = (_, _) => TwoPanels };
            vm.LoadIssue(CreateLongIssue());
            Assert.Null(vm.CurrentPagePanels);

            vm.ToggleGuidedViewCommand.Execute(null);
            WaitFor(() => vm.CurrentPagePanels is not null);

            Assert.Same(TwoPanels, vm.CurrentPagePanels);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_PanelsAreClearedOnPageChange_AndCachedForPagesSeenBefore()
    {
        try
        {
            int calls = 0;
            var vm = new ReaderScreenViewModel(goBack: () => { }) { PanelAnalyzer = (_, _) => { Interlocked.Increment(ref calls); return TwoPanels; } };
            vm.LoadIssue(CreateLongIssue());
            vm.ToggleGuidedViewCommand.Execute(null);
            WaitFor(() => vm.CurrentPagePanels is not null);
            Assert.Equal(1, calls);

            vm.GoToPage(1);
            Assert.Null(vm.CurrentPagePanels);
            WaitFor(() => vm.CurrentPagePanels is not null);
            Assert.Equal(2, calls);

            vm.GoToPage(0);
            Assert.NotNull(vm.CurrentPagePanels);
            Assert.Equal(2, calls);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_ALateResultForAPageLeftBehind_IsDropped()
    {
        try
        {
            using var release = new SemaphoreSlim(0);
            var slow = new Paperbunkr.App.Services.Reader.Panels.PagePanels([new Paperbunkr.App.Services.Reader.Panels.PanelRect(0, 0, 0.5, 0.5), new Paperbunkr.App.Services.Reader.Panels.PanelRect(0.5, 0.5, 0.5, 0.5)], true);
            int call = 0;
            var vm = new ReaderScreenViewModel(goBack: () => { })
            {
                PanelAnalyzer = (_, _) =>
                {
                    if (Interlocked.Increment(ref call) == 1)
                    {
                        release.Wait(TimeSpan.FromSeconds(20));
                        return slow;
                    }

                    return TwoPanels;
                },
            };
            vm.LoadIssue(CreateLongIssue());
            vm.ToggleGuidedViewCommand.Execute(null);
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref call) == 1, TimeSpan.FromSeconds(10)));

            vm.GoToPage(1);
            Thread.Sleep(100);
            TestDispatcher.Drain();
            Assert.Null(vm.CurrentPagePanels);

            release.Release();
            WaitFor(() => vm.CurrentPagePanels is not null);

            Assert.Same(TwoPanels, vm.CurrentPagePanels);
            Assert.Equal(2, Volatile.Read(ref call));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void EnsurePanels_DetectsOnDemand_WhenGuidedViewIsOff()
    {
        try
        {
            int calls = 0;
            var vm = new ReaderScreenViewModel(goBack: () => { }) { PanelAnalyzer = (_, _) => { calls++; return TwoPanels; } };
            vm.LoadIssue(CreateLongIssue());
            Assert.Null(vm.CurrentPagePanels);
            Assert.Equal(0, calls);

            vm.EnsurePanelsCommand.Execute(null);
            vm.EnsurePanelsCommand.Execute(null);
            WaitFor(() => vm.CurrentPagePanels is not null);

            Assert.Same(TwoPanels, vm.CurrentPagePanels);
            Assert.Equal(1, Volatile.Read(ref calls));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_PassesTheReadingDirectionToTheDetector()
    {
        try
        {
            bool? sawRtl = null;
            var vm = new ReaderScreenViewModel(goBack: () => { }) { PanelAnalyzer = (_, rtl) => { sawRtl = rtl; return TwoPanels; } };
            vm.LoadIssue(CreateLongIssue());
            vm.SetReadingModeCommand.Execute(ReadingMode.RightToLeft);
            vm.ToggleGuidedViewCommand.Execute(null);
            WaitFor(() => vm.CurrentPagePanels is not null);

            Assert.True(sawRtl);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedViewOnOpen_And_SmartDoubleClick_ComeFromSettings_AndProfiles()
    {
        try
        {
            SetComfortSettings(s => { s.GuidedViewOnOpen = true; s.SmartDoubleClickZoom = false; });
            var vm = new ReaderScreenViewModel(goBack: () => { });

            vm.LoadIssue(CreateLongIssue());

            Assert.True(vm.IsGuidedView);
            Assert.False(vm.SmartDoubleClickZoom);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedViewOnOpen_ASessionProfileCanSwitchItOn()
    {
        try
        {
            int profile = CreateProfile("Panels", new ReaderProfileState(GuidedView: true));
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            Assert.False(vm.IsGuidedView);

            vm.ApplySessionProfile(profile, "Panels");

            Assert.True(vm.IsGuidedView);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_APreferencesChange_DoesNotUndoAVisitsOwnToggle()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.ToggleGuidedViewCommand.Execute(null);
            Assert.True(vm.IsGuidedView);

            vm.RefreshDisplaySettings();

            Assert.True(vm.IsGuidedView);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void GuidedView_IsARegisteredRemappableCommand_PagedOnly()
    {
        var command = Assert.Single(InputActions.Core, i => i.Id == InputActionIds.ToggleGuidedView);
        Assert.Equal([InputBinding.ForKey(Key.G)], command.Defaults);
        Assert.Equal(InputContext.Paged, command.Context);
    }

    [Fact]
    public void Palette_OffersGuidedView()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            var entry = Assert.Single(vm.BuildPaletteEntries(), e => e.Title == "Guided view (panel by panel)");
            Assert.Equal("G", entry.Shortcut);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    private static void SetComfortSettings(Action<AppSettings> apply)
    {
        using var context = PaperbunkrDb.CreateContext();
        apply(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    [Fact]
    public void Hud_StartsHidden_ThenShowsSessionStatsOnceThereIsEnoughData()
    {
        try
        {
            SetComfortSettings(s => s.ShowSessionHud = true);
            var now = new DateTime(2026, 9, 25, 20, 0, 0);
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => now };
            vm.LoadIssue(CreateLongIssue());
            Assert.True(vm.IsSessionHudVisible);
            vm.SetUserPresent(true);
            vm.OnSessionTick(null, EventArgs.Empty);

            vm.GoToPage(1);
            vm.GoToPage(2);
            vm.GoToPage(3);
            for (int i = 0; i < 14; i++)
            {
                now = now.AddSeconds(10);
                vm.NoteReaderInput();
                vm.OnSessionTick(null, EventArgs.Empty);
            }

            Assert.Matches(@"^\d+ min · \d+ pages · \d+\.\d/min · ", vm.SessionHudText);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Hud_ToggleCommand_FlipsItForTheVisit_AndPreferencesSetTheDefault()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            Assert.False(vm.IsSessionHudVisible);

            vm.ToggleSessionHudCommand.Execute(null);
            Assert.True(vm.IsSessionHudVisible);
            Assert.NotEmpty(vm.SessionHudText);

            SetComfortSettings(s => s.ShowSessionHud = true);
            vm.RefreshDisplaySettings();
            Assert.True(vm.IsSessionHudVisible);

            SetComfortSettings(s => s.ShowSessionHud = false);
            vm.RefreshDisplaySettings();
            Assert.False(vm.IsSessionHudVisible);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Hud_IsRegisteredAsARemappableCommand_WithTheDefaultKeys()
    {
        Assert.Equal([InputBinding.ForKey(Key.H)], Assert.Single(InputActions.Core, i => i.Id == InputActionIds.ToggleSessionHud).Defaults);
        Assert.Equal([InputBinding.ForKey(Key.W)], Assert.Single(InputActions.Core, i => i.Id == InputActionIds.ToggleWarmShift).Defaults);
        Assert.Equal([InputBinding.ForKey(Key.C, KeyModifiers.Control)], Assert.Single(InputActions.Core, i => i.Id == InputActionIds.CopyPage).Defaults);
    }

    [Fact]
    public void Nudge_RaisesOneActionableToastAfterTheInterval_AndSnoozeClosesIt()
    {
        try
        {
            SetComfortSettings(s => { s.BreakNudgesEnabled = true; s.BreakNudgeIntervalMinutes = 10; });
            var now = new DateTime(2026, 9, 25, 20, 0, 0);
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => now };
            var shown = new List<ToastRequest>();
            var closed = new List<ToastRequest>();
            vm.ToastRequested += shown.Add;
            vm.ToastCloseRequested += closed.Add;
            vm.LoadIssue(CreateLongIssue());
            vm.SetUserPresent(true);
            vm.OnSessionTick(null, EventArgs.Empty);

            for (int i = 0; i < 61; i++)
            {
                now = now.AddSeconds(10);
                vm.NoteReaderInput();
                vm.OnSessionTick(null, EventArgs.Empty);
            }

            var nudge = Assert.Single(shown, t => t.Title == "Time for a break");
            var action = Assert.Single(nudge.Actions!);
            Assert.Equal("Snooze 10 min", action.Label);

            action.Command.Execute(null);

            Assert.Same(nudge, Assert.Single(closed));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Nudge_IsOffByDefault_AndNeverFiresWhileTheUserIsAway()
    {
        try
        {
            var now = new DateTime(2026, 9, 25, 20, 0, 0);
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => now };
            var shown = new List<ToastRequest>();
            vm.ToastRequested += shown.Add;
            vm.LoadIssue(CreateLongIssue());
            vm.SetUserPresent(true);
            for (int i = 0; i < 200; i++)
            {
                now = now.AddSeconds(10);
                vm.NoteReaderInput();
                vm.OnSessionTick(null, EventArgs.Empty);
            }

            Assert.DoesNotContain(shown, t => t.Title == "Time for a break");

            SetComfortSettings(s => { s.BreakNudgesEnabled = true; s.BreakNudgeIntervalMinutes = 10; });
            vm.RefreshDisplaySettings();
            vm.SetUserPresent(false);
            for (int i = 0; i < 200; i++)
            {
                now = now.AddSeconds(10);
                vm.OnSessionTick(null, EventArgs.Empty);
            }

            Assert.DoesNotContain(shown, t => t.Title == "Time for a break");
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Nudge_AnOpenToastIsClosedWhenTheReaderIsLeft()
    {
        try
        {
            SetComfortSettings(s => { s.BreakNudgesEnabled = true; s.BreakNudgeIntervalMinutes = 10; });
            var now = new DateTime(2026, 9, 25, 20, 0, 0);
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => now };
            var closed = new List<ToastRequest>();
            vm.ToastCloseRequested += closed.Add;
            vm.LoadIssue(CreateLongIssue());
            vm.SetUserPresent(true);
            vm.OnSessionTick(null, EventArgs.Empty);
            for (int i = 0; i < 61; i++)
            {
                now = now.AddSeconds(10);
                vm.NoteReaderInput();
                vm.OnSessionTick(null, EventArgs.Empty);
            }

            vm.GoBackCommand.Execute(null);

            Assert.Single(closed);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void WarmShift_FollowsTheSchedule_AndTheToggleForcesItForTheVisit()
    {
        try
        {
            SetComfortSettings(s => { s.WarmShiftEnabled = true; s.WarmShiftStartMinutes = 21 * 60; s.WarmShiftEndMinutes = 7 * 60; s.WarmShiftStrength = 50; });
            var now = new DateTime(2026, 9, 25, 22, 0, 0);
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => now };
            var toasts = new List<ToastRequest>();
            vm.ToastRequested += toasts.Add;
            vm.LoadIssue(CreateLongIssue());
            Assert.Equal(0.5, vm.Warmth, 6);

            now = new DateTime(2026, 9, 26, 12, 0, 0);
            vm.OnSessionTick(null, EventArgs.Empty);
            Assert.Equal(0, vm.Warmth);

            vm.ToggleWarmShiftCommand.Execute(null);
            Assert.Equal(0.5, vm.Warmth, 6);
            Assert.Equal("Warm tint on", toasts[^1].Title);

            vm.ToggleWarmShiftCommand.Execute(null);
            Assert.Equal(0, vm.Warmth);
            Assert.Equal("Warm tint off", toasts[^1].Title);

            vm.ToggleWarmShiftCommand.Execute(null);
            vm.GoBackCommand.Execute(null);
            Assert.Equal(0, vm.Warmth);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void WarmShift_IsOffByDefault()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => new DateTime(2026, 9, 25, 23, 0, 0) };
            vm.LoadIssue(CreateLongIssue());

            Assert.Equal(0, vm.Warmth);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void WarmShift_ASessionProfileCanSwitchItOnAndSetItsStrength()
    {
        try
        {
            int profile = CreateProfile("Cosy", new ReaderProfileState(WarmShiftEnabled: true, WarmShiftStrength: 80));
            SetComfortSettings(s => { s.WarmShiftStartMinutes = 0; s.WarmShiftEndMinutes = 1439; });
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NowProvider = () => new DateTime(2026, 9, 25, 12, 0, 0) };
            vm.LoadIssue(CreateLongIssue());
            Assert.Equal(0, vm.Warmth);

            vm.ApplySessionProfile(profile, "Cosy");

            Assert.Equal(0.8, vm.Warmth, 6);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public async Task CopyPage_HandsTheDecodedPageToTheClipboard_AndToasts()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            Avalonia.Media.Imaging.Bitmap? copied = null;
            vm.BitmapClipboardWriter = bitmap =>
            {
                copied = bitmap;
                return Task.FromResult(true);
            };
            var toasts = new List<ToastRequest>();
            vm.ToastRequested += toasts.Add;
            vm.LoadIssue(CreateLongIssue());

            await vm.CopyPageCommand.ExecuteAsync(null);

            Assert.NotNull(copied);
            Assert.Equal(64, copied!.PixelSize.Width);
            Assert.Equal(96, copied.PixelSize.Height);
            var toast = Assert.Single(toasts);
            Assert.Equal("Page copied", toast.Title);
            Assert.Equal("Page 1", toast.Message);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public async Task CopyPage_ReportsAnError_WhenTheClipboardIsUnavailable()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { }) { BitmapClipboardWriter = _ => Task.FromResult(false) };
            var toasts = new List<ToastRequest>();
            vm.ToastRequested += toasts.Add;
            vm.LoadIssue(CreateLongIssue());

            await vm.CopyPageCommand.ExecuteAsync(null);

            Assert.Equal(ToastSeverity.Error, Assert.Single(toasts).Severity);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public async Task CopyWhatYouSee_CopiesTheStitchedSpreadWhenAPairIsShowing_AndThePageOtherwise()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var sizes = new List<Avalonia.PixelSize>();
        var titles = new List<string>();
        vm.BitmapClipboardWriter = bitmap =>
        {
            sizes.Add(bitmap.PixelSize);
            return Task.FromResult(true);
        };
        vm.ToastRequested += t => titles.Add(t.Title);
        vm.LoadIssue(_issue3Id);

        await vm.CopyWhatYouSeeCommand.ExecuteAsync(null);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);
        Assert.True(vm.IsSpreadShowing);
        await vm.CopyWhatYouSeeCommand.ExecuteAsync(null);
        await vm.CopyPageCommand.ExecuteAsync(null);

        Assert.Equal(new Avalonia.PixelSize(64, 96), sizes[0]);
        Assert.Equal(new Avalonia.PixelSize(128, 96), sizes[1]);
        Assert.Equal(new Avalonia.PixelSize(64, 96), sizes[2]);
        Assert.Equal(["Page copied", "Spread copied", "Page copied"], titles);
    }

    [Fact]
    public void ContextMenu_OffersSpreadItemsOnlyWhileASpreadIsShowing()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        var builder = new ReaderPageContextMenuBuilder(vm);

        var solo = builder.Build(null)!.Select(e => e.Header).ToList();
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);
        var paired = builder.Build(null)!.Select(e => e.Header).ToList();

        Assert.Contains("Copy Page", solo);
        Assert.DoesNotContain("Copy Spread", solo);
        Assert.DoesNotContain("Save Spread as PNG…", solo);
        Assert.Contains("Copy Spread", paired);
        Assert.Contains("Save Spread as PNG…", paired);
        Assert.Contains("Save Spread as JPEG…", paired);
        Assert.Contains("Save Page as PNG…", paired);
    }

    [Fact]
    public void Palette_OffersTheComfortAndCopyEntries()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            var titles = vm.BuildPaletteEntries().Select(e => e.Title).ToList();

            Assert.Contains("Copy page", titles);
            Assert.Contains("Toggle reading stats", titles);
            Assert.Contains("Toggle warm tint", titles);
            Assert.DoesNotContain("Copy spread", titles);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    private static int CreateProfile(string name, ReaderProfileState state) =>
        new WorkspaceService().Create(WorkspaceScreen.Reader, name, ReaderProfileStateJson.Serialize(state)).Id;

    private void PointSeriesAtProfile(int? profileId)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.Series.Find(_seriesId)!.ReaderProfileId = profileId;
        context.SaveChanges();
    }

    [Fact]
    public void Load_AppliesTheSeriesProfile_UnderTheSeriesAndIssueOverrides()
    {
        try
        {
            int profile = CreateProfile("Night", new ReaderProfileState(FitMode: ImageFitMode.FitHeight, Brightness: 10, ImageBackgroundMode: ImageBackgroundMode.Color, BackgroundColor: "#101010", PageMarginEnabled: true, PageMarginPercentWidth: 0.2));
            PointSeriesAtProfile(profile);
            var vm = new ReaderScreenViewModel(goBack: () => { });

            vm.LoadIssue(CreateLongIssue());

            Assert.Equal("Night", vm.ActiveProfileName);
            Assert.Equal(ImageFitMode.FitHeight, vm.FitMode);
            Assert.Equal(10, vm.Brightness);
            Assert.Equal(0.8, vm.PageMarginMultiplier, 3);

            using (var context = PaperbunkrDb.CreateContext())
            {
                context.Series.Find(_seriesId)!.PageFitModeOverride = ImageFitMode.FitWidth;
                context.SaveChanges();
            }

            vm.LoadIssue(vm.LoadedIssue!.Id);
            Assert.Equal(ImageFitMode.FitWidth, vm.FitMode);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void SessionProfile_WinsOverSeriesOverrides_WithoutWritingAnyRow()
    {
        try
        {
            int profile = CreateProfile("Webtoon-ish", new ReaderProfileState(FitMode: ImageFitMode.FitHeight, Brightness: 12, Contrast: -4));
            using (var context = PaperbunkrDb.CreateContext())
            {
                context.Series.Find(_seriesId)!.PageFitModeOverride = ImageFitMode.FitWidth;
                context.SaveChanges();
            }

            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            Assert.Equal(ImageFitMode.FitWidth, vm.FitMode);

            vm.ApplySessionProfile(profile, "Webtoon-ish");

            Assert.Equal(ImageFitMode.FitHeight, vm.FitMode);
            Assert.Equal(12, vm.Brightness);
            Assert.Equal(-4, vm.Contrast);
            Assert.Equal("Webtoon-ish", vm.ActiveProfileName);
            using var context2 = PaperbunkrDb.CreateContext();
            var issue = context2.Issues.Find(vm.LoadedIssue!.Id)!;
            Assert.Null(issue.PageFitModeOverride);
            Assert.Null(issue.BrightnessOverride);
            Assert.Null(issue.ContrastOverride);
            Assert.Equal(ImageFitMode.FitWidth, context2.Series.Find(_seriesId)!.PageFitModeOverride);
            Assert.Null(context2.Series.Find(_seriesId)!.ReaderProfileId);
            Assert.Null(context2.GetOrCreateAppSettings().DefaultReaderProfileId);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void SessionProfile_SurvivesLoadingAnotherIssue_AndIsClearedByGoBack()
    {
        try
        {
            int profile = CreateProfile("Night", new ReaderProfileState(Brightness: 15));
            bool wentBack = false;
            var vm = new ReaderScreenViewModel(goBack: () => wentBack = true);
            vm.LoadIssue(CreateLongIssue());
            vm.ApplySessionProfile(profile, "Night");

            vm.LoadIssue(_issue1Id);
            Assert.Equal("Night", vm.ActiveProfileName);
            Assert.Equal(15, vm.Brightness);

            vm.GoBackCommand.Execute(null);
            Assert.True(wentBack);

            vm.LoadIssue(_issue1Id);
            Assert.Equal("Standard", vm.ActiveProfileName);
            Assert.Equal(0, vm.Brightness);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void StandardSession_IgnoresTheSeriesPointer_AndRestoresPlainValues()
    {
        try
        {
            int profile = CreateProfile("Night", new ReaderProfileState(Brightness: 15));
            PointSeriesAtProfile(profile);
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            Assert.Equal(15, vm.Brightness);

            vm.ApplySessionProfile(ReaderProfileSelector.StandardSessionId, "Standard");

            Assert.Equal("Standard", vm.ActiveProfileName);
            Assert.Equal(0, vm.Brightness);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ManualAdjustment_AfterASwitch_StillWritesTheIssueOverride_AsADeltaOverTheProfile()
    {
        try
        {
            int profile = CreateProfile("Night", new ReaderProfileState(Brightness: 10));
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.ApplySessionProfile(profile, "Night");

            vm.Brightness = 25;

            using var context = PaperbunkrDb.CreateContext();
            Assert.Equal(15f, context.Issues.Find(vm.LoadedIssue!.Id)!.BrightnessOverride);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void SessionProfile_TapZoneChange_ShowsTheZonesBriefly_AndToasts()
    {
        try
        {
            int profile = CreateProfile("Zoned", new ReaderProfileState(PagedTapZoneLayout: TapZoneLayout.LShaped));
            var vm = new ReaderScreenViewModel(goBack: () => { });
            var toasts = new List<ToastRequest>();
            vm.ToastRequested += toasts.Add;
            vm.LoadIssue(CreateLongIssue());

            vm.ApplySessionProfile(profile, "Zoned");

            Assert.Equal(TapZoneLayout.LShaped, vm.PagedTapZoneLayout);
            Assert.True(vm.IsTapZoneFlashVisible);
            Assert.Equal("Profile: Zoned", Assert.Single(toasts).Title);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextProfile_CyclesStandardThenEachProfile_ThenBackToStandard()
    {
        try
        {
            new WorkspaceService().EnsureBuiltInsSeeded();
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            var seen = new List<string>();

            for (int i = 0; i < 5; i++)
            {
                vm.NextProfileCommand.Execute(null);
                seen.Add(vm.ActiveProfileName);
            }

            Assert.Equal(["Manga night", "Webtoon", "Tablet", "Standard", "Manga night"], seen);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void SaveCurrentAsProfile_CapturesTheLiveLook_AndSwitchesToIt()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.FitMode = ImageFitMode.FitHeight;
            vm.Brightness = 7;

            vm.SaveCurrentAsProfileNamed("Mine");

            Assert.Equal("Mine", vm.ActiveProfileName);
            Assert.True(vm.CanUpdateActiveProfile);
            var row = Assert.Single(new WorkspaceService().List(WorkspaceScreen.Reader), r => r.Name == "Mine");
            var state = ReaderProfileStateJson.Deserialize(row.StateJson);
            Assert.Equal(ImageFitMode.FitHeight, state.FitMode);
            Assert.Equal(7, state.Brightness);
            Assert.NotNull(state.ImageBackgroundMode);
            Assert.NotNull(state.PagedTapZoneLayout);

            vm.Brightness = 9;
            vm.SaveCurrentAsProfileNamed("mine");
            Assert.Single(new WorkspaceService().List(WorkspaceScreen.Reader), r => r.Name == "Mine");
            Assert.Equal(9, ReaderProfileStateJson.Deserialize(new WorkspaceService().List(WorkspaceScreen.Reader).Single(r => r.Name == "Mine").StateJson).Brightness);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void UpdateActiveProfile_IsOnlyForUserProfiles()
    {
        try
        {
            new WorkspaceService().EnsureBuiltInsSeeded();
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.NextProfileCommand.Execute(null);
            Assert.False(vm.CanUpdateActiveProfile);

            vm.Brightness = 33;
            vm.UpdateActiveProfileCommand.Execute(null);

            var builtIn = new WorkspaceService().List(WorkspaceScreen.Reader).First(r => r.Name == vm.ActiveProfileName);
            Assert.NotEqual(33, ReaderProfileStateJson.Deserialize(builtIn.StateJson).Brightness);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void UseProfileForSeries_AndAsDefault_WriteThePointers_AndClearSeriesProfileRemovesIt()
    {
        try
        {
            int profile = CreateProfile("Night", new ReaderProfileState(Brightness: 15));
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.ApplySessionProfile(profile, "Night");

            vm.UseProfileForSeriesCommand.Execute(null);
            vm.UseProfileAsDefaultCommand.Execute(null);

            Assert.True(vm.HasSeriesProfile);
            using (var context = PaperbunkrDb.CreateContext())
            {
                Assert.Equal(profile, context.Series.Find(_seriesId)!.ReaderProfileId);
                Assert.Equal(profile, context.GetOrCreateAppSettings().DefaultReaderProfileId);
            }

            vm.ClearSeriesProfileCommand.Execute(null);

            Assert.False(vm.HasSeriesProfile);
            using (var context = PaperbunkrDb.CreateContext())
            {
                Assert.Null(context.Series.Find(_seriesId)!.ReaderProfileId);
            }
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void DefaultProfile_AppliesToASeriesWithNoPointer()
    {
        try
        {
            int profile = CreateProfile("Night", new ReaderProfileState(Brightness: 15));
            using (var context = PaperbunkrDb.CreateContext())
            {
                context.GetOrCreateAppSettings().DefaultReaderProfileId = profile;
                context.SaveChanges();
            }

            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            Assert.Equal("Night", vm.ActiveProfileName);
            Assert.Equal(15, vm.Brightness);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void DeletedProfilePointer_FallsBackToPlainSettings()
    {
        try
        {
            PointSeriesAtProfile(9999);
            var vm = new ReaderScreenViewModel(goBack: () => { });

            vm.LoadIssue(CreateLongIssue());

            Assert.Equal("Standard", vm.ActiveProfileName);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ProfileList_HoldsStandardFirst_AndMarksTheActiveOne()
    {
        try
        {
            new WorkspaceService().EnsureBuiltInsSeeded();
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            Assert.Equal(["Standard", "Manga night", "Webtoon", "Tablet"], vm.Profiles.Select(r => r.Name));
            Assert.True(vm.Profiles[0].IsActive);

            vm.Profiles[2].SelectCommand.Execute(null);

            Assert.Equal("Webtoon", vm.ActiveProfileName);
            Assert.True(vm.Profiles[2].IsActive);
            Assert.False(vm.Profiles[0].IsActive);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextProfile_IsARegisteredRemappableCommand()
    {
        var command = Assert.Single(InputActions.Core, i => i.Id == InputActionIds.NextProfile);
        Assert.Equal([InputBinding.ForKey(Key.P)], command.Defaults);
    }

    [Fact]
    public void Palette_GoToPage_JumpsThroughTheJumpPath_AndShowsTheBackChip()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.Palette.OpenGoToPage();
            vm.Palette.Query = "page 11";
            vm.Palette.ExecuteSelectedCommand.Execute(null);
            TestDispatcher.Drain();

            Assert.False(vm.Palette.IsOpen);
            Assert.Equal("PAGE 11 / 12", vm.PageLabel);
            Assert.True(vm.HasJumpBack);
            Assert.Equal("Back to page 1", vm.JumpBackLabel);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Palette_EntriesCoverTheReadingActions_WithCurrentShortcuts()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            var entries = vm.BuildPaletteEntries();

            Assert.Contains(entries, e => e.Title == "Toggle fullscreen" && e.Shortcut == "F");
            Assert.Contains(entries, e => e.Title == "Next page" && e.Shortcut == "PageDown");
            Assert.Contains(entries, e => e.Title == "Show tap zones");
            Assert.Contains(entries, e => e.Title == "Rate this issue…");
            Assert.Contains(entries, e => e.Title == "Go to page…");
            Assert.Contains(entries, e => e.Title.StartsWith("Reading mode: Right to Left"));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Palette_ToggleCommandPalette_OpensAndCloses()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.ToggleCommandPaletteCommand.Execute(null);
            Assert.True(vm.Palette.IsOpen);
            vm.ToggleCommandPaletteCommand.Execute(null);
            Assert.False(vm.Palette.IsOpen);

            vm.OpenGoToPageCommand.Execute(null);
            Assert.True(vm.Palette.IsGoToPageMode);
            vm.OpenGoToPageCommand.Execute(null);
            Assert.False(vm.Palette.IsOpen);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void PaletteAndGoToPage_AreRegisteredRemappableCommands()
    {
        var palette = Assert.Single(InputActions.Core, i => i.Id == InputActionIds.CommandPalette);
        Assert.Contains(InputBinding.ForKey(Key.K, KeyModifiers.Control), palette.Defaults);
        var goTo = Assert.Single(InputActions.Core, i => i.Id == InputActionIds.GoToPage);
        Assert.Equal([InputBinding.ForKey(Key.G, KeyModifiers.Control)], goTo.Defaults);
    }

    [Fact]
    public void Load_ReadsTheDefaultInputSettings()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            Assert.True(vm.ExtraMouseButtonsTurnPages);
            Assert.True(vm.TapZonesForMouse);
            Assert.Equal(TapZoneLayout.Default, vm.PagedTapZoneLayout);
            Assert.Equal(TapZoneLayout.Disabled, vm.ContinuousTapZoneLayout);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void RefreshDisplaySettings_PicksUpTapZoneChangesMadeInPreferences()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            using (var context = PaperbunkrDb.CreateContext())
            {
                var settings = context.GetOrCreateAppSettings();
                settings.PagedTapZoneLayout = TapZoneLayout.Edge;
                settings.PagedTapZoneInvert = TapZoneInvert.Horizontal;
                settings.ExtraMouseButtonsTurnPages = false;
                context.SaveChanges();
            }

            vm.RefreshDisplaySettings();

            Assert.Equal(TapZoneLayout.Edge, vm.PagedTapZoneLayout);
            Assert.Equal(TapZoneInvert.Horizontal, vm.PagedTapZoneInvert);
            Assert.False(vm.ExtraMouseButtonsTurnPages);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ShowTapZoneFlash_ShowsTheActiveLayout_AndExpires()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            vm.ShowTapZoneFlash();

            Assert.True(vm.IsTapZoneFlashVisible);
            Assert.Equal(vm.PagedTapZoneLayout, vm.TapZoneFlashLayout);

            vm.OnTapZoneFlashExpired(null, EventArgs.Empty);

            Assert.False(vm.IsTapZoneFlashVisible);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    private static void TagPages(int issueId, PageType type, params int[] pages)
    {
        using var context = PaperbunkrDb.CreateContext();
        foreach (int page in pages)
        {
            context.IssuePages.Add(new IssuePage { IssueId = issueId, PageNumber = page, PageType = type });
        }

        context.SaveChanges();
    }

    private static void SetSkipSettings(bool deleted, bool advertisements)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.SkipDeletedPages = deleted;
        settings.SkipAdvertisementPages = advertisements;
        context.SaveChanges();
    }

    private ReaderScreenViewModel OpenLongIssueWithTags(PageType type, params int[] pages)
    {
        int issueId = CreateLongIssue();
        TagPages(issueId, type, pages);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(issueId);
        return vm;
    }

    [Fact]
    public void NextPage_SkipsADeletedPage_ByDefault_AndShowsTheHint()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 1);

            vm.NextPageCommand.Execute(null);

            Assert.Equal("PAGE 3 / 12", vm.PageLabel);
            Assert.True(vm.HasSkippedPagesHint);
            Assert.Equal("Skipped 1 page", vm.SkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextPage_SkipsARunOfDeletedPages_AndCountsThem()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 1, 2, 3);

            vm.NextPageCommand.Execute(null);

            Assert.Equal("PAGE 5 / 12", vm.PageLabel);
            Assert.Equal("Skipped 3 pages", vm.SkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextPage_DoesNotSkipAdvertisements_ByDefault()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Advertisement, 1);

            vm.NextPageCommand.Execute(null);

            Assert.Equal("PAGE 2 / 12", vm.PageLabel);
            Assert.False(vm.HasSkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextPage_SkipsAdvertisements_WhenTheSettingIsOn()
    {
        try
        {
            SetSkipSettings(deleted: true, advertisements: true);
            var vm = OpenLongIssueWithTags(PageType.Advertisement, 1);

            vm.NextPageCommand.Execute(null);

            Assert.Equal("PAGE 3 / 12", vm.PageLabel);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextPage_DeletedSkippingOff_LandsOnTheDeletedPage()
    {
        try
        {
            SetSkipSettings(deleted: false, advertisements: false);
            var vm = OpenLongIssueWithTags(PageType.Deleted, 1);

            vm.NextPageCommand.Execute(null);

            Assert.Equal("PAGE 2 / 12", vm.PageLabel);
            Assert.False(vm.HasSkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void PreviousPage_SkipsBackwardOverDeletedPages()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 3);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[4]);
            Assert.Equal("PAGE 5 / 12", vm.PageLabel);

            vm.PreviousPageCommand.Execute(null);

            Assert.Equal("PAGE 3 / 12", vm.PageLabel);
            Assert.Equal("Skipped 1 page", vm.SkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void NextPage_EveryPageAheadSkippable_ShowsTheEndCard_AndStaysPut()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 10, 11);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[9]);

            vm.NextPageCommand.Execute(null);

            Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
            Assert.Equal("PAGE 10 / 12", vm.PageLabel);
            Assert.False(vm.HasSkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void PreviousPage_EveryPageBehindSkippable_DoesNotMove()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 0, 1);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);

            vm.PreviousPageCommand.Execute(null);

            Assert.Equal("PAGE 3 / 12", vm.PageLabel);
            Assert.False(vm.HasSkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ThumbnailJump_LandsOnASkippablePage_WithoutSkipping()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 3);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[3]);

            Assert.Equal("PAGE 4 / 12", vm.PageLabel);
            Assert.False(vm.HasSkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void SkippedPagesHint_ClearsOnExpiry_AndOnTheNextPageTurn()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 1, 5);

            vm.NextPageCommand.Execute(null);
            Assert.True(vm.HasSkippedPagesHint);
            vm.OnSkippedPagesHintExpired(null, EventArgs.Empty);
            Assert.False(vm.HasSkippedPagesHint);
            Assert.Null(vm.SkippedPagesHint);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[0]);
            vm.NextPageCommand.Execute(null);
            Assert.True(vm.HasSkippedPagesHint);
            vm.NextPageCommand.Execute(null);
            Assert.False(vm.HasSkippedPagesHint);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void RetaggingAPage_TakesEffectOnTheNextTurn_WithoutReloading()
    {
        try
        {
            var vm = OpenLongIssueWithTags(PageType.Deleted, 9);

            vm.SetPageTypeDeletedCommand.Execute(vm.Thumbnails[1]);
            vm.NextPageCommand.Execute(null);

            Assert.Equal("PAGE 3 / 12", vm.PageLabel);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    private static int CountCollectionChanges(ReaderScreenViewModel vm, Action action)
    {
        int changes = 0;
        void Handler(object? s, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => changes++;
        vm.Thumbnails.CollectionChanged += Handler;
        try
        {
            action();
        }
        finally
        {
            vm.Thumbnails.CollectionChanged -= Handler;
        }

        return changes;
    }

    private static void AssertExactlyOneSelected(ReaderScreenViewModel vm, int expectedIndex)
    {
        for (int i = 0; i < vm.Thumbnails.Count; i++)
        {
            Assert.Equal(i == expectedIndex, vm.Thumbnails[i].IsSelected);
        }
    }

    [Fact]
    public void PageTurn_ReplacesAtMostTwoThumbnails_AndKeepsExactlyOneSelected()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            int changes = CountCollectionChanges(vm, () => vm.NextPageCommand.Execute(null));

            Assert.InRange(changes, 1, 2);
            AssertExactlyOneSelected(vm, 1);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ContinuousBoundary_ReplacesAtMostTwoThumbnails()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

            int changes = CountCollectionChanges(vm, () => vm.CurrentContinuousPageIndex = 4);

            Assert.InRange(changes, 1, 2);
            AssertExactlyOneSelected(vm, 4);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void ThumbnailJump_ReplacesAtMostTwoThumbnails()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());

            int changes = CountCollectionChanges(vm, () => vm.SelectThumbnailCommand.Execute(vm.Thumbnails[9]));

            Assert.InRange(changes, 1, 2);
            AssertExactlyOneSelected(vm, 9);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    private static void PumpUntil(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++)
        {
            TestDispatcher.Drain();
            if (!condition())
            {
                Thread.Sleep(15);
            }
        }
    }

    [Fact]
    public void DebouncedPositionSave_WritesOffTheUiThread_AndCompletesBackOnIt()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

            int callingThread = Environment.CurrentManagedThreadId;
            var writes = new System.Collections.Concurrent.ConcurrentQueue<(int Issue, int Value, int Thread)>();
            vm.PositionWriter = (issue, value) => writes.Enqueue((issue, value, Environment.CurrentManagedThreadId));

            vm.CurrentContinuousPageIndex = 3;
            vm.FlushPendingPositionSaveInBackground();
            PumpUntil(() => !vm.PositionSaveInFlight && !writes.IsEmpty);

            var write = Assert.Single(writes);
            Assert.Equal(3, write.Value);
            Assert.NotEqual(callingThread, write.Thread);
            Assert.False(vm.PositionSaveInFlight);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void DebouncedPositionSave_WhileAWriteIsRunning_CoalescesToTheNewestPosition()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(CreateLongIssue());
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

            using var gate = new ManualResetEventSlim(false);
            using var started = new ManualResetEventSlim(false);
            var values = new System.Collections.Concurrent.ConcurrentQueue<int>();
            vm.PositionWriter = (_, value) =>
            {
                values.Enqueue(value);
                started.Set();
                gate.Wait(TimeSpan.FromSeconds(5));
            };

            vm.CurrentContinuousPageIndex = 2;
            vm.FlushPendingPositionSaveInBackground();
            Assert.True(started.Wait(TimeSpan.FromSeconds(5)));

            vm.CurrentContinuousPageIndex = 3;
            vm.FlushPendingPositionSaveInBackground();
            vm.CurrentContinuousPageIndex = 5;
            vm.FlushPendingPositionSaveInBackground();
            Assert.Single(values);

            gate.Set();
            PumpUntil(() => values.Count >= 2 && !vm.PositionSaveInFlight);

            Assert.Equal(new[] { 2, 5 }, values.ToArray());
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void DebouncedPositionSave_AtTheStoryEnd_StoresTheLastPage()
    {
        try
        {
            int issueId = CreateLongIssue();
            TagPages(issueId, PageType.Advertisement, 10, 11);
            var vm = new ReaderScreenViewModel(goBack: () => { });
            vm.LoadIssue(issueId);
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
            var values = new System.Collections.Concurrent.ConcurrentQueue<int>();
            vm.PositionWriter = (_, value) => values.Enqueue(value);

            vm.CurrentContinuousPageIndex = 9;
            vm.FlushPendingPositionSaveInBackground();
            PumpUntil(() => !vm.PositionSaveInFlight && !values.IsEmpty);

            Assert.Equal(11, Assert.Single(values));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void SynchronousFlush_StillWritesImmediately()
    {
        try
        {
            var vm = new ReaderScreenViewModel(goBack: () => { });
            int issueId = CreateLongIssue();
            vm.LoadIssue(issueId);
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

            vm.CurrentContinuousPageIndex = 6;
            vm.FlushPendingPositionSave();

            Assert.Equal(6, PersistedLastPageRead(issueId));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    private int CreateLongIssueBeforeIssue2()
    {
        _longIssuePath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_vm_long_{Guid.NewGuid():N}.cbz");
        CbzFixture.Create(_longIssuePath, pageCount: 12);
        using var context = PaperbunkrDb.CreateContext();
        var issue = new Issue { SeriesId = _seriesId, Number = "1.5", FilePath = _longIssuePath };
        context.Issues.Add(issue);
        context.SaveChanges();
        return issue.Id;
    }

    private static void SetPreOpenNextIssue(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().PreOpenNextIssue = value;
        context.SaveChanges();
    }

    private static Services.Reader.NextIssueStager NewStager(Func<string, int?, Services.Reader.ReaderImagePipeline?>? open = null) =>
        new((int issueId, int? seriesId, int? listId, int? eventId) =>
            ReaderScreenViewModel.ResolveStagingTarget(issueId, seriesId, listId, eventId), open);

    [Fact]
    public async Task Staging_ShortIssue_StagesTheNextIssueOnLoad()
    {
        using var stager = NewStager();
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };

        vm.LoadIssue(_issue1Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal(_issue2Id, stager.StagedIssueId);
    }

    [Fact]
    public async Task Staging_LongIssue_OnlyInTheLastThreePages_AndDropsWhenReadingBackOut()
    {
        try
        {
            using var stager = NewStager();
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };

            vm.LoadIssue(CreateLongIssueBeforeIssue2());
            await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
            Assert.False(stager.HasStaged);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[8]);
            await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
            Assert.False(stager.HasStaged);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[9]);
            await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
            Assert.Equal(_issue2Id, stager.StagedIssueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);
            Assert.False(stager.HasStaged);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public async Task Staging_ContinuousScroll_StagesAtTheEndToo()
    {
        try
        {
            using var stager = NewStager();
            var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };
            vm.LoadIssue(CreateLongIssueBeforeIssue2());
            vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
            await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
            Assert.False(stager.HasStaged);

            vm.CurrentContinuousPageIndex = 10;
            await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));

            Assert.Equal(_issue2Id, stager.StagedIssueId);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public async Task Load_OfTheStagedIssue_AdoptsTheStagedPipeline()
    {
        Services.Reader.ReaderImagePipeline? opened = null;
        using var stager = NewStager((path, limit) => opened = Services.Reader.ReaderImagePipeline.TryOpen(path, limit));
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };
        vm.LoadIssue(_issue1Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
        Assert.NotNull(opened);

        vm.LoadIssue(_issue2Id);

        Assert.Same(opened, vm.Decoder);
        Assert.True(opened!.RecordStats);
        Assert.False(stager.HasStaged);
    }

    [Fact]
    public async Task Load_OfAnotherIssue_DiscardsTheStagedPipeline()
    {
        Services.Reader.ReaderImagePipeline? opened = null;
        using var stager = NewStager((path, limit) => opened = Services.Reader.ReaderImagePipeline.TryOpen(path, limit));
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };
        vm.LoadIssue(_issue1Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));

        vm.LoadIssue(_issue3Id);

        Assert.False(stager.HasStaged);
        Assert.NotSame(opened, vm.Decoder);
    }

    [Fact]
    public async Task PreOpenNextIssueOff_NeverStages()
    {
        SetPreOpenNextIssue(false);
        using var stager = NewStager();
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };

        vm.LoadIssue(_issue1Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));

        Assert.False(stager.HasStaged);
    }

    [Fact]
    public async Task TurningThePreOpenSettingOff_WhileReading_DropsTheStagedIssue()
    {
        using var stager = NewStager();
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };
        vm.LoadIssue(_issue1Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(stager.HasStaged);

        SetPreOpenNextIssue(false);
        vm.RefreshDisplaySettings();

        Assert.False(stager.HasStaged);
    }

    [Fact]
    public async Task GoingBack_DiscardsTheStagedIssue()
    {
        using var stager = NewStager();
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };
        vm.LoadIssue(_issue1Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(stager.HasStaged);

        vm.GoBackCommand.Execute(null);

        Assert.False(stager.HasStaged);
    }

    [Fact]
    public async Task TheLastIssueOfASeries_HasNothingToStage()
    {
        using var stager = NewStager();
        var vm = new ReaderScreenViewModel(goBack: () => { }) { NextIssueStager = stager };

        vm.LoadIssue(_issue2Id);
        await stager.PendingWork.WaitAsync(TimeSpan.FromSeconds(60));

        Assert.False(stager.HasStaged);
    }

    [Fact]
    public void WithoutAStager_NothingIsStagedAndNothingBreaks()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);

        Assert.Null(vm.NextIssueStager);
    }

    private static System.Collections.Generic.List<PageReport> Reports()
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.PageReports.OrderBy(r => r.PageNumber).ToList();
    }

    [Fact]
    public void ReportBadPage_OpensThePickerForTheCurrentPage_AndWritesNothingYet()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);

        vm.ReportBadPageCommand.Execute(null);

        Assert.True(vm.IsReportPickerOpen);
        Assert.Equal("Report page 2", vm.ReportPickerTitle);
        Assert.Empty(Reports());
    }

    [Fact]
    public void ReportBadPage_FromAThumbnail_TargetsThatPage()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ReportBadPageCommand.Execute(vm.Thumbnails[2]);

        Assert.Equal("Report page 3", vm.ReportPickerTitle);
    }

    [Fact]
    public void ChoosingAReason_WritesTheReport_ClosesThePicker_AndShowsTheUndoChip()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ReportBadPageCommand.Execute(vm.Thumbnails[1]);

        vm.ReportPageReasonCommand.Execute(PageReportReason.Blank);

        var report = Assert.Single(Reports());
        Assert.Equal(_issue1Id, report.IssueId);
        Assert.Equal(1, report.PageNumber);
        Assert.Equal(PageReportReason.Blank, report.Reason);
        Assert.False(vm.IsReportPickerOpen);
        Assert.True(vm.HasPageReportChip);
        Assert.Equal("Reported page 2", vm.PageReportChipLabel);
    }

    [Fact]
    public void CancellingThePicker_WritesNothing()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ReportBadPageCommand.Execute(null);

        vm.CancelReportPickerCommand.Execute(null);

        Assert.False(vm.IsReportPickerOpen);
        Assert.False(vm.HasPageReportChip);
        Assert.Empty(Reports());
    }

    [Fact]
    public void ReportingTheSamePageTwice_UpdatesTheReason()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ReportBadPageCommand.Execute(null);
        vm.ReportPageReasonCommand.Execute(PageReportReason.Blank);
        vm.ReportBadPageCommand.Execute(null);
        vm.ReportPageReasonCommand.Execute(PageReportReason.Corrupt);

        Assert.Equal(PageReportReason.Corrupt, Assert.Single(Reports()).Reason);
    }

    [Fact]
    public void UndoingAReport_RemovesIt_AndClearsTheChip()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ReportBadPageCommand.Execute(null);
        vm.ReportPageReasonCommand.Execute(PageReportReason.LowRes);

        vm.UndoPageReportCommand.Execute(null);

        Assert.Empty(Reports());
        Assert.False(vm.HasPageReportChip);
    }

    [Fact]
    public void ReportChip_ClearsOnExpiry_WithoutRemovingTheReport()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ReportBadPageCommand.Execute(null);
        vm.ReportPageReasonCommand.Execute(PageReportReason.Other);

        vm.OnPageReportChipExpired(null, EventArgs.Empty);

        Assert.False(vm.HasPageReportChip);
        Assert.Single(Reports());
    }

    [Fact]
    public void ReportPageReason_WithoutAnOpenPicker_DoesNothing()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ReportPageReasonCommand.Execute(PageReportReason.Corrupt);

        Assert.Empty(Reports());
    }

    [Fact]
    public void LoadingAnotherIssue_ClosesAnOpenPickerAndChip()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ReportBadPageCommand.Execute(null);
        vm.ReportPageReasonCommand.Execute(PageReportReason.Blank);
        vm.ReportBadPageCommand.Execute(null);

        vm.LoadIssue(_issue2Id);

        Assert.False(vm.IsReportPickerOpen);
        Assert.False(vm.HasPageReportChip);
    }

    [Fact]
    public void ReportBadPage_IsARegisteredRemappableCommand_BoundToX()
    {
        var command = Assert.Single(InputActions.Core, i => i.Id == InputActionIds.ReportBadPage);
        Assert.Equal([InputBinding.ForKey(Key.X)], command.Defaults);
    }

    private static int? PersistedLastPageRead(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Issues.Find(issueId)!.LastPageRead;
    }

    private ReaderScreenViewModel OpenLongIssueForFinishTests(RecordingReadingEventRecorder recorder, PageType type, int[] taggedPages, out int issueId)
    {
        issueId = CreateLongIssue();
        TagPages(issueId, type, taggedPages);
        var vm = new ReaderScreenViewModel(() => { }, (IInputService?)null, recorder);
        vm.LoadIssue(issueId);
        return vm;
    }

    [Fact]
    public void StoryEnd_BeforeTrailingAds_ReachingItMarksTheIssueRead_AndRecordsFinishedOnce()
    {
        try
        {
            var recorder = new RecordingReadingEventRecorder();
            var vm = OpenLongIssueForFinishTests(recorder, PageType.Advertisement, [10, 11], out int issueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[9]);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[8]);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[9]);

            vm.FlushPendingPositionSave();
            Assert.Equal(11, PersistedLastPageRead(issueId));
            Assert.Single(recorder.Calls, c => c.Kind == "Finished" && c.ItemId == issueId);
            Assert.Equal("PAGE 10 / 12", vm.PageLabel);
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void StoryEnd_NotYetReached_KeepsTheRealPosition()
    {
        try
        {
            var recorder = new RecordingReadingEventRecorder();
            var vm = OpenLongIssueForFinishTests(recorder, PageType.Advertisement, [10, 11], out int issueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[8]);

            vm.FlushPendingPositionSave();
            Assert.Equal(8, PersistedLastPageRead(issueId));
            Assert.DoesNotContain(recorder.Calls, c => c.Kind == "Finished");
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void StoryEnd_IsTheLastPage_WritesTheNormalPosition()
    {
        try
        {
            var recorder = new RecordingReadingEventRecorder();
            var vm = OpenLongIssueForFinishTests(recorder, PageType.Advertisement, [3], out int issueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[11]);

            vm.FlushPendingPositionSave();
            Assert.Equal(11, PersistedLastPageRead(issueId));
            Assert.Single(recorder.Calls, c => c.Kind == "Finished");
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void StoryEnd_MovesWhenAPageIsRetaggedInTheReader()
    {
        try
        {
            var recorder = new RecordingReadingEventRecorder();
            var vm = OpenLongIssueForFinishTests(recorder, PageType.Advertisement, [10, 11], out int issueId);

            vm.SetPageTypeAdvertisementCommand.Execute(vm.Thumbnails[9]);
            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[8]);

            vm.FlushPendingPositionSave();
            Assert.Equal(11, PersistedLastPageRead(issueId));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void StoryEnd_EveryPageTagged_FallsBackToTheLastPage()
    {
        try
        {
            var recorder = new RecordingReadingEventRecorder();
            var vm = OpenLongIssueForFinishTests(recorder, PageType.Deleted, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11], out int issueId);

            vm.SelectThumbnailCommand.Execute(vm.Thumbnails[5]);

            vm.FlushPendingPositionSave();
            Assert.Equal(5, PersistedLastPageRead(issueId));
        }
        finally
        {
            TryDeleteLongIssue();
        }
    }

    [Fact]
    public void Finished_IsRecordedAtTheLastPageOfAShortIssue_UsingTheCeFormula()
    {
        var recorder = new RecordingReadingEventRecorder();
        var vm = new ReaderScreenViewModel(() => { }, (IInputService?)null, recorder);
        vm.LoadIssue(_issue1Id);

        vm.NextPageCommand.Execute(null);
        Assert.DoesNotContain(recorder.Calls, c => c.Kind == "Finished");

        vm.NextPageCommand.Execute(null);
        Assert.Contains(recorder.Calls, c => c.Kind == "Finished" && c.ItemId == _issue1Id);
    }

    [Fact]
    public void ContextStrip_OpenedFromAReadingList_ShowsLabelPositionAndNeighbours()
    {
        int listId = CreateReadingList(_issue1Id, _issue4Id, _issue2Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue4Id, listId);

        Assert.True(vm.HasContextStrip);
        Assert.Equal("Test List \u00b7 2 of 3", vm.ContextStripLabel);
        Assert.True(vm.CanContextStripPrevious);
        Assert.True(vm.CanContextStripNext);
    }

    [Fact]
    public void ContextStrip_NoListAndNoEvent_IsHidden()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        Assert.False(vm.HasContextStrip);
        Assert.Null(vm.ContextStripLabel);
        Assert.False(vm.IsContextStripVisible);
    }

    [Fact]
    public void ContextStrip_FallsBackToStoryEventMembership_WhenNotOpenedFromAList()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var evt = new StoryEvent { Name = "Absolute Universe" };
            evt.Members.Add(new EventMembership { IssueId = _issue1Id, Position = 0 });
            evt.Members.Add(new EventMembership { IssueId = _issue2Id, Position = 1 });
            context.StoryEvents.Add(evt);
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal("Absolute Universe \u00b7 1 of 2", vm.ContextStripLabel);
        Assert.False(vm.CanContextStripPrevious);
        Assert.True(vm.CanContextStripNext);
    }

    [Fact]
    public void ContextStrip_FlashesOnOpen_ThenRidesWithTheChromeOnly()
    {
        int listId = CreateReadingList(_issue1Id, _issue2Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id, listId);
        Assert.False(vm.ShowChrome);
        Assert.True(vm.IsContextStripFlashing);
        Assert.True(vm.IsContextStripVisible);

        vm.OnContextStripFlashTick(null, EventArgs.Empty);
        Assert.False(vm.IsContextStripVisible);

        vm.IsNavigateClusterHovered = true;
        Assert.True(vm.IsContextStripVisible);
    }

    [Fact]
    public void ContextStrip_NextCommand_LoadsTheStripsNeighbour_KeepingTheListAnchor()
    {
        int listId = CreateReadingList(_issue1Id, _issue4Id, _issue2Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, listId);

        vm.ContextStripNextCommand.Execute(null);

        Assert.Contains("Other Series", vm.BreadcrumbSeries);
        Assert.Equal("Test List \u00b7 2 of 3", vm.ContextStripLabel);
    }

    [Fact]
    public void LoadIssue_NoOverrides_UsesSeriesFitDefault_OverGlobal()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.Find(_seriesId)!.PageFitModeOverride = ImageFitMode.BestFit;
            context.Series.Find(_seriesId)!.AutoRotateOverride = true;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(ImageFitMode.BestFit, vm.FitMode);
        Assert.True(vm.AutoRotate);
    }

    [Fact]
    public void LoadIssue_IssueOverride_BeatsSeriesDefault()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.Find(_seriesId)!.PageFitModeOverride = ImageFitMode.BestFit;
            context.Issues.Find(_issue1Id)!.PageFitModeOverride = ImageFitMode.Original;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(ImageFitMode.Original, vm.FitMode);
    }

    [Fact]
    public void SetFitMode_WritesOnlyTheIssue_ApplyToSeries_WritesTheSeriesAndSiblingsInherit()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetFitModeCommand.Execute(ImageFitMode.Fit);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Null(context.Series.Find(_seriesId)!.PageFitModeOverride);
            Assert.Equal(ImageFitMode.Fit, context.Issues.Find(_issue1Id)!.PageFitModeOverride);
        }

        vm.ApplyFitModeToSeriesCommand.Execute(null);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(ImageFitMode.Fit, context.Series.Find(_seriesId)!.PageFitModeOverride);
        }

        var sibling = new ReaderScreenViewModel(goBack: () => { });
        sibling.LoadIssue(_issue2Id);
        Assert.Equal(ImageFitMode.Fit, sibling.FitMode);
    }

    [Fact]
    public void ApplyAutoRotateToSeries_WritesTheCurrentToggleToTheSeries()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleAutoRotateCommand.Execute(null);

        vm.ApplyAutoRotateToSeriesCommand.Execute(null);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(vm.AutoRotate, context.Series.Find(_seriesId)!.AutoRotateOverride);
    }

    [Fact]
    public void SharedElementKey_NullBeforeAnyIssueLoaded_ThenIssueCoverAfterLoadIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        Assert.Null(vm.SharedElementKey);

        vm.LoadIssue(_issue1Id);

        Assert.Equal($"issue-cover:{_issue1Id}", vm.SharedElementKey);
    }

    [Fact]
    public void LoadIssue_RecordsAnOpenedReadingEvent_ThenReachingTheEndRecordsFinished()
    {
        var recorder = new RecordingReadingEventRecorder();
        var vm = new ReaderScreenViewModel(() => { }, (IInputService?)null, recorder);

        vm.LoadIssue(_issue4Id);
        Assert.Contains(recorder.Calls, c => c.Kind == "Opened" && c.ItemId == _issue4Id);

        vm.NextPageCommand.Execute(null);
        Assert.Contains(recorder.Calls, c => c.Kind == "Finished" && c.ItemId == _issue4Id);
    }

    [Fact]
    public void ReachingTheEnd_AsksTheTrackerAutoSyncService_OncePerSession_ForThatSeries()
    {
        var sync = new RecordingTrackerSync();
        var vm = new ReaderScreenViewModel(() => { }, (IInputService?)null, new RecordingReadingEventRecorder(), sync);

        vm.LoadIssue(_issue4Id);
        Assert.Empty(sync.Finished);

        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        var seriesId = Assert.Single(sync.Finished);
        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(context.Issues.Find(_issue4Id)!.SeriesId, seriesId);
    }

    private sealed class RecordingTrackerSync : Paperbunkr.App.Services.ITrackerAutoSyncService
    {
        public event System.Action? RetryQueueChanged { add { } remove { } }
        public readonly System.Collections.Generic.List<int> Finished = new();

        public void Start() { }
        public void Stop() { }
        public System.Collections.Generic.IReadOnlyList<Paperbunkr.App.Services.TrackerRetryQueueItem> GetRetryQueue() => System.Array.Empty<Paperbunkr.App.Services.TrackerRetryQueueItem>();
        public System.Threading.Tasks.Task RetryNowAsync(int retryId) => System.Threading.Tasks.Task.CompletedTask;
        public void DismissRetry(int retryId) { }

        public System.Threading.Tasks.Task OnIssueFinishedInReaderAsync(int seriesId)
        {
            Finished.Add(seriesId);
            return System.Threading.Tasks.Task.CompletedTask;
        }

        public System.Threading.Tasks.Task OnIssuesMarkedReadAsync(System.Collections.Generic.IReadOnlyCollection<int> seriesIds) => System.Threading.Tasks.Task.CompletedTask;

        public System.Threading.Tasks.Task<Paperbunkr.App.Services.TrackerPullResult> PullSeriesAsync(int seriesId) =>
            System.Threading.Tasks.Task.FromResult(Paperbunkr.App.Services.TrackerPullResult.None);
    }

    private sealed class RecordingReadingEventRecorder : IReadingEventRecorder
    {
        public readonly System.Collections.Generic.List<(string Kind, int ItemId)> Calls = new();

        public event System.Action? ReadingEventRecorded;

        public void RecordOpened(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre)
        {
            Calls.Add(("Opened", itemId));
            ReadingEventRecorded?.Invoke();
        }

        public void RecordFinished(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre, int? pagesRead)
        {
            Calls.Add(("Finished", itemId));
            ReadingEventRecorded?.Invoke();
        }

        public void UpdateSessionPages(ReadingItemType itemType, int itemId, int pagesRead)
            => Calls.Add(("SessionPages", itemId));
    }

    [Fact]
    public void NextPage_PastLastPage_LoadsNextIssue_WhenAutoNavigateEnabled()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);

        vm.NextPageCommand.Execute(null);
        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 1 / 2", vm.PageLabel);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void NextPage_AtEndOfSeries_NoOps()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 2 / 2", vm.PageLabel);

        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 2 / 2", vm.PageLabel);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void NextPage_PastLastPage_DoesNotCrossIssues_WhenAutoNavigateDisabled()
    {
        SetAutoNavigateComics(false);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);

        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Contains("#1", vm.IssueTitle);
    }

    private static void SetPromptReviewOnFinish(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().PromptReviewOnFinish = value;
        context.SaveChanges();
    }

    [Fact]
    public void FinishPrompt_FiresWithIssueId_AtEndOfSeries_WhenEnabled()
    {
        SetPromptReviewOnFinish(true);
        var prompted = new List<int>();
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.ReviewPromptRequested += prompted.Add;
        vm.LoadIssue(_issue2Id);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 2 / 2", vm.PageLabel);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(new[] { _issue2Id }, prompted);
    }

    [Fact]
    public void FinishPrompt_DoesNotFire_WhenDisabled()
    {
        var prompted = new List<int>();
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.ReviewPromptRequested += prompted.Add;
        vm.LoadIssue(_issue2Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        Assert.Empty(prompted);
    }

    [Fact]
    public void FinishPrompt_DoesNotFire_MidSeries_WhenAutoNavigateAdvances()
    {
        SetPromptReviewOnFinish(true);
        var prompted = new List<int>();
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.ReviewPromptRequested += prompted.Add;
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);

        Assert.Empty(prompted);
    }

    [Fact]
    public void FinishPrompt_DoesNotFire_OnBackwardUnderrun_AtStartOfSeries()
    {
        SetPromptReviewOnFinish(true);
        var prompted = new List<int>();
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.ReviewPromptRequested += prompted.Add;
        vm.LoadIssue(_issue3Id);
        Assert.Equal("PAGE 1 / 6", vm.PageLabel);

        vm.PreviousPageCommand.Execute(null);

        Assert.Empty(prompted);
    }

    [Fact]
    public void FinishPrompt_FiresAtMostOnce_PerLoad()
    {
        SetPromptReviewOnFinish(true);
        var prompted = new List<int>();
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.ReviewPromptRequested += prompted.Add;
        vm.LoadIssue(_issue2Id);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        Assert.Equal(new[] { _issue2Id }, prompted);
    }

    [Fact]
    public void NextPage_PastLastPage_ShowsEndCard_AndDefersTheActualNavigate()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        Assert.Equal("Finished \u00b7 #1", vm.EndCardFinishedLabel);
        Assert.True(vm.EndCardHasNext);
        Assert.Equal("#2", vm.EndCardNextLabel);
        Assert.Equal("Series: Test Series \u00b7 3 of 3", vm.EndCardSourceLabel);
        Assert.Equal("Auto in 5s \u00b7 any key cancels", vm.EndCardCountdownText);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Contains("#1", vm.IssueTitle);
    }

    [Fact]
    public void EndCard_CountdownTicksDown_ThenAdvancesToTheNextIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.OnEndCardCountdownTick(null, EventArgs.Empty);
        Assert.Equal("Auto in 4s \u00b7 any key cancels", vm.EndCardCountdownText);
        for (int i = 0; i < 3; i++)
        {
            vm.OnEndCardCountdownTick(null, EventArgs.Empty);
        }

        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        vm.OnEndCardCountdownTick(null, EventArgs.Empty);

        Assert.Equal(ChapterTransitionState.Hidden, vm.ChapterTransitionState);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void EndCard_CancelCountdown_KeepsTheCardWithoutAdvancing()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.CancelEndCardCountdown();
        for (int i = 0; i < 6; i++)
        {
            vm.OnEndCardCountdownTick(null, EventArgs.Empty);
        }

        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        Assert.Null(vm.EndCardCountdownText);
        Assert.Contains("#1", vm.IssueTitle);
    }

    [Fact]
    public void EndCard_ContinueCommand_AdvancesImmediately()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.EndCardContinueCommand.Execute(null);

        Assert.Equal(ChapterTransitionState.Hidden, vm.ChapterTransitionState);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void EndCard_PagingBack_DismissesTheCard()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);

        vm.PreviousPageCommand.Execute(null);

        Assert.Equal(ChapterTransitionState.Hidden, vm.ChapterTransitionState);
        Assert.Equal("PAGE 2 / 3", vm.PageLabel);
    }

    [Fact]
    public void EndCard_OnTheLastIssue_SaysSo_AndHasNothingToContinueTo()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        Assert.False(vm.EndCardHasNext);
        Assert.Equal("That's the last issue", vm.EndCardNextLabel);
        Assert.Null(vm.EndCardSourceLabel);
        Assert.Null(vm.EndCardCountdownText);
        vm.EndCardContinueCommand.Execute(null);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void EndCard_FromAReadingList_LabelsTheListAndPosition()
    {
        int listId = CreateReadingList(_issue1Id, _issue4Id, _issue2Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, listId);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);

        Assert.Equal("Reading list: Test List \u00b7 2 of 3", vm.EndCardSourceLabel);
    }

    [Fact]
    public void EndCard_MarkRead_SetsTheLastPage_AndDisablesItself()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.EndCardMarkReadCommand.Execute(null);

        Assert.True(vm.EndCardMarkedRead);
        using var context = PaperbunkrDb.CreateContext();
        Assert.True(context.Issues.Find(_issue1Id)!.LastPageRead >= 2);
    }

    [Fact]
    public void EndCard_Rate_RaisesTheReviewPrompt_EvenWhenTheFinishPromptSettingIsOff()
    {
        var prompted = new List<int>();
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.ReviewPromptRequested += prompted.Add;
        vm.LoadIssue(_issue1Id);

        vm.EndCardRateCommand.Execute(null);

        Assert.Equal(new[] { _issue1Id }, prompted);
    }

    [Fact]
    public void PreviousPage_BeforeFirstPage_ShowsCard_WithLabelsInBackwardOrder()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);

        vm.PreviousPageCommand.Execute(null);

        Assert.Equal(ChapterTransitionState.Card, vm.ChapterTransitionState);
        Assert.Equal("#2", vm.ChapterTransitionFromLabel);
        Assert.Equal("#1", vm.ChapterTransitionToLabel);
    }

    [Fact]
    public void NextPage_PastLastPage_AutoNavigateDisabled_ShowsTheEndCardWithoutACountdown()
    {
        SetAutoNavigateComics(false);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        Assert.True(vm.EndCardHasNext);
        Assert.Null(vm.EndCardCountdownText);
        Assert.Contains("#1", vm.IssueTitle);
    }

    [Fact]
    public void PreviousPage_BeforeFirstPage_RepeatedPresses_WhileCardShowing_AreIgnored()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);
        vm.PreviousPageCommand.Execute(null);

        vm.PreviousPageCommand.Execute(null);
        vm.PreviousPageCommand.Execute(null);

        vm.OnChapterTransitionHoldTick(null, EventArgs.Empty);
        Assert.Contains("#1", vm.IssueTitle);
    }

    [Fact]
    public void NextChapterCommand_NavigatesImmediately_EvenWithAutoNavigateDisabled()
    {
        SetAutoNavigateComics(false);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.NextChapterCommand.Execute(null);

        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void ChapterJumps_KeepLoadedIssueOnTheIssueBeingRead()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.NextChapterCommand.Execute(null);
        Assert.Equal(_issue2Id, vm.LoadedIssue?.Id);
        Assert.Equal($"issue-cover:{_issue2Id}", vm.SharedElementKey);

        var back = new ReaderScreenViewModel(goBack: () => { });
        back.LoadIssue(_issue2Id);
        back.PreviousChapterCommand.Execute(null);
        Assert.Equal(_issue1Id, back.LoadedIssue?.Id);
    }

    [Fact]
    public void PreviousChapterCommand_NavigatesImmediately_EvenWithAutoNavigateDisabled()
    {
        SetAutoNavigateComics(false);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.PreviousChapterCommand.Execute(null);

        Assert.Contains("#0", vm.IssueTitle);
    }

    [Fact]
    public void NextChapterCommand_AtEndOfSeries_NoOps()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);

        vm.NextChapterCommand.Execute(null);

        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void ChapterBoundaryOverscrollCommand_ShowsLoadingThenNavigatesAndShowsCard()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ChapterBoundaryOverscrollCommand.Execute(true);
        Assert.Equal(ChapterTransitionState.Loading, vm.ChapterTransitionState);

        vm.OnChapterTransitionLoadDeferTick(null, EventArgs.Empty);

        Assert.Equal(ChapterTransitionState.Card, vm.ChapterTransitionState);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void PreviousPage_BeforeFirstPage_LoadsPreviousIssueAtItsLastPage()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);

        vm.PreviousPageCommand.Execute(null);
        vm.OnChapterTransitionHoldTick(null, EventArgs.Empty);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Contains("#1", vm.IssueTitle);
    }

    [Fact]
    public void OpenLastPage_False_StartsAtFirstPage_RegardlessOfSavedProgress()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Issues.First(i => i.Id == _issue1Id).LastPageRead = 2;
            context.SaveChanges();
        }

        SetOpenLastPage(false);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void OpenLastPage_True_ResumesAtSavedProgress()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Issues.First(i => i.Id == _issue1Id).LastPageRead = 2;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
    }

    [Fact]
    public void GoLeftGoRight_LeftToRight_MatchPreviousNext()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.GoRightCommand.Execute(null);
        Assert.Equal("PAGE 2 / 3", vm.PageLabel);

        vm.GoLeftCommand.Execute(null);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void GoLeftGoRight_RightToLeft_AreFlipped()
    {
        SetSeriesReadingMode(ReadingMode.RightToLeft);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.GoLeftCommand.Execute(null);
        Assert.Equal("PAGE 2 / 3", vm.PageLabel);

        vm.GoRightCommand.Execute(null);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void GoLeftGoRight_RightToLeft_NotFlipped_WhenReverseRtlNavigationDisabled()
    {
        SetSeriesReadingMode(ReadingMode.RightToLeft);
        SetReverseRtlNavigation(false);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.GoRightCommand.Execute(null);
        Assert.Equal("PAGE 2 / 3", vm.PageLabel);

        vm.GoLeftCommand.Execute(null);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void HighQualityPageDisplay_DefaultsTrue_AndReflectsAppSettingsOnLoad()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.True(vm.HighQualityPageDisplay);

        SetHighQualityPageDisplay(false);
        vm.LoadIssue(_issue1Id);

        Assert.False(vm.HighQualityPageDisplay);
    }

    private static InputService NewInput() => new(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());

    [Fact]
    public void ShortcutHints_DefaultToTheShippedKeys_AndFollowRemapping()
    {
        var input = NewInput();
        var vm = new ReaderScreenViewModel(goBack: () => { }, input);
        Assert.Equal("(Left)", vm.PageTurnLeftHint);
        Assert.Equal("(Right)", vm.PageTurnRightHint);
        Assert.Equal("(Z)", vm.ZoomInHint);
        Assert.Equal("(R)", vm.RotateClockwiseHint);

        input.SetBindings(InputActionIds.PageTurnLeft, [InputBinding.ForKey(Key.J)]);
        input.SetBindings(InputActionIds.ZoomIn, [InputBinding.ForKey(Key.OemComma)]);

        Assert.Equal("(J)", vm.PageTurnLeftHint);
        Assert.Equal("(Right)", vm.PageTurnRightHint);
        Assert.Equal("(,)", vm.ZoomInHint);
    }

    [Fact]
    public void ShortcutHint_PrefersAKeyboardBinding_AndIsEmptyWhenUnbound()
    {
        var input = NewInput();
        var vm = new ReaderScreenViewModel(goBack: () => { }, input);

        Assert.Equal("(Z)", vm.ZoomInHint);
        input.SetBindings(InputActionIds.ZoomIn, [InputBinding.ForWheel(WheelDirection.Up, KeyModifiers.Control), InputBinding.ForKey(Key.K)]);
        Assert.Equal("(K)", vm.ZoomInHint);

        input.SetBindings(InputActionIds.ZoomIn, [InputBinding.ForWheel(WheelDirection.Up, KeyModifiers.Control)]);
        Assert.Equal("(Ctrl+Wheel up)", vm.ZoomInHint);

        input.SetBindings(InputActionIds.ZoomIn, []);
        Assert.Equal(string.Empty, vm.ZoomInHint);
    }

    [Fact]
    public void KeyboardOverlay_IsOpenWhileThePaletteOrTheReportPickerIs()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        Assert.False(vm.IsKeyboardOverlayOpen);

        vm.Palette.Toggle();
        Assert.True(vm.IsKeyboardOverlayOpen);
        vm.Palette.Close();
        Assert.False(vm.IsKeyboardOverlayOpen);
    }

    [Fact]
    public void GoToFirstAndLastPage_AreFalseWithNothingLoaded()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        Assert.False(vm.GoToFirstPage());
        Assert.False(vm.GoToLastPage());
    }

    [Fact]
    public void GoLeft_RightToLeft_AtEndOfIssue_CrossesToNextIssue_ThroughFlippedCommand()
    {
        SetSeriesReadingMode(ReadingMode.RightToLeft);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.GoLeftCommand.Execute(null);
        vm.GoLeftCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);

        vm.GoLeftCommand.Execute(null);
        vm.EndCardContinueCommand.Execute(null);

        Assert.Equal("PAGE 1 / 2", vm.PageLabel);
        Assert.Contains("#2", vm.IssueTitle);
    }

    [Fact]
    public void ZoomLevel_DefaultsTo1()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(1.0, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_ClampsAboveMax_To4()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ZoomLevel = 10;

        Assert.Equal(4.0, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_InContinuousMode_ClampsAt4_SameCeilingAsPagedMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

        vm.ZoomLevel = 10;

        Assert.Equal(4.0, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_InContinuousMode_AllowsZoomingOutBelowPagedFloor()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

        vm.ZoomLevel = 0.5;

        Assert.Equal(0.5, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_InContinuousMode_ClampsBelow25Percent()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

        vm.ZoomLevel = 0.1;

        Assert.Equal(0.25, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_UsesTheSameSmoothRange_InPagedAndContinuousMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.ZoomLevel = 0.5;
        Assert.Equal(0.5, vm.ZoomLevel);

        vm.SetReadingModeCommand.Execute(ReadingMode.LeftToRight);
        vm.ZoomLevel = 0.5;

        Assert.Equal(0.5, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_ClampsBelowMin_To25Percent()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ZoomLevel = 0.2;

        Assert.Equal(0.25, vm.ZoomLevel);
    }

    [Theory]
    [InlineData(0.25)]
    [InlineData(0.37)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    [InlineData(1.333)]
    [InlineData(2.718)]
    [InlineData(3.99)]
    [InlineData(4.0)]
    public void ZoomLevel_AcceptsEveryValueInTheRange_WithNoSnapping(double zoom)
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ZoomLevel = zoom;

        Assert.Equal(zoom, vm.ZoomLevel);
    }

    [Fact]
    public void ZoomLevel_AtOrBelow100Percent_ZeroesThePan_AboveItDoesNot()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = 2.5;
        vm.PanOffsetX = 40;
        vm.PanOffsetY = -25;

        vm.ZoomLevel = 1.8;
        Assert.Equal(40, vm.PanOffsetX);

        vm.ZoomLevel = 0.6;
        Assert.Equal(0, vm.PanOffsetX);
        Assert.Equal(0, vm.PanOffsetY);
    }

    [Theory]
    [InlineData(0.25, -2.0)]
    [InlineData(0.5, -1.0)]
    [InlineData(1.0, 0.0)]
    [InlineData(2.0, 1.0)]
    [InlineData(4.0, 2.0)]
    public void ZoomSlider_IsTheLogOfTheZoom_AndRoundTrips(double zoom, double slider)
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = zoom;

        Assert.Equal(slider, vm.ZoomSlider, 6);

        vm.ZoomLevel = 1.0;
        vm.ZoomSlider = slider;
        Assert.Equal(zoom, vm.ZoomLevel, 6);
    }

    [Fact]
    public void ZoomSlider_RaisesPropertyChanged_WhenTheZoomChanges()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.ZoomLevel = 2.0;

        Assert.Contains(nameof(vm.ZoomSlider), changed);
    }

    [Fact]
    public void ZoomLevel_SetToMin_ResetsPanOffsetToZeroZero()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = 2.5;
        vm.PanOffsetX = 40;
        vm.PanOffsetY = -10;

        vm.ZoomLevel = 1.0;

        Assert.Equal(0, vm.PanOffsetX);
        Assert.Equal(0, vm.PanOffsetY);
    }

    [Fact]
    public void PanOffset_DefaultsToZeroZero()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(0, vm.PanOffsetX);
        Assert.Equal(0, vm.PanOffsetY);
    }

    [Fact]
    public void Load_ResetsZoomAndPan_OnReopeningAnAlreadyZoomedIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = 2.5;
        vm.PanOffsetX = 40;
        vm.PanOffsetY = -10;

        vm.LoadIssue(_issue1Id);

        Assert.Equal(1.0, vm.ZoomLevel);
        Assert.Equal(0, vm.PanOffsetX);
        Assert.Equal(0, vm.PanOffsetY);
    }

    [Fact]
    public void NextPage_AcrossIssueBoundary_ResetsZoomAndPan()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        vm.ZoomLevel = 2.5;
        vm.PanOffsetX = 40;
        vm.PanOffsetY = -10;

        vm.NextPageCommand.Execute(null);
        vm.EndCardContinueCommand.Execute(null);

        Assert.Contains("#2", vm.IssueTitle);
        Assert.Equal(1.0, vm.ZoomLevel);
        Assert.Equal(0, vm.PanOffsetX);
        Assert.Equal(0, vm.PanOffsetY);
    }

    [Fact]
    public void ToggleReadingModeCommand_FlipsSeriesReadingMode_AndUpdatesLabel()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal("Left to Right", vm.ReadingModeLabel);

        vm.ToggleReadingModeCommand.Execute(null);
        Assert.Equal("Right to Left", vm.ReadingModeLabel);

        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(ReadingMode.RightToLeft, context.Series.First(s => s.Id == _seriesId).ReadingMode);
        }

        vm.ToggleReadingModeCommand.Execute(null);
        Assert.Equal("Left to Right", vm.ReadingModeLabel);
    }

    [Fact]
    public void SetReadingModeCommand_VerticalContinuous_UpdatesLabelAndIsContinuousMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.False(vm.IsContinuousMode);

        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

        Assert.Equal("Longstrip (gapped)", vm.ReadingModeLabel);
        Assert.True(vm.IsContinuousMode);
        Assert.Equal(ReadingMode.VerticalContinuous, vm.EffectiveReadingMode);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(ReadingMode.VerticalContinuous, context.Series.First(s => s.Id == _seriesId).ReadingMode);
    }

    [Fact]
    public void SetReadingModeCommand_TopToBottom_IsPagedAndLabelledVertical()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetReadingModeCommand.Execute(ReadingMode.TopToBottom);

        Assert.Equal("Top to Bottom", vm.ReadingModeLabel);
        Assert.False(vm.IsContinuousMode);
        Assert.Equal(ReadingMode.TopToBottom, vm.EffectiveReadingMode);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(ReadingMode.TopToBottom, context.Series.First(s => s.Id == _seriesId).ReadingMode);
    }

    [Fact]
    public void TopToBottom_SeededOnSeries_LoadsAsPagedVerticalMode()
    {
        SetSeriesReadingMode(ReadingMode.TopToBottom);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        Assert.Equal("Top to Bottom", vm.ReadingModeLabel);
        Assert.False(vm.IsContinuousMode);
        Assert.Equal(ReadingMode.TopToBottom, vm.EffectiveReadingMode);
    }

    [Fact]
    public void SetReadingModeCommand_HorizontalContinuous_UpdatesLabelAndIsContinuousMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetReadingModeCommand.Execute(ReadingMode.HorizontalContinuous);

        Assert.Equal("Horizontal Long Strip", vm.ReadingModeLabel);
        Assert.True(vm.IsContinuousMode);
    }

    [Fact]
    public void SetReadingModeCommand_HorizontalContinuousRightToLeft_UpdatesLabelAndIsContinuousMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetReadingModeCommand.Execute(ReadingMode.HorizontalContinuousRightToLeft);

        Assert.Equal("Horizontal Long Strip (RTL)", vm.ReadingModeLabel);
        Assert.True(vm.IsContinuousMode);
        Assert.Equal(ReadingMode.HorizontalContinuousRightToLeft, vm.EffectiveReadingMode);
    }

    [Fact]
    public void SetReadingModeCommand_Webtoon_UpdatesLabelAndIsContinuousMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetReadingModeCommand.Execute(ReadingMode.Webtoon);

        Assert.Equal("Long Strip", vm.ReadingModeLabel);
        Assert.True(vm.IsContinuousMode);
        Assert.NotNull(vm.Decoder);
    }

    [Fact]
    public void CurrentContinuousPageIndex_InContinuousMode_UpdatesPageLabelAndProgress()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

        vm.CurrentContinuousPageIndex = 2;

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Equal(1.0, vm.ProgressFraction);
    }

    [Fact]
    public void CurrentContinuousPageIndex_InPagedMode_IsIgnored()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);

        vm.CurrentContinuousPageIndex = 2;

        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void CurrentContinuousPageIndex_ResetsToNegativeOne_OnLoad()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.CurrentContinuousPageIndex = 2;

        vm.LoadIssue(_issue1Id);

        Assert.Equal(-1, vm.CurrentContinuousPageIndex);
    }

    [Fact]
    public void CurrentContinuousPageIndex_Change_PersistsLastPageRead_OnceFlushed()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);

        vm.CurrentContinuousPageIndex = 1;
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Null(context.Issues.First(i => i.Id == _issue1Id).LastPageRead);
        }

        vm.FlushPendingPositionSave();

        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(1, context.Issues.First(i => i.Id == _issue1Id).LastPageRead);
        }
    }

    [Fact]
    public void PageTurn_SavesThePositionAfterTheTurn_NotDuringIt()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.NextPageCommand.Execute(null);
        Assert.Equal(1, vm.CurrentPageIndex);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Null(context.Issues.First(i => i.Id == _issue1Id).LastPageRead);
        }

        vm.FlushPendingPositionSave();

        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(1, context.Issues.First(i => i.Id == _issue1Id).LastPageRead);
        }
    }

    [Fact]
    public void EndCardMarkRead_IsNotUndoneByAPageSaveStillWaiting()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);

        vm.EndCardMarkReadCommand.Execute(null);
        int? markedRead;
        using (var context = PaperbunkrDb.CreateContext())
        {
            markedRead = context.Issues.First(i => i.Id == _issue1Id).LastPageRead;
        }

        vm.FlushPendingPositionSave();
        vm.FlushPendingPositionSaveInBackground();
        PumpUntil(() => !vm.PositionSaveInFlight);

        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.True(markedRead >= 2);
            Assert.Equal(markedRead, context.Issues.First(i => i.Id == _issue1Id).LastPageRead);
        }
    }

    [Fact]
    public void CurrentContinuousPageIndex_PendingSave_IsFlushed_WhenLoadingADifferentIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.CurrentContinuousPageIndex = 1;

        vm.LoadIssue(_issue2Id);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(1, context.Issues.First(i => i.Id == _issue1Id).LastPageRead);
    }

    [Fact]
    public void SelectThumbnailCommand_InContinuousMode_RaisesScrollToPageRequested_InsteadOfJumping()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        int? requestedIndex = null;
        vm.ScrollToPageRequested += index => requestedIndex = index;

        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);

        Assert.Equal(2, requestedIndex);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void LoadIssue_InContinuousMode_WithSavedLastPageRead_RaisesScrollToPageRequested_ForResumedPage()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.First(s => s.Id == _seriesId).ReadingMode = ReadingMode.VerticalContinuous;
            context.Issues.First(i => i.Id == _issue1Id).LastPageRead = 2;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        int? requestedIndex = null;
        vm.ScrollToPageRequested += index => requestedIndex = index;

        vm.LoadIssue(_issue1Id);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Equal(2, requestedIndex);
    }

    [Fact]
    public void LoadIssue_InContinuousMode_AlwaysRaisesScrollToPageRequested_EvenAtPageZero()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.First(s => s.Id == _seriesId).ReadingMode = ReadingMode.VerticalContinuous;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        int? requestedIndex = null;
        vm.ScrollToPageRequested += index => requestedIndex = index;

        vm.LoadIssue(_issue1Id);

        Assert.Equal(0, requestedIndex);
    }

    [Fact]
    public void LoadIssue_InPagedMode_DoesNotRaiseScrollToPageRequested()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        bool raised = false;
        vm.ScrollToPageRequested += _ => raised = true;

        vm.LoadIssue(_issue1Id);

        Assert.False(raised);
    }

    [Fact]
    public void CurrentPageIndexChanged_Fires_OnLoadAndOnPagedNavigation()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var seen = new List<int>();
        vm.CurrentPageIndexChanged += seen.Add;

        vm.LoadIssue(_issue1Id);
        Assert.Equal(new[] { 0 }, seen);

        vm.NextPageCommand.Execute(null);
        Assert.Equal(new[] { 0, 1 }, seen);
    }

    [Fact]
    public void PreviousPage_CrossingIssueBoundaryBackward_InContinuousMode_ScrollsToLastPageOfPreviousIssue()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.First(s => s.Id == _seriesId).ReadingMode = ReadingMode.VerticalContinuous;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);
        int? requestedIndex = null;
        vm.ScrollToPageRequested += index => requestedIndex = index;

        vm.PreviousPageCommand.Execute(null);
        vm.OnChapterTransitionHoldTick(null, EventArgs.Empty);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Contains("#1", vm.IssueTitle);
        Assert.Equal(2, requestedIndex);
    }

    [Fact]
    public void CurrentPageIndexChanged_Fires_OnContinuousModeScroll()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        var seen = new List<int>();
        vm.CurrentPageIndexChanged += seen.Add;

        vm.CurrentContinuousPageIndex = 2;

        Assert.Equal(new[] { 2 }, seen);
    }

    [Fact]
    public void ToggleFullscreenCommand_TurnsOn_AndShowsOverlaysImmediately()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ToggleFullscreenCommand.Execute(null);

        Assert.True(vm.IsFullscreen);
        Assert.True(vm.ShowChrome);
    }

    [Fact]
    public void ToggleFullscreenCommand_TurnsOff_ChromeStaysVisible()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleFullscreenCommand.Execute(null);

        vm.ToggleFullscreenCommand.Execute(null);

        Assert.False(vm.IsFullscreen);
        Assert.True(vm.ShowChrome);
    }

    [Fact]
    public void IsFullscreen_PersistsAcrossLoad_UnlikeZoomOrRotation()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleFullscreenCommand.Execute(null);
        Assert.True(vm.IsFullscreen);

        vm.LoadIssue(_issue2Id);

        Assert.True(vm.IsFullscreen);
    }

    [Fact]
    public void GoBackCommand_ExitsFullscreen()
    {
        bool wentBack = false;
        var vm = new ReaderScreenViewModel(goBack: () => wentBack = true);
        vm.LoadIssue(_issue1Id);
        vm.ToggleFullscreenCommand.Execute(null);

        vm.GoBackCommand.Execute(null);

        Assert.False(vm.IsFullscreen);
        Assert.False(vm.ShowChrome);
        Assert.True(wentBack);
    }

    [Fact]
    public void NotifyCursorActivity_InWindowedMode_ShowsChromeToo()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.NotifyCursorActivity();

        Assert.False(vm.IsFullscreen);
        Assert.True(vm.ShowChrome);
    }

    [Fact]
    public void ToggleDrawerCommand_FlipsIsDrawerOpen_WithoutTouchingShowChrome()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        bool chromeBefore = vm.ShowChrome;

        vm.ToggleDrawerCommand.Execute(null);
        Assert.True(vm.IsDrawerOpen);
        Assert.Equal(chromeBefore, vm.ShowChrome);

        vm.ToggleDrawerCommand.Execute(null);
        Assert.False(vm.IsDrawerOpen);
    }

    [Fact]
    public void GetShortcutHint_ReflectsARemapMadeAfterConstruction()
    {
        var input = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
        var vm = new ReaderScreenViewModel(goBack: () => { }, input);
        string before = vm.GetShortcutHint(InputActionIds.RotateClockwise);

        input.SetBindings(InputActionIds.RotateClockwise, [InputBinding.ForKey(Key.J)]);
        string after = vm.GetShortcutHint(InputActionIds.RotateClockwise);

        Assert.NotEqual(before, after);
        Assert.Contains("J", after);
    }

    [Fact]
    public void Adjustment_DefaultsToZero_ForAnIssueWithNoOverrideOrGlobalDefault()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(0, vm.Brightness);
        Assert.Equal(0, vm.Contrast);
        Assert.Equal(0, vm.Saturation);
        Assert.Equal(0, vm.Gamma);
    }

    [Fact]
    public void Adjustment_ReflectsGlobalDefault_ForAnIssueWithNoOverride()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var settings = context.GetOrCreateAppSettings();
            settings.DefaultBrightness = 20;
            settings.DefaultContrast = -10;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(20, vm.Brightness);
        Assert.Equal(-10, vm.Contrast);
    }

    [Fact]
    public void Adjustment_SettingEffectiveValue_PersistsOverrideDelta_ReadBackOnNextLoad()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.GetOrCreateAppSettings().DefaultBrightness = 20;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.Brightness = 35;

        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(15, context.Issues.First(i => i.Id == _issue1Id).BrightnessOverride);
        }

        var reopened = new ReaderScreenViewModel(goBack: () => { });
        reopened.LoadIssue(_issue1Id);
        Assert.Equal(35, reopened.Brightness);
    }

    [Fact]
    public void Adjustment_OnOneIssue_DoesNotAffectAnother()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.Saturation = 50;

        vm.LoadIssue(_issue2Id);

        Assert.Equal(0, vm.Saturation);
    }

    [Fact]
    public void ResetAdjustmentCommand_ClearsPerIssueOverrides_BackToGlobalDefaults()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.GetOrCreateAppSettings().DefaultGamma = 5;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.Brightness = 40;
        vm.Gamma = 25;

        vm.ResetAdjustmentCommand.Execute(null);

        Assert.Equal(0, vm.Brightness);
        Assert.Equal(5, vm.Gamma);
        using var context2 = PaperbunkrDb.CreateContext();
        var issue = context2.Issues.First(i => i.Id == _issue1Id);
        Assert.Null(issue.BrightnessOverride);
        Assert.Null(issue.GammaOverride);
    }

    [Fact]
    public void IsContinuousMode_ReturnsToFalse_WhenSwitchedBackToPagedMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        Assert.True(vm.IsContinuousMode);

        vm.SetReadingModeCommand.Execute(ReadingMode.LeftToRight);

        Assert.False(vm.IsContinuousMode);
    }

    [Fact]
    public void LoadIssue_InContinuousMode_OpensDecoderSuccessfully_AndPopulatesPageCount()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.First(s => s.Id == _seriesId).ReadingMode = ReadingMode.VerticalContinuous;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.True(vm.IsContinuousMode);
        Assert.NotNull(vm.Decoder);
        Assert.Equal(3, vm.PageCount);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void ToggleReadingModeCommand_AlsoFlipsSpatialGoLeftGoRight()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ToggleReadingModeCommand.Execute(null);

        vm.GoLeftCommand.Execute(null);
        Assert.Equal("PAGE 2 / 3", vm.PageLabel);
    }

    [Fact]
    public void SelectThumbnailCommand_JumpsToClickedPage()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);

        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
    }

    [Fact]
    public void SelectThumbnailCommand_StaleThumbnail_NoOps()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        var staleThumbnail = new ReaderThumbnailSample { CoverBrush = vm.CoverBrush };

        vm.SelectThumbnailCommand.Execute(staleThumbnail);

        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void GoToPage_ResetZoomOnPageChangeEnabled_ResetsZoomToOne()
    {
        SetResetZoomOnPageChange(true);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = 2.5;

        vm.NextPageCommand.Execute(null);

        Assert.Equal(1.0, vm.ZoomLevel);
    }

    [Fact]
    public void GoToPage_ResetZoomOnPageChangeDisabled_LeavesZoomAlone()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = 2.5;

        vm.NextPageCommand.Execute(null);

        Assert.Equal(2.5, vm.ZoomLevel);
    }

    [Fact]
    public void MouseWheelSpeed_DefaultsTo2_AndReflectsAppSettingsOnLoad()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal(2.0, vm.MouseWheelSpeed);

        SetMouseWheelSpeed(4.5);
        vm.LoadIssue(_issue1Id);

        Assert.Equal(4.5, vm.MouseWheelSpeed);
    }

    [Fact]
    public void PageTransitionSettings_DefaultToNoneAnd250_AndReflectAppSettingsOnLoad()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal(PageTransitionStyle.None, vm.PageTransitionStyle);
        Assert.Equal(250, vm.PageTransitionDurationMs);

        SetPageTransitionSettings(PageTransitionStyle.Slide, 400);
        vm.LoadIssue(_issue1Id);

        Assert.Equal(PageTransitionStyle.Slide, vm.PageTransitionStyle);
        Assert.Equal(400, vm.PageTransitionDurationMs);
    }

    [Fact]
    public void SetPageTransitionStyleCommand_PersistsGlobally_VisibleToAnyIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetPageTransitionStyleCommand.Execute(PageTransitionStyle.Crossfade);

        Assert.Equal(PageTransitionStyle.Crossfade, vm.PageTransitionStyle);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(PageTransitionStyle.Crossfade, context.GetOrCreateAppSettings().PageTransitionStyle);
        }

        var otherVm = new ReaderScreenViewModel(goBack: () => { });
        otherVm.LoadIssue(_issue2Id);
        Assert.Equal(PageTransitionStyle.Crossfade, otherVm.PageTransitionStyle);
    }

    [Fact]
    public void CurrentPageSecondary_Null_InSingleMode()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);

        Assert.Null(vm.CurrentPageSecondary);
    }

    [Fact]
    public void CurrentPageSecondary_Null_ForTheCoverEvenInDoubleMode()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);

        Assert.Null(vm.CurrentPageSecondary);
    }

    [Fact]
    public void CurrentPageSecondary_PairsAdjacentPortraitPages()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);

        Assert.NotNull(vm.CurrentPageSecondary);
    }

    [Fact]
    public void CurrentPageSecondary_Null_WhenTheNextPageIsLandscape()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);

        Assert.Null(vm.CurrentPageSecondary);
    }

    [Fact]
    public void CurrentPageSecondary_Null_WhenThePageItselfIsLandscape()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[3]);

        Assert.Null(vm.CurrentPageSecondary);
    }

    [Fact]
    public void CurrentPageSecondary_Null_OnTheLastPageWithNoPartner()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue2Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);

        Assert.Null(vm.CurrentPageSecondary);
    }

    [Fact]
    public void NextPage_StepsByTwo_WhenCurrentlyPaired()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);

        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 4 / 6", vm.PageLabel);
    }

    [Fact]
    public void NextPage_StepsByOne_WhenCurrentlySolo()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[3]);

        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 5 / 6", vm.PageLabel);
    }

    [Fact]
    public void PreviousPage_StepsByTwo_WhenThePairImmediatelyBehindIsEligible()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[3]);

        vm.PreviousPageCommand.Execute(null);

        Assert.Equal("PAGE 2 / 6", vm.PageLabel);
    }

    [Fact]
    public void PreviousPage_StepsByOne_WhenThePairImmediatelyBehindIsNotEligible()
    {
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[4]);

        vm.PreviousPageCommand.Execute(null);

        Assert.Equal("PAGE 4 / 6", vm.PageLabel);
    }

    [Fact]
    public void EffectivePageLayoutMode_ResolvesFromAppSettingsDefault_WhenSeriesAndIssueUnset()
    {
        SetDefaultPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(PageLayoutMode.Double, vm.EffectivePageLayoutMode);
    }

    [Fact]
    public void EffectivePageLayoutMode_SeriesOverridesAppSettingsDefault()
    {
        SetDefaultPageLayoutMode(PageLayoutMode.Single);
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(PageLayoutMode.Double, vm.EffectivePageLayoutMode);
    }

    [Fact]
    public void EffectivePageLayoutMode_IssueOverrideWinsOverSeriesAndAppSettings()
    {
        SetDefaultPageLayoutMode(PageLayoutMode.Double);
        SetSeriesPageLayoutMode(PageLayoutMode.Double);
        SetIssuePageLayoutModeOverride(_issue1Id, PageLayoutMode.Single);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(PageLayoutMode.Single, vm.EffectivePageLayoutMode);
    }

    [Fact]
    public void ToggleDoublePageModeCommand_PersistsToSeries_AndRePairsImmediately()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue3Id);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);
        Assert.Null(vm.CurrentPageSecondary);

        vm.ToggleDoublePageModeCommand.Execute(null);

        Assert.Equal(PageLayoutMode.Double, vm.EffectivePageLayoutMode);
        Assert.NotNull(vm.CurrentPageSecondary);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(PageLayoutMode.Double, context.Series.Find(_seriesId)!.PageLayoutMode);
        }

        vm.ToggleDoublePageModeCommand.Execute(null);

        Assert.Equal(PageLayoutMode.Single, vm.EffectivePageLayoutMode);
        Assert.Null(vm.CurrentPageSecondary);
    }

    [Fact]
    public void PageMarginMultiplier_DefaultsTo1_WhenMarginDisabled()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(1.0, vm.PageMarginMultiplier);
    }

    [Fact]
    public void PageMarginMultiplier_ReflectsAppSettings_WhenMarginEnabled()
    {
        SetPageMargin(enabled: true, percentWidth: 0.05);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        Assert.Equal(0.95, vm.PageMarginMultiplier, 6);
    }

    [Fact]
    public void PageMarginMultiplier_UsesConfiguredPercentWidth()
    {
        SetPageMargin(enabled: true, percentWidth: 0.2);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        Assert.Equal(0.8, vm.PageMarginMultiplier, 6);
    }

    [Fact]
    public void RefreshDisplaySettings_PicksUpChanges_WithoutReloadingTheIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal(1.0, vm.PageMarginMultiplier);

        SetPageMargin(enabled: true, percentWidth: 0.1);
        SetImageBackgroundMode(ImageBackgroundMode.Color);
        SetBackgroundColor("WhiteSmoke");
        vm.RefreshDisplaySettings();

        Assert.Equal(0.9, vm.PageMarginMultiplier, 6);
        var brush = Assert.IsType<ImmutableSolidColorBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(Colors.WhiteSmoke, brush.Color);
    }

    [Fact]
    public void RefreshDisplaySettings_WorksBeforeAnyIssueIsLoaded()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Color);
        SetBackgroundColor("Black");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.RefreshDisplaySettings();

        var brush = Assert.IsType<ImmutableSolidColorBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(Colors.Black, brush.Color);
    }

    [Fact]
    public void CanvasBackgroundBrush_AutoMode_UsesTheFixedDefault_NotTheConfiguredColor()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Auto);
        SetBackgroundColor("Red");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        var brush = Assert.IsType<ImmutableSolidColorBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(Color.Parse("#0B0C0F"), brush.Color);
    }

    [Fact]
    public void CanvasBackgroundBrush_ColorMode_ParsesTheConfiguredNamedColor()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Color);
        SetBackgroundColor("WhiteSmoke");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        var brush = Assert.IsType<ImmutableSolidColorBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(Colors.WhiteSmoke, brush.Color);
    }

    [Fact]
    public void CanvasBackgroundBrush_ColorMode_ParsesAHexColor()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Color);
        SetBackgroundColor("#112233");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        var brush = Assert.IsType<ImmutableSolidColorBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(Color.Parse("#112233"), brush.Color);
    }

    [Fact]
    public void CanvasBackgroundBrush_ColorMode_InvalidColor_FallsBackToTheFixedDefault()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Color);
        SetBackgroundColor("not-a-real-color");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        var brush = Assert.IsType<ImmutableSolidColorBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(Color.Parse("#0B0C0F"), brush.Color);
    }

    private static void SetBackgroundTexture(string? id)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().BackgroundTexture = id;
        context.SaveChanges();
    }

    [Fact]
    public void CanvasBackgroundBrush_TextureMode_ReturnsATiledNonStretchedBrush()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Texture);
        SetBackgroundTexture("carbon");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        var tileBrush = Assert.IsAssignableFrom<ITileBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(TileMode.Tile, tileBrush.TileMode);
        Assert.Equal(Stretch.None, tileBrush.Stretch);
    }

    [Fact]
    public void CanvasBackgroundBrush_TextureMode_UnknownId_StillReturnsATiledBrush_ViaTheFallbackTexture()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Texture);
        SetBackgroundTexture("not-a-real-texture-id");
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        var tileBrush = Assert.IsAssignableFrom<ITileBrush>(vm.CanvasBackgroundBrush);
        Assert.Equal(TileMode.Tile, tileBrush.TileMode);
    }

    [Fact]
    public void RefreshDisplaySettings_SoftShadowFrame_SetsShowPageShadow_ButNotInContinuousMode()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.GetOrCreateAppSettings().ReaderPageFrameStyle = ReaderPageFrameStyle.SoftShadow;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.RefreshDisplaySettings();
        Assert.True(vm.ShowPageShadow);

        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.RefreshDisplaySettings();
        Assert.False(vm.ShowPageShadow);
    }

    [Fact]
    public void RefreshDisplaySettings_ColorMode_ShowPageShadowStaysFalse()
    {
        SetImageBackgroundMode(ImageBackgroundMode.Color);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.RefreshDisplaySettings();

        Assert.False(vm.ShowPageShadow);
    }

    [Fact]
    public void FitMode_ReflectsAppSettingsDefault_ForAnIssueWithNoOverride()
    {
        SetDefaultPageFitMode(ImageFitMode.BestFit);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        Assert.Equal(ImageFitMode.BestFit, vm.FitMode);
    }

    [Fact]
    public void AutoRotate_ReflectsAppSettingsDefault_ForAnIssueWithNoOverride()
    {
        SetDefaultAutoRotate(true);
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        Assert.True(vm.AutoRotate);
    }

    [Fact]
    public void FitMode_DefaultsToFitWidth_ForAnIssueWithNoOverride()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        Assert.Equal(ImageFitMode.FitWidth, vm.FitMode);
    }

    [Fact]
    public void SetFitModeCommand_PersistsPerIssueOverride_ReadBackOnNextLoad()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.SetFitModeCommand.Execute(ImageFitMode.BestFit);

        Assert.Equal(ImageFitMode.BestFit, vm.FitMode);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(ImageFitMode.BestFit, context.Issues.First(i => i.Id == _issue1Id).PageFitModeOverride);
        }

        var reopened = new ReaderScreenViewModel(goBack: () => { });
        reopened.LoadIssue(_issue1Id);
        Assert.Equal(ImageFitMode.BestFit, reopened.FitMode);
    }

    [Fact]
    public void SetFitModeCommand_OnOneIssue_DoesNotAffectAnother()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetFitModeCommand.Execute(ImageFitMode.Original);

        vm.LoadIssue(_issue2Id);

        Assert.Equal(ImageFitMode.FitWidth, vm.FitMode);
    }

    [Fact]
    public void AutoRotate_DefaultsToFalse_AndToggleCommandPersistsPerIssueOverride()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.False(vm.AutoRotate);

        vm.ToggleAutoRotateCommand.Execute(null);

        Assert.True(vm.AutoRotate);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.True(context.Issues.First(i => i.Id == _issue1Id).AutoRotateOverride);
        }

        var reopened = new ReaderScreenViewModel(goBack: () => { });
        reopened.LoadIssue(_issue1Id);
        Assert.True(reopened.AutoRotate);

        vm.ToggleAutoRotateCommand.Execute(null);
        Assert.False(vm.AutoRotate);
    }

    [Fact]
    public void ManualRotationDegrees_DefaultsToZero_AndRotateClockwiseStepsBy90AndWraps()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal(0, vm.ManualRotationDegrees);

        vm.RotateClockwiseCommand.Execute(null);
        vm.RotateClockwiseCommand.Execute(null);
        vm.RotateClockwiseCommand.Execute(null);
        vm.RotateClockwiseCommand.Execute(null);

        Assert.Equal(0, vm.ManualRotationDegrees);
    }

    [Fact]
    public void ManualRotationDegrees_RotateCounterClockwiseStepsByMinus90AndWraps()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal(0, vm.ManualRotationDegrees);

        vm.RotateCounterClockwiseCommand.Execute(null);
        Assert.Equal(270, vm.ManualRotationDegrees);

        vm.RotateCounterClockwiseCommand.Execute(null);
        vm.RotateCounterClockwiseCommand.Execute(null);
        vm.RotateCounterClockwiseCommand.Execute(null);

        Assert.Equal(0, vm.ManualRotationDegrees);
    }

    [Fact]
    public void ManualRotationDegrees_IsSessionOnly_ResetsOnReopen_NeverPersistedToIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.RotateClockwiseCommand.Execute(null);
        Assert.Equal(90, vm.ManualRotationDegrees);

        vm.LoadIssue(_issue1Id);

        Assert.Equal(0, vm.ManualRotationDegrees);
    }

    [Fact]
    public void ResetZoomCommand_ReturnsToFit_AndItIsTheOnlyPresetLeft()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ZoomLevel = 3.1;

        vm.ResetZoomCommand.Execute(null);

        Assert.Equal(1.0, vm.ZoomLevel);
        Assert.DoesNotContain(vm.GetType().GetProperties(), p => p.Name.StartsWith("SetZoom"));
    }

    [Fact]
    public void ZoomInZoomOutCommands_AreProportionalSteps_AndClampAtTheRangeEnds()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ZoomInCommand.Execute(null);
        Assert.Equal(1.1, vm.ZoomLevel, 6);

        vm.ZoomOutCommand.Execute(null);
        Assert.Equal(1.0, vm.ZoomLevel, 6);

        for (int i = 0; i < 60; i++)
        {
            vm.ZoomOutCommand.Execute(null);
        }

        Assert.Equal(0.25, vm.ZoomLevel);
        for (int i = 0; i < 80; i++)
        {
            vm.ZoomInCommand.Execute(null);
        }

        Assert.Equal(4.0, vm.ZoomLevel);
    }

    [Fact]
    public void ToggleAutoScrollCommand_TogglesIsAutoScrolling()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        Assert.False(vm.IsAutoScrolling);

        vm.ToggleAutoScrollCommand.Execute(null);
        Assert.True(vm.IsAutoScrolling);

        vm.ToggleAutoScrollCommand.Execute(null);
        Assert.False(vm.IsAutoScrolling);
    }

    [Fact]
    public void AutoScroll_TickAdvancesScrollOffsetBySpeedTimesInterval()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.ToggleAutoScrollCommand.Execute(null);
        double before = vm.ScrollOffset;

        vm.OnAutoScrollTick(null, EventArgs.Empty);

        Assert.Equal(before + (vm.AutoScrollSpeed * 0.04), vm.ScrollOffset, precision: 3);
    }

    [Fact]
    public void AutoScroll_ManualScrollOffsetWrite_StopsIt()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.ToggleAutoScrollCommand.Execute(null);
        Assert.True(vm.IsAutoScrolling);

        vm.ScrollOffset = 500;

        Assert.False(vm.IsAutoScrolling);
    }

    [Fact]
    public void AutoScroll_TickThatDoesNotMoveScrollOffset_StopsIt()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.ToggleAutoScrollCommand.Execute(null);
        vm.AutoScrollSpeed = 0;

        vm.OnAutoScrollTick(null, EventArgs.Empty);

        Assert.False(vm.IsAutoScrolling);
    }

    [Fact]
    public void LoadIssue_And_GoBack_BothStopAutoScroll()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.ToggleAutoScrollCommand.Execute(null);
        Assert.True(vm.IsAutoScrolling);

        vm.LoadIssue(_issue1Id);
        Assert.False(vm.IsAutoScrolling);

        vm.SetReadingModeCommand.Execute(ReadingMode.VerticalContinuous);
        vm.ToggleAutoScrollCommand.Execute(null);
        Assert.True(vm.IsAutoScrolling);

        vm.GoBackCommand.Execute(null);
        Assert.False(vm.IsAutoScrolling);
    }

    [Fact]
    public void LoadIssue_GeneratesThumbnailsForEveryPage_NoneLeftNull()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.Equal(3, vm.Thumbnails.Count);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (vm.Thumbnails.Any(t => t.CoverImage is null) && DateTime.UtcNow < deadline)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.All(vm.Thumbnails, t => Assert.NotNull(t.CoverImage));
    }

    [Fact]
    public void LoadIssue_IncrementsOpenCount_AndSetsOpenedTime_OnlyForTheLoadedIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        using var context = PaperbunkrDb.CreateContext();
        var loaded = context.Issues.First(i => i.Id == _issue1Id);
        Assert.Equal(1, loaded.OpenCount);
        Assert.NotNull(loaded.OpenedTime);

        var untouched = context.Issues.First(i => i.Id == _issue2Id);
        Assert.Equal(0, untouched.OpenCount);
        Assert.Null(untouched.OpenedTime);
    }

    [Fact]
    public void LoadIssue_CalledAgain_IncrementsOpenCountFurther()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);
        vm.LoadIssue(_issue2Id);
        vm.LoadIssue(_issue1Id);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(2, context.Issues.First(i => i.Id == _issue1Id).OpenCount);
    }

    [Fact]
    public void LoadIssue_FirstOpen_SetsSeriesReadingStatusToReading()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.LoadIssue(_issue1Id);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(ReadingStatus.Reading, context.Series.First(s => s.Id == _seriesId).ReadingStatus);
    }

    [Fact]
    public void LoadIssue_SeriesAlreadyDropped_DoesNotOverwriteReadingStatus()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Series.First(s => s.Id == _seriesId).ReadingStatus = ReadingStatus.Dropped;
            context.SaveChanges();
        }

        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        using var reloaded = PaperbunkrDb.CreateContext();
        Assert.Equal(ReadingStatus.Dropped, reloaded.Series.First(s => s.Id == _seriesId).ReadingStatus);
    }

    [Fact]
    public void ToggleBookmark_SetsBookmarkJustToggled_ForTheGlowPulse()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ToggleBookmarkCommand.Execute(null);

        Assert.True(vm.BookmarkJustToggled);
    }

    [Fact]
    public void ToggleBookmark_OnUnbookmarkedPage_CreatesRowWithAutoLabel_MarksStateActive()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);

        vm.ToggleBookmarkCommand.Execute(null);

        Assert.True(vm.IsCurrentPageBookmarked);
        var summary = Assert.Single(vm.Bookmarks);
        Assert.Equal(0, summary.PageNumber);
        Assert.Equal("Page 1", summary.Label);
        Assert.True(vm.Thumbnails[0].IsBookmarked);

        using var context = PaperbunkrDb.CreateContext();
        var row = Assert.Single(context.IssueBookmarks.Where(b => b.IssueId == _issue1Id));
        Assert.Equal(0, row.PageNumber);
    }

    [Fact]
    public void ToggleBookmark_OnAlreadyBookmarkedPage_RemovesIt()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleBookmarkCommand.Execute(null);

        vm.ToggleBookmarkCommand.Execute(null);

        Assert.False(vm.IsCurrentPageBookmarked);
        Assert.Empty(vm.Bookmarks);
        Assert.False(vm.Thumbnails[0].IsBookmarked);

        using var context = PaperbunkrDb.CreateContext();
        Assert.Empty(context.IssueBookmarks.Where(b => b.IssueId == _issue1Id));
    }

    [Fact]
    public void GoToBookmark_NavigatesToItsPage()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        vm.ToggleBookmarkCommand.Execute(null);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[0]);

        vm.GoToBookmarkCommand.Execute(vm.Bookmarks[0]);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
    }

    [Fact]
    public void DeleteBookmark_RemovesRowAndClearsActiveState()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleBookmarkCommand.Execute(null);
        var summary = vm.Bookmarks[0];

        vm.DeleteBookmarkCommand.Execute(summary);

        Assert.False(vm.IsCurrentPageBookmarked);
        Assert.Empty(vm.Bookmarks);
    }

    [Fact]
    public void PreviousNextBookmark_FindNearestInEachDirection_NoOpAtEnds()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleBookmarkCommand.Execute(null);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[2]);
        vm.ToggleBookmarkCommand.Execute(null);
        vm.SelectThumbnailCommand.Execute(vm.Thumbnails[1]);

        vm.PreviousBookmarkCommand.Execute(null);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);

        vm.NextBookmarkCommand.Execute(null);
        vm.NextBookmarkCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);

        vm.PreviousBookmarkCommand.Execute(null);
        vm.PreviousBookmarkCommand.Execute(null);
        Assert.Equal("PAGE 1 / 3", vm.PageLabel);
    }

    [Fact]
    public void Bookmarks_AreScopedToTheirOwnIssue()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        vm.ToggleBookmarkCommand.Execute(null);

        vm.LoadIssue(_issue2Id);

        Assert.Empty(vm.Bookmarks);
        Assert.False(vm.IsCurrentPageBookmarked);
    }

    [Fact]
    public void NextPage_PastLastPage_FollowsReadingListOrder_AcrossSeries_WhenAnchored()
    {
        int listId = CreateReadingList(_issue1Id, _issue4Id, _issue2Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, listId);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);

        vm.NextPageCommand.Execute(null);
        vm.EndCardContinueCommand.Execute(null);

        Assert.Equal("PAGE 1 / 1", vm.PageLabel);
        Assert.Contains("Other Series", vm.BreadcrumbSeries);
    }

    [Fact]
    public void NextPage_PastLastPage_FollowsTheQueue_AcrossSeries()
    {
        var queue = new Paperbunkr.App.Services.Reader.ReadingQueue(new[] { _issue1Id, _issue4Id }, "Read in order: Test");
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, queue: queue);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);
        vm.EndCardContinueCommand.Execute(null);

        Assert.Contains("Other Series", vm.BreadcrumbSeries);
        Assert.Equal("Read in order: Test · 2 of 2", vm.ContextStripLabel);
    }

    [Fact]
    public void LoadIssue_WithoutAQueue_ClearsThePreviousQueue()
    {
        var queue = new Paperbunkr.App.Services.Reader.ReadingQueue(new[] { _issue1Id, _issue4Id }, "Queue");
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, queue: queue);
        Assert.True(vm.HasContextStrip);

        vm.LoadIssue(_issue1Id);

        Assert.False(vm.HasContextStrip);
    }

    [Fact]
    public void NextPage_PastLastPage_SkipsAMissingRow_WhenAnchoredToReadingList()
    {
        int placeholderId = CreatePlaceholderIssue();
        int listId = CreateReadingList(_issue1Id, placeholderId, _issue4Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, listId);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);

        vm.NextPageCommand.Execute(null);
        vm.EndCardContinueCommand.Execute(null);

        Assert.Contains("Other Series", vm.BreadcrumbSeries);
    }

    [Fact]
    public void NextPage_AtTheListsLastIssue_NoOps_InsteadOfFallingBackToSeriesOrder()
    {
        int listId = CreateReadingList(_issue4Id, _issue1Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, listId);
        vm.NextPageCommand.Execute(null);
        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 3 / 3", vm.PageLabel);

        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 3 / 3", vm.PageLabel);
        Assert.Contains("#1", vm.IssueTitle);
        Assert.Equal(ChapterTransitionState.EndCard, vm.ChapterTransitionState);
        Assert.False(vm.EndCardHasNext);
    }

    [Fact]
    public void LoadIssue_WithThePlainOverload_ClearsAnyPreviousReadingListAnchor()
    {
        int listId = CreateReadingList(_issue1Id, _issue2Id, _issue4Id);
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id, listId);

        vm.LoadIssue(_issue2Id);

        vm.NextPageCommand.Execute(null);
        Assert.Equal("PAGE 2 / 2", vm.PageLabel);
        vm.NextPageCommand.Execute(null);

        Assert.Equal("PAGE 2 / 2", vm.PageLabel);
        Assert.Contains("#2", vm.IssueTitle);
    }

    private sealed class FakeBatteryStatusService(BatteryStatusSample? sample) : IBatteryStatusService
    {
        public BatteryStatusSample? GetStatus() => sample;
    }

    [Fact]
    public void LoadIssue_WithBatteryPresent_FormatsPercentageLabel()
    {
        var vm = new ReaderScreenViewModel(() => { }, (IInputService?)null, new FakeBatteryStatusService(new BatteryStatusSample(72, IsCharging: false)));

        vm.LoadIssue(_issue1Id);

        Assert.Equal("72%", vm.BatteryStatusLabel);
    }

    [Fact]
    public void LoadIssue_WithNoBatteryPresent_LeavesLabelNull()
    {
        var vm = new ReaderScreenViewModel(() => { }, (IInputService?)null, new FakeBatteryStatusService(null));

        vm.LoadIssue(_issue1Id);

        Assert.Null(vm.BatteryStatusLabel);
    }

    [Fact]
    public void ToggleChromeCommand_WhenChromeShown_HidesIt()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.False(vm.ShowChrome);
        vm.ToggleChromeCommand.Execute(null);
        Assert.True(vm.ShowChrome);

        vm.ToggleChromeCommand.Execute(null);

        Assert.False(vm.ShowChrome);
    }

    [Fact]
    public void ToggleChromeCommand_WhenChromeHidden_ShowsItAgain()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        vm.LoadIssue(_issue1Id);
        Assert.False(vm.ShowChrome);

        vm.ToggleChromeCommand.Execute(null);

        Assert.True(vm.ShowChrome);
    }

    [Theory]
    [InlineData(ImageFitMode.Original, "Original")]
    [InlineData(ImageFitMode.Fit, "Fit Page")]
    [InlineData(ImageFitMode.FitWidth, "Fit Width")]
    [InlineData(ImageFitMode.FitHeight, "Fit Height")]
    [InlineData(ImageFitMode.BestFit, "Best Fit")]
    public void FitModeLabel_ReturnsFriendlyStringForEachFitMode(ImageFitMode mode, string expectedLabel)
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });

        vm.FitMode = mode;

        Assert.Equal(expectedLabel, vm.FitModeLabel);
    }

    [Fact]
    public void ToggleRailCommand_DefaultsClosed_ThenTogglesOpen()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        Assert.False(vm.IsRailOpen);

        vm.ToggleRailCommand.Execute(null);
        Assert.True(vm.IsRailOpen);

        vm.ToggleRailCommand.Execute(null);
        Assert.False(vm.IsRailOpen);
    }

    [Fact]
    public void ToggleAdjustSectionCommand_DefaultsCollapsed_ThenTogglesExpanded()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        Assert.False(vm.IsAdjustSectionExpanded);

        vm.ToggleAdjustSectionCommand.Execute(null);
        Assert.True(vm.IsAdjustSectionExpanded);

        vm.ToggleAdjustSectionCommand.Execute(null);
        Assert.False(vm.IsAdjustSectionExpanded);
    }
}
