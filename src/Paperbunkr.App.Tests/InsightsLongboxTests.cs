using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.History;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.App.Views.Stats;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class InsightsLongboxTests : IDisposable
{
    private readonly string? _originalOverride;
    private readonly string _dbPath;

    public InsightsLongboxTests()
    {
        _originalOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_insights_longbox_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private sealed class Dialogs : IDialogService
    {
        public Task<int> ShowAsync(ConfirmDialogRequest request) => Task.FromResult(0);

        public Task<bool> ConfirmAsync(string message, string? title = null, string confirmLabel = "Confirm",
            string cancelLabel = "Cancel", bool isDestructive = false) => Task.FromResult(true);
    }

    private static InsightsScreenViewModel NewVm(Action<int>? series = null, DateTime? now = null)
    {
        var recorder = new ReadingEventRecorder(PaperbunkrDb.CreateContext);
        var history = new HistoryTabViewModel(_ => { }, _ => { }, (_, _) => { }, _ => { }, new Dialogs(), recorder,
            contextFactory: PaperbunkrDb.CreateContext, runInBackground: work => Task.FromResult(work()), post: a => a());
        return new InsightsScreenViewModel(_ => { }, series ?? (_ => { }), _ => { }, () => { }, new Dialogs(),
            recorder, nowUtc: now is { } n ? () => n : null, history: history);
    }

    private static (int Tracked, int Untracked) Seed()
    {
        var now = DateTime.UtcNow;
        using var context = PaperbunkrDb.CreateContext();
        var ids = new List<int>();
        foreach (string name in new[] { "Gap Tracked", "Gap Untracked", "Reading Now", "Finished Run", "Never Opened" })
        {
            var series = new Series { Name = name, ContentType = ContentType.Comic };
            context.Series.Add(series);
            context.SaveChanges();
            ids.Add(series.Id);
            for (int n = 1; n <= 8; n++)
            {
                if (name.StartsWith("Gap", StringComparison.Ordinal) && n == 4)
                {
                    continue;
                }

                var issue = new Issue
                {
                    SeriesId = series.Id, Number = n.ToString(), Publisher = n % 2 == 0 ? "Marvel" : "Image",
                    Writer = "K. Writer", Penciller = "L. Artist", Year = 2015 + n, Rating = name == "Finished Run" ? 4.5f : null,
                    PageCount = 24, FileSize = 40L << 20, FilePath = $@"C:\lib\{name}\{n}.cbz",
                };
                bool read = name == "Finished Run" || (name == "Reading Now" && n < 3);
                issue.LastPageRead = read ? 24 : name == "Reading Now" && n == 3 ? 10 : 0;
                issue.OpenCount = read ? 1 : 0;
                context.Issues.Add(issue);
                context.SaveChanges();

                if (read || (name == "Reading Now" && n == 3))
                {
                    var at = now.AddDays(-n).AddHours(-1);
                    context.ReadingEvents.Add(new ReadingEvent
                    {
                        ItemType = ReadingItemType.Comic, ItemId = issue.Id, Kind = ReadingEventKind.Opened, SeriesId = series.Id,
                        TimestampUtc = at, PagesRead = 12 + n, ActiveSeconds = 600, SeriesTitle = name, ItemLabel = $"#{n}",
                    });
                    if (read)
                    {
                        context.ReadingEvents.Add(new ReadingEvent
                        {
                            ItemType = ReadingItemType.Comic, ItemId = issue.Id, Kind = ReadingEventKind.Finished, SeriesId = series.Id,
                            TimestampUtc = at.AddMinutes(20), PagesRead = 24, SeriesTitle = name, ItemLabel = $"#{n}",
                        });
                    }
                }
            }
        }

        var watched = new WatchedSeries { Name = "Gap Tracked", ExternalVolumeId = 77, SeriesId = ids[0], AddedAt = now };
        context.WatchedSeries.Add(watched);
        context.SaveChanges();
        context.CatalogIssues.Add(new CatalogIssue { WatchedSeriesId = watched.Id, ExternalIssueId = 900, IssueNumber = "4" });
        context.ReadingGoals.Add(new ReadingGoal
        {
            Title = "Read 30 issues", Target = 30, PeriodStart = DateOnly.FromDateTime(DateTime.Today.AddDays(-20)),
            PeriodEnd = DateOnly.FromDateTime(DateTime.Today.AddDays(10)), CreatedUtc = now,
        });
        context.SaveChanges();
        return (ids[0], ids[1]);
    }

    [Fact]
    public void Today_ShowsTheShelfAndTheMonthSoFar()
    {
        Seed();
        var vm = NewVm();

        vm.Refresh();

        Assert.Equal(InsightsScreenViewModel.ShelfMedium, vm.ShelfDays.Count);
        Assert.False(vm.IsShelfEmpty);
        Assert.False(vm.IsStageBlank);
        vm.SetShelfSpanCommand.Execute("60");
        Assert.Equal(60, vm.ShelfDays.Count);
        Assert.Equal("finished in 60 days", vm.FinishedCaption);
        Assert.True(vm.SpotlightProgress > 0);
    }

    [Fact]
    public void DayDrawer_ListsWhatWasRead_AndStepsBetweenDays()
    {
        Seed();
        var vm = NewVm();
        vm.Refresh();
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1).AddHours(-1).ToLocalTime());

        vm.OpenDayCommand.Execute(day);

        Assert.True(vm.IsDayDrawerOpen);
        Assert.NotEmpty(vm.DrawerItems);
        Assert.All(vm.DrawerItems, i => Assert.True(i.Exists));
        vm.PreviousDayCommand.Execute(null);
        Assert.Equal(day.AddDays(-1), vm.DrawerDate);
        Assert.True(vm.CloseTopLayer());
        Assert.False(vm.IsDayDrawerOpen);
        Assert.False(vm.CloseTopLayer());
    }

    [Fact]
    public void Want_RequestsTheMissingIssues_ForATrackedSeries_AndOpensAnUntrackedOne()
    {
        var (tracked, untracked) = Seed();
        int? opened = null;
        var vm = NewVm(id => opened = id);
        vm.Refresh();
        var trackedRow = Assert.Single(vm.GapRows, g => g.SeriesId == tracked);
        var untrackedRow = Assert.Single(vm.GapRows, g => g.SeriesId == untracked);
        Assert.Equal("Want 1", trackedRow.ActionLabel);
        Assert.Equal("Track…", untrackedRow.ActionLabel);
        Assert.Single(trackedRow.Slots, s => s.IsMissing);

        vm.WantCommand.Execute(trackedRow);
        vm.WantCommand.Execute(untrackedRow);

        using var context = PaperbunkrDb.CreateContext();
        var wanted = Assert.Single(context.WantedIssues);
        Assert.Equal("4", wanted.IssueNumber);
        Assert.False(context.WatchedSeries.Single().WatchFutureReleases);
        Assert.Equal("Wanted", trackedRow.ActionLabel);
        Assert.Equal(untracked, opened);
    }

    [Fact]
    public void RemovingAHistoryRow_CanBeUndone()
    {
        Seed();
        var history = new HistoryTabViewModel(_ => { }, _ => { }, (_, _) => { }, _ => { }, new Dialogs(),
            new ReadingEventRecorder(PaperbunkrDb.CreateContext), contextFactory: PaperbunkrDb.CreateContext,
            runInBackground: work => Task.FromResult(work()), post: a => a())
        { Preferences = new InsightsPreferences() };
        history.IsActive = true;
        history.Refresh();
        int before = history.Items.OfType<Models.HistoryRowItem>().Count();
        Assert.True(before > 0);

        history.RemoveRowCommand.Execute(history.Items.OfType<Models.HistoryRowItem>().First());

        Assert.True(history.IsUndoOpen);
        Assert.Equal(before - 1, history.Items.OfType<Models.HistoryRowItem>().Count());
        history.UndoCommand.Execute(null);
        Assert.False(history.IsUndoOpen);
        Assert.Equal(before, history.Items.OfType<Models.HistoryRowItem>().Count());
    }

    [Fact]
    public void PlayMyYear_StepsThroughTheSlides()
    {
        Seed();
        var vm = NewVm(now: new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc));
        vm.SelectRecapTabCommand.Execute(null);

        vm.PlayStoryCommand.Execute(null);

        Assert.True(vm.IsStoryOpen);
        Assert.Equal("You finished", vm.CurrentSlide!.Eyebrow);
        vm.StoryNextCommand.Execute(null);
        Assert.Equal("That is", vm.CurrentSlide!.Eyebrow);
        vm.StoryBackCommand.Execute(null);
        vm.StoryBackCommand.Execute(null);
        Assert.Equal("See you next year", vm.CurrentSlide!.Eyebrow);
        Assert.True(vm.CloseTopLayer());
    }

    [Fact]
    public void ShelfAndHistory_WorkFromTheKeyboard()
    {
        Seed();
        WithThemeAndTokens(() =>
        {
            using var styles = AppStyles();
            using var tokens = AppResources();
            var vm = NewVm();
            vm.Refresh();
            var screen = new InsightsScreen { DataContext = vm };
            var window = new Window { Content = screen, Width = 1296, Height = 730 };
            window.Show();
            RunLayout(window);
            var shelf = screen.GetVisualDescendants().OfType<DayShelf>().Single(s => s.IsEffectivelyVisible);
            shelf.Focus(NavigationMethod.Tab);
            RunLayout(window);

            window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
            RunLayout(window);
            Assert.Equal(InsightsScreenViewModel.ShelfMedium - 2, shelf.CursorIndex);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            RunLayout(window);
            Assert.True(vm.IsDayDrawerOpen);

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            RunLayout(window);
            Assert.False(vm.IsDayDrawerOpen);
            window.Close();
        });
    }

    [Fact]
    public void History_ArrowsMoveBetweenRows_AndDeleteRemovesTheFocusedOne()
    {
        Seed();
        WithThemeAndTokens(() =>
        {
            using var styles = AppStyles();
            using var tokens = AppResources();
            var vm = NewVm();
            vm.Refresh();
            var screen = new InsightsScreen { DataContext = vm };
            var window = new Window { Content = screen, Width = 1296, Height = 730 };
            window.Show();
            vm.SelectHistoryTabCommand.Execute(null);
            RunLayout(window);

            List<Button> Rows() => screen.GetVisualDescendants().OfType<Button>()
                .Where(b => b.Classes.Contains("historyRow") && b.IsEffectivelyVisible).ToList();
            var rows = Rows();
            Assert.True(rows.Count >= 2);
            rows[0].Focus(NavigationMethod.Directional);
            RunLayout(window);

            window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            RunLayout(window);
            Assert.Same(rows[1], Focused(window));

            window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
            RunLayout(window);
            RunLayout(window);
            Assert.Equal(rows.Count - 1, Rows().Count);
            Assert.True(vm.History.IsUndoOpen);
            window.Close();
        });
    }

    [Fact]
    public void RenewingAGoal_ChangesTheDialogTitle()
    {
        Seed();
        var editor = new GoalEditorViewModel(() => { }, () => { });
        int goal;
        using (var context = PaperbunkrDb.CreateContext())
        {
            goal = context.ReadingGoals.Single().Id;
        }

        Assert.True(editor.LoadFrom(goal));
        Assert.Equal("Renew reading goal", editor.DialogTitle);
        editor.Reset();
        Assert.Equal("New reading goal", editor.DialogTitle);
    }

    [Theory]
    [InlineData("default", true)]
    [InlineData("daylight", true)]
    [InlineData("default", false)]
    public void EveryTab_LaysOutAtTheMinimumWindow(string theme, bool filled)
    {
        if (filled)
        {
            Seed();
        }

        string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            using var styles = AppStyles();
            var app = Application.Current!;
            var before = app.RequestedThemeVariant;
            app.RequestedThemeVariant = theme == "daylight" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
            try
            {
                var vm = NewVm(now: new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc));
                vm.Stats.RunSynchronously = true;
                vm.Refresh();
                var window = new Window
                {
                    Content = new InsightsScreen { DataContext = vm }, Width = 1296, Height = 730,
                    Background = (IBrush)app.FindResource("PbBgBrush")!,
                };
                window.Show();
                string suffix = $"{theme}-{(filled ? "filled" : "empty")}";

                void Shot(string name)
                {
                    RunLayout(window);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick(60);
                    RunLayout(window);
                    if (!string.IsNullOrEmpty(outDir))
                    {
                        Directory.CreateDirectory(outDir);
                        window.CaptureRenderedFrame()!.Save(Path.Combine(outDir, $"insights-{name}-{suffix}.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                    }
                }

                void ScrollTo(double offset)
                {
                    foreach (var scroller in window.GetVisualDescendants().OfType<ScrollViewer>().Where(s => s.IsEffectivelyVisible && s.Bounds.Height > 400))
                    {
                        scroller.Offset = new Vector(0, offset);
                    }
                }

                Shot("today");
                ScrollTo(560);
                Shot("today-lower");
                vm.SelectTrendsTabCommand.Execute(null);
                vm.Stats.SetRangeCommand.Execute(InsightsRange.AllTime);
                Shot("activity");
                ScrollTo(620);
                Shot("activity-lower");
                vm.Stats.SetTrendsGroupCommand.Execute(TrendsGroup.Composition);
                ScrollTo(0);
                Shot("composition");
                ScrollTo(800);
                Shot("composition-lower");
                vm.Stats.SetTrendsGroupCommand.Execute(TrendsGroup.TopLists);
                ScrollTo(0);
                Shot("toplists");
                vm.SelectHistoryTabCommand.Execute(null);
                Shot("history");
                vm.SelectRecapTabCommand.Execute(null);
                Shot("recap");
                vm.SelectTodayTabCommand.Execute(null);
                ScrollTo(0);
                vm.OpenDayCommand.Execute(new DateOnly(2026, 12, 10));
                Shot("drawer");
                window.Close();
            }
            finally
            {
                app.RequestedThemeVariant = before;
            }
        });
    }
}
