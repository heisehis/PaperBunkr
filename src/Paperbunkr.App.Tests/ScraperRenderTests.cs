using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;

using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ScraperRenderTests
{
    [Fact]
    public void TheMatchAndSummaryDialogs_FitTheCardAtTheSmallestScreen()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();

                var match = new ComicVineMatchReviewDialogView
                {
                    DataContext = new ComicVineMatchReviewDialogViewModel(
                        "Batman #3", "Batman",
                        ScoredFixtures.Ranked(
                            (new ComicVineVolumeSearchResult(1, "Batman", "1990", "DC Comics", 50, null), 112.0),
                            (new ComicVineVolumeSearchResult(2, "Batman Annual", "1991", "DC Comics", 12, null), 80.0),
                            (new ComicVineVolumeSearchResult(3, "Batman Family", "1975", "DC Comics", 20, null), 61.0)),
                        (_, _, _) => Task.FromResult(RankedSearch.Empty()), _ => { },
                        loadIssues: _ => Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(Array.Empty<ComicVineIssueSummary>())),
                };
                var summary = new ScrapeBatchSummaryDialogView
                {
                    DataContext = new ScrapeBatchSummaryDialogViewModel(
                        new ScrapeBatchResult(new[]
                        {
                            new ScrapeBookOutcome(1, "Batman #3", ScrapeOutcomeKind.Applied, "Matched \"Batman\""),
                            new ScrapeBookOutcome(2, "Hunger #1", ScrapeOutcomeKind.NoMatchFound, "Nothing close"),
                        }), () => { }),
                };

                foreach (var (view, size, name) in new (Control, DialogSize, string)[] { (match, DialogSize.Large, "scraper-match.png"), (summary, DialogSize.Medium, "scraper-summary.png") })
                {
                    var chrome = (IModalChrome)view;
                    var footer = chrome.TakeModalFooter();
                    var card = new DialogCard
                    {
                        Size = size,
                        Title = chrome.ModalTitle,
                        Subtitle = chrome.ModalSubtitle,
                        ShowCloseButton = chrome.ModalShowClose,
                        IsBodyScrollable = chrome.ModalBodyScrolls,
                        Footer = footer,
                        Content = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { view } },
                    };
                    Grid.SetRow(view, 1);
                    var window = new Window { Width = 1366, Height = 768, Content = card };
                    window.Show();
                    RunLayout(window);

                    Assert.True(card.Bounds.Bottom <= 768, $"{name}: card bottom {card.Bounds.Bottom}");
                    Assert.NotNull(footer);
                    var origin = ((Control)footer!).TranslatePoint(new Point(0, 0), window);
                    Assert.True(origin is { } o && o.Y + ((Control)footer).Bounds.Height <= 768, $"{name}: footer visible");

                    string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
                    if (!string.IsNullOrEmpty(folder))
                    {
                        Directory.CreateDirectory(folder);
                        using var bitmap = new RenderTargetBitmap(new PixelSize(1366, 768));
                        bitmap.Render(window);
                        bitmap.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
                    }

                    window.Close();
                }
            });
            return 0;
        });
    }
}
