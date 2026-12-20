using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Daemon.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class WantedRedesignRenderTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 12, 2);
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"pb_wanted_render_{Guid.NewGuid():N}.db");

    public WantedRedesignRenderTests()
    {
        using var context = NewContext();
        context.Database.EnsureCreated();
        CredentialStore.Set(context, "Metron", CredentialKind.Username, "reader");
        CredentialStore.Set(context, "Metron", CredentialKind.Password, "pw");
        var spawn = WantedService.TrackVolume(context, new ComicVineVolume(10, "Spawn", "Image", 1992, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
        WantedService.TrackVolume(context, new ComicVineVolume(11, "Hellboy", "Dark Horse", 1994, 0, null), null, watchFutureReleases: false, ComicProvider.Metron);
        FollowRules.SetStopAfter(context, spawn.Id, "360");
        int id = 1;
        void Add(int seriesId, string name, string number, DateTime store, DateTime? foc = null, string type = "Ongoing Series", string publisher = "Image")
        {
            context.PullListReleases.Add(new PullListRelease { ExternalIssueId = id++, SeriesId = seriesId, SeriesName = name, IssueNumber = number, StoreDate = store, FocDate = foc, FetchedAt = DateTime.UtcNow, Price = 3.99m, PriceCurrency = "USD" });
            if (context.ReleaseSeries.Local.All(s => s.SeriesId != seriesId) && context.ReleaseSeries.Find(ComicProvider.Metron, seriesId) is null)
            {
                context.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = seriesId, Name = name, Publisher = publisher, SeriesType = type, FetchedAt = DateTime.UtcNow });
            }
        }

        Add(10, "Spawn", "350", Today);
        Add(10, "Spawn", "351", Today.AddDays(28), foc: Today.AddDays(5));
        for (int i = 0; i < 6; i++)
        {
            Add(20 + i, $"Absolute Series {i}", "1", Today.AddDays(1), publisher: "DC Comics");
        }

        context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = DateTime.UtcNow;
        context.SaveChanges();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch (IOException) { }
    }

    private PaperbunkrDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath};Foreign Keys=True").Options);

    private WantedScreenViewModel Create() => new(
        NewContext,
        _ => Task.CompletedTask,
        _ => { },
        () => { },
        _ => Task.CompletedTask,
        new GrabService(NewContext, _ => null, new ChannelEventPublisher()),
        post: a => a(),
        today: () => Today);

    private static void Snap(Window window, string name)
    {
        string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(outDir))
        {
            return;
        }

        if (window.TryFindResource("PbBgBrush", out var bg) && bg is Avalonia.Media.IBrush brush)
        {
            window.Background = brush;
        }

        for (int i = 0; i < 40; i++)
        {
            TestDispatcher.Drain();
            window.UpdateLayout();
            Thread.Sleep(10);
        }

        Directory.CreateDirectory(outDir);
        var rtb = new RenderTargetBitmap(new PixelSize((int)window.Width, (int)window.Height));
        rtb.Render(window);
        rtb.Save(Path.Combine(outDir, name), PngBitmapEncoderOptions.Default);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    public void EveryTab_RendersWithTheFoundationStyles(string theme)
    {
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            using var styles = AppStyles();
            var app = Application.Current!;
            var before = app.RequestedThemeVariant;
            app.RequestedThemeVariant = theme == "daylight" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
            try
            {
                SeedQueue();
                var vm = Create();
                vm.Refresh();
                var window = new Window { Content = new WantedScreen { DataContext = vm }, Width = 1366, Height = 768 };
                window.Show();
                RunLayout(window);
                Snap(window, $"wanted-{theme}-this-week.png");
                vm.GoReleasesCommand.Execute(null);
                RunLayout(window);
                Snap(window, $"wanted-{theme}-releases.png");
                vm.GoPullListCommand.Execute(null);
                RunLayout(window);
                Snap(window, $"wanted-{theme}-pull-list.png");
                vm.EditStopAfterCommand.Execute(vm.SeriesRows.First(r => r.WatchFutureReleases));
                RunLayout(window);
                Snap(window, $"wanted-{theme}-stop-after.png");
                vm.CancelStopAfterCommand.Execute(null);
                RunLayout(window);
                vm.GoQueueCommand.Execute(null);
                RunLayout(window);
                Snap(window, $"wanted-{theme}-queue.png");
                window.Close();
            }
            finally
            {
                app.RequestedThemeVariant = before;
            }
        });
    }

    private void SeedQueue()
    {
        using var context = NewContext();
        var night = WantedService.TrackVolume(context, new ComicVineVolume(30, "Night Courier", "Image", 2024, 0, null), null, watchFutureReleases: true, ComicProvider.Metron);
        var harbor = WantedService.TrackVolume(context, new ComicVineVolume(31, "Red Harbor", "Image", 2025, 0, null), null, watchFutureReleases: false, ComicProvider.Metron);
        int n = 3000;
        var a = WantedService.Request(context, night, new ComicVineIssue(++n, "14", null, Today.AddDays(-3), null, null, 30));
        var b = WantedService.Request(context, night, new ComicVineIssue(++n, "15", null, Today.AddDays(-1), null, null, 30));
        var c = WantedService.Request(context, harbor, new ComicVineIssue(++n, "2", null, Today.AddDays(-2), null, null, 31));
        var d = WantedService.Request(context, harbor, new ComicVineIssue(++n, "3", null, Today.AddDays(9), null, null, 31));
        context.WantedIssues.Single(w => w.Id == a.Id).Status = WantedIssueStatus.Downloading;
        context.WantedIssues.Single(w => w.Id == a.Id).DownloadProgress = 0.62;
        context.WantedIssues.Single(w => w.Id == a.Id).TorrentHash = new string('a', 40);
        context.WantedIssues.Single(w => w.Id == c.Id).Status = WantedIssueStatus.Failed;
        context.SaveChanges();
    }

    [Fact]
    public void TheNewTabs_LayOutAt1366By768()
    {
        WithThemeAndTokens(() =>
        {
            using var styles = AppStyles();
            using var tokens = AppResources();
            var vm = Create();
            vm.Refresh();
            var window = new Window { Content = new WantedScreen { DataContext = vm }, Width = 1366, Height = 768 };
            window.Show();
            RunLayout(window);

            var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
            Assert.Contains("Wednesday", texts);
            Assert.Contains("New comic day", texts);
            Assert.Contains("New #1s this week", texts);
            Assert.Contains("Order by", texts);
            Assert.Contains("Refresh releases", texts);
            Snap(window, "wanted-this-week.png");

            vm.GoPullListCommand.Execute(null);
            RunLayout(window);
            texts = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
            Assert.Contains("FOLLOWING · 1", texts);
            Assert.Contains("TRACKED ONLY · 1", texts);
            Assert.Contains("Stops after #360", texts);
            Snap(window, "wanted-pull-list.png");

            vm.GoReleasesCommand.Execute(null);
            RunLayout(window);
            Snap(window, "wanted-releases.png");

            vm.GoQueueCommand.Execute(null);
            RunLayout(window);
            Snap(window, "wanted-queue.png");
            window.Close();
        });
    }

    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    public void ThePopupsAndMenus_RenderOverTheScreen(string theme)
    {
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            using var styles = AppStyles();
            var app = Application.Current!;
            var before = app.RequestedThemeVariant;
            app.RequestedThemeVariant = theme == "daylight" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
            try
            {
                SeedQueue();
                var vm = Create();
                vm.Refresh();
                var screen = new WantedScreen { DataContext = vm };
                var window = new Window { Content = screen, Width = 1366, Height = 768 };
                window.Show();
                RunLayout(window);

                void Pop(string name, Action<WantedScreenViewModel> open, Action<WantedScreenViewModel> close)
                {
                    open(vm);
                    RunLayout(window);
                    Snap(window, $"wanted-{theme}-{name}.png");
                    close(vm);
                    RunLayout(window);
                }

                Pop("status", v => v.IsStatusOpen = true, v => v.IsStatusOpen = false);
                Pop("overflow", v => v.IsOverflowOpen = true, v => v.IsOverflowOpen = false);
                vm.GoReleasesCommand.Execute(null);
                RunLayout(window);
                Pop("filters", v => v.IsFiltersOpen = true, v => v.IsFiltersOpen = false);
                Pop("calendar", v => v.IsCalendarOpen = true, v => v.IsCalendarOpen = false);
                vm.GoPullListCommand.Execute(null);
                RunLayout(window);
                Pop("track", v => v.IsTrackOpen = true, v => v.IsTrackOpen = false);
                vm.GoQueueCommand.Execute(null);
                RunLayout(window);
                Pop("sort", v => v.IsSortOpen = true, v => v.IsSortOpen = false);

                window.Close();
                MenuShot(theme, v => v.GoQueueCommand.Execute(null), "More actions for Night", "issue-menu");
                MenuShot(theme, v => v.GoQueueCommand.Execute(null), "More actions for Red Harbor", "group-menu");
                MenuShot(theme, v => v.GoPullListCommand.Execute(null), "Follow rules and more for Spawn", "series-menu");
                MenuShot(theme, v => { }, "More actions for Spawn", "tile-menu");
            }
            finally
            {
                app.RequestedThemeVariant = before;
            }
        });
    }

    private void MenuShot(string theme, Action<WantedScreenViewModel> go, string namePrefix, string snapName)
    {
        var vm = Create();
        vm.Refresh();
        go(vm);
        var window = new Window { Content = new WantedScreen { DataContext = vm }, Width = 1366, Height = 768 };
        window.Show();
        RunLayout(window);
        var more = window.GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetName(b)?.StartsWith(namePrefix) == true);
        Paperbunkr.App.Controls.ContextMenuHost.ShowMenu(more, vm.BuildContextMenu(more.DataContext)!);
        RunLayout(window);
        Snap(window, $"wanted-{theme}-{snapName}.png");
        window.Close();
    }

    [Fact]
    public void TheHeader_ShedsItsFindBoxAndStatusText_BelowAThousandPixels()
    {
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            using var styles = AppStyles();
            var vm = Create();
            vm.Refresh();
            var window = new Window { Content = new WantedScreen { DataContext = vm }, Width = 900, Height = 600 };
            window.Show();
            RunLayout(window);
            Snap(window, "wanted-default-narrow.png");
            var find = window.GetVisualDescendants().OfType<TextBox>().First(t => Avalonia.Automation.AutomationProperties.GetAutomationId(t) == "WantedFindBox");
            var icon = window.GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "WantedFindIconButton");
            Assert.False(find.IsVisible);
            Assert.True(icon.IsVisible);
            window.Close();
        });
    }
}
