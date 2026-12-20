using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Scraper;
using Paperbunkr.App.Tests.Theming;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.Scraper;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ScrapeFlowRenderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("pb-scrape-flow-").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private PaperbunkrDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={Path.Combine(_root, "flow.db")}").Options;
        var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private static ScrapeBatchHeaderViewModel Header()
    {
        var vm = new ScrapeBatchHeaderViewModel(6, () => { }, () => { }, () => { });
        vm.ReportProgress(ScrapePhase.AutoMatching, 6, 3, "Batman #1", null);
        vm.RecordOutcome(new ScrapeBookOutcome(1, "A", ScrapeOutcomeKind.Applied, null));
        vm.RecordOutcome(new ScrapeBookOutcome(2, "B", ScrapeOutcomeKind.Applied, null));
        vm.RecordDeferred();
        return vm;
    }

    private static ScrapeBatchSummaryDialogViewModel Summary() => new(new ScrapeBatchResult(new[]
    {
        new ScrapeBookOutcome(1, "Batman #1", ScrapeOutcomeKind.Applied, "Matched \"Batman\" #1"),
        new ScrapeBookOutcome(2, "Batman #2", ScrapeOutcomeKind.Applied, "Matched \"Batman\" #2"),
        new ScrapeBookOutcome(3, "X-Men #12", ScrapeOutcomeKind.NoMatchFound, "No search results"),
        new ScrapeBookOutcome(4, "Spawn #350", ScrapeOutcomeKind.Failed, "Metron took too long to answer"),
        new ScrapeBookOutcome(5, "Avengers #30", ScrapeOutcomeKind.SkippedByUser, "Skipped"),
    }), _ => { }, TimeSpan.FromSeconds(72), canUndo: true);

    private static ScrapePreviewDialogViewModel Preview()
    {
        var volume = new ComicVineVolumeSearchResult(2, "Batman", "2027", "DC Comics", 3, null);
        var none = new Paperbunkr.Data.ComicVine.ComicVineDatePart(null, null, null);
        var details = new Paperbunkr.Data.ComicVine.ComicVineIssueDetails(10, 2, "Batman", "1", "Men of Vision", null, none, none, null,
            Array.Empty<Paperbunkr.Data.ComicVine.ComicVineIdName>(), Array.Empty<Paperbunkr.Data.ComicVine.ComicVineIdName>(), Array.Empty<Paperbunkr.Data.ComicVine.ComicVineIdName>(),
            Array.Empty<Paperbunkr.Data.ComicVine.ComicVineIdName>(), Array.Empty<Paperbunkr.Data.ComicVine.ComicVineCredit>());
        var vm = new ScrapePreviewDialogViewModel(new[]
        {
            new ScrapeProposal(1, "Batman #1", ComicProvider.Metron, volume, details, new[]
            {
                new ScrapeFieldChange("Volume", "—", "2027", false),
                new ScrapeFieldChange("Title", "—", "Men of Vision", false),
                new ScrapeFieldChange("Writer", "—", "Matt Fraction", false),
                new ScrapeFieldChange("Summary", "My own note about this one", "Gotham's new guardians take the city back.", false),
                new ScrapeFieldChange("Source", "—", "Metron", false),
            }),
            new ScrapeProposal(2, "Batman #2", ComicProvider.Metron, volume, details, new[] { new ScrapeFieldChange("Title", "—", "Part 2", false) }),
            new ScrapeProposal(3, "X-Men #12", ComicProvider.Metron, new ComicVineVolumeSearchResult(3, "X-Men", "2024", "Marvel", 40, null), null,
                new[] { new ScrapeFieldChange("Volume", "—", "2024", false) }),
        }, (ScrapePreviewResult? _) => { });
        vm.SelectedFields[3].IsKept = false;
        return vm;
    }

    private ScrapeReviewQueueDialogViewModel Queue()
    {
        int[] ids;
        using (var context = NewContext())
        {
            var issues = new[]
            {
                new Issue { Series = new Series { Name = "X-Men" }, Number = "12", FilePath = "C:/x/x.cbz" },
                new Issue { Series = new Series { Name = "Avengers" }, Number = "30", FilePath = "C:/x/a.cbz" },
                new Issue { Series = new Series { Name = "Spawn" }, Number = "350", FilePath = "C:/x/s.cbz" },
            };
            context.Issues.AddRange(issues);
            context.SaveChanges();
            ids = issues.Select(i => i.Id).ToArray();
        }

        var queue = new ScrapeReviewQueue(Path.Combine(_root, "queue.json"));
        queue.Add(new[]
        {
            new ScrapeReviewItem(ids[0], "X-Men #12", "Two close runs", DateTime.UtcNow),
            new ScrapeReviewItem(ids[1], "Avengers #30", "Cover didn't confirm", DateTime.UtcNow),
            new ScrapeReviewItem(ids[2], "Spawn #350", "No results on Metron", DateTime.UtcNow),
        });
        var vm = new ScrapeReviewQueueDialogViewModel(queue, NewContext, _ => { });
        vm.Groups[0].IsTicked = true;
        return vm;
    }

    private static Window Show(Control content, int width, int height)
    {
        var window = new Window
        {
            Content = new Border { Padding = new Thickness(24), Child = content, Background = (IBrush)Application.Current!.FindResource("PbSurface2Brush")! },
            Width = width, Height = height,
        };
        window.Show();
        FocusTestHarness.RunLayout(window);
        return window;
    }

    [Fact]
    public void The_header_shows_counts_and_pause_and_the_summary_offers_undo_and_review()
    {
        FoundationStyleTests.WithFoundation("default", () =>
        {
            var header = new ScrapeBatchHeaderView { DataContext = Header() };
            var headerWindow = Show(header, 960, 140);
            var texts = header.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains("2 applied", texts);
            Assert.Contains("1 need you", texts);
            Assert.Contains(header.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "Pause" && b.IsEffectivelyVisible);
            headerWindow.Close();

            var summary = new ScrapeBatchSummaryDialogView { DataContext = Summary() };
            var summaryWindow = Show(summary, 760, 640);
            var buttons = summary.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
            Assert.Contains(buttons, b => Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "ScrapeSummaryUndo");
            Assert.Contains(buttons, b => b.Content as string == "Review all 2");
            Assert.Contains(buttons, b => b.Content as string == "Search again");
            Assert.Contains(buttons, b => b.Content as string == "Try again");
            summaryWindow.Close();

            var preview = new ScrapePreviewDialogView { DataContext = Preview() };
            var previewWindow = Show(preview, 960, 620);
            var fieldList = preview.GetVisualDescendants().OfType<ItemsControl>().Single(i => Avalonia.Automation.AutomationProperties.GetAutomationId(i) == "ScrapePreviewFields");
            Assert.Equal(5, fieldList.ItemCount);
            Assert.Contains(preview.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "Apply 6 changes");
            previewWindow.Close();

            var panel = new SeriesScraperPanelView { DataContext = Panel() };
            var panelWindow = Show(panel, 480, 300);
            var panelTexts = panel.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains("Batman (2027) · Metron", panelTexts);
            Assert.Contains("1 new issue out since", panelTexts);
            panelWindow.Close();
        });
    }

    private static SeriesScraperPanelViewModel Panel() => new("Batman", () => Task.FromResult(""),
        () => new SeriesScrapeSummary(new[] { new SeriesSourceLink(ComicProvider.Metron, "17270", "Batman", 2027) }, 3, 3, DateTime.UtcNow.AddDays(-2), 1),
        changeMatch: () => Task.FromResult(""));

    [Fact]
    public void RenderScrapeFlow()
    {
        string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(outDir))
        {
            return;
        }

        Directory.CreateDirectory(outDir);
        foreach (string theme in new[] { "default", "daylight", "matrix" })
        {
            FoundationStyleTests.WithFoundation(theme, () =>
            {
                Save(new ScrapeBatchHeaderView { DataContext = Header() }, 960, 140, Path.Combine(outDir, $"flow-header-{theme}.png"));
                Save(new ScrapeBatchSummaryDialogView { DataContext = Summary() }, 760, 640, Path.Combine(outDir, $"flow-summary-{theme}.png"));
                Save(new ScrapeReviewQueueDialogView { DataContext = Queue() }, 760, 560, Path.Combine(outDir, $"flow-queue-{theme}.png"));
                Save(new ScrapePreviewDialogView { DataContext = Preview() }, 960, 620, Path.Combine(outDir, $"flow-preview-{theme}.png"));
                Save(new SeriesScraperPanelView { DataContext = Panel() }, 480, 300, Path.Combine(outDir, $"flow-panel-{theme}.png"));
            });
        }

        static void Save(Control view, int width, int height, string path)
        {
            var window = Show(view, width, height);
            var shot = new RenderTargetBitmap(new PixelSize(width, height));
            shot.Render(window);
            shot.Save(path, PngBitmapEncoderOptions.Default);
            window.Close();
        }
    }
}
