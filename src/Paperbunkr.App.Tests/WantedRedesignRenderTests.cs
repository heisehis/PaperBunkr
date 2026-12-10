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
        rtb.Save(Path.Combine(outDir, name));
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
            Assert.Contains("From your pull list · Wed Dec 2", texts);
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
}
