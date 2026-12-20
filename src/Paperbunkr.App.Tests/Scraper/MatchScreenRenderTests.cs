using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Paperbunkr.App.Scraper;
using Paperbunkr.App.Tests.Theming;
using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Tests.Scraper;

[Collection(nameof(AvaloniaTestCollection))]
public class MatchScreenRenderTests
{
    private static ComicVineVolumeSearchResult Run(int id, string name, int year, int count, string publisher = "DC Comics", int? ended = null) =>
        new(id, name, year.ToString(System.Globalization.CultureInfo.InvariantCulture), publisher, count, null, EndYear: ended);

    private static ScoredVolume Scored(ComicVineVolumeSearchResult volume) =>
        new(volume, MatchScoreCalculator.Explain("Batman", null, "1", 2027, volume, false, 2026));

    private static ComicVineMatchReviewDialogViewModel Dialog()
    {
        var ranked = new RankedSearch(new[]
        {
            Scored(Run(1, "Batman", 2016, 150, ended: 2021)),
            Scored(Run(2, "Batman", 2027, 3)),
            Scored(Run(3, "Absolute Batman", 2024, 20)),
            Scored(Run(4, "Batman 2026 Annual", 2027, 1)),
            Scored(Run(5, "Batman", 2016, 60, "Panini Comics")),
            new ScoredVolume(Run(6, "The Batman Who Laughs", 2019, 7), new MatchScore(-97, new[]
            {
                new ScoreReason(ScoreReasonKind.Name, 3, "Name: 1 of 1 words match, 3 extra"),
                new ScoreReason(ScoreReasonKind.IssueBeyondCount, -100, "Only 7 issues, this is #9"),
            })),
        }, "Batman #1", 2027, "1");
        var issues = new[]
        {
            new ComicVineIssueSummary(10, "1", "Men of Vision", null),
            new ComicVineIssueSummary(11, "2", "Men of Vision, Part 2", null),
            new ComicVineIssueSummary(12, "3", "Men of Vision, Part 3", null),
        };
        return new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", ranked, (_, _, _) => Task.FromResult(RankedSearch.Empty()), _ => { },
            showCovers: true, settings: new ScrapeSettings(),
            loadIssues: _ => Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(issues),
            coverSimilarity: (issue, _, _) => Task.FromResult<double?>(issue?.Id == 10 ? 0.94 : 0.31));
    }

    private static void WithDataGridTheme(string theme, Action body) =>
        FoundationStyleTests.WithFoundation(theme, () =>
        {
            var app = Application.Current!;
            var dataGridTheme = new StyleInclude(new Uri("avares://Paperbunkr.App/")) { Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml") };
            var before = app.RequestedThemeVariant;
            app.Styles.Add(dataGridTheme);
            app.RequestedThemeVariant = theme == "daylight" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
            try
            {
                body();
            }
            finally
            {
                app.RequestedThemeVariant = before;
                app.Styles.Remove(dataGridTheme);
            }
        });

    private static Window Show(Control content)
    {
        var window = new Window
        {
            Content = new Border { Padding = new Thickness(24), Child = content, Background = (IBrush)Application.Current!.FindResource("PbSurface2Brush")! },
            Width = 960, Height = 680,
        };
        window.Show();
        FocusTestHarness.RunLayout(window);
        return window;
    }

    [Fact]
    public void Runs_are_grouped_by_kind_rows_expand_in_place_and_the_side_pane_lists_the_runs_issues()
    {
        WithDataGridTheme("default", () =>
        {
            var vm = Dialog();
            var view = new ComicVineMatchReviewDialogView { DataContext = vm };
            var window = Show(view);

            var headers = view.GetVisualDescendants().OfType<DataGridRowGroupHeader>().Where(h => h.IsVisible).ToList();
            Assert.Equal(new[] { "Same name", "Similar names", "Annuals & specials", "Other-language reprints" },
                headers.Select(h => (h.DataContext as DataGridCollectionViewGroup)?.Key as string));

            var rows = view.GetVisualDescendants().OfType<DataGridRow>().ToList();
            var laughs = rows.Single(r => (r.DataContext as ComicVineMatchCandidateViewModel)?.Volume.Id == 6);
            Assert.Contains("unlikely", laughs.Classes);
            Assert.StartsWith("Score", Avalonia.Automation.AutomationProperties.GetHelpText(laughs));

            vm.ToggleExpandCommand.Execute(vm.Candidates.Single(c => c.Volume.Id == 2));
            FocusTestHarness.RunLayout(window);
            var expanded = view.GetVisualDescendants().OfType<DataGridRow>().Single(r => (r.DataContext as ComicVineMatchCandidateViewModel)?.Volume.Id == 2);
            Assert.True(expanded.AreDetailsVisible);
            Assert.Contains(expanded.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "#1 fits in 3 issues");

            var issueList = view.GetVisualDescendants().OfType<ListBox>().Single(l => Avalonia.Automation.AutomationProperties.GetAutomationId(l) == "ScrapeMatchIssues");
            Assert.Equal(3, issueList.ItemCount);
            Assert.Equal(10, vm.SelectedIssue!.Summary.Id);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Cover match 94%");

            vm.ShowGridCommand.Execute(null);
            FocusTestHarness.RunLayout(window);
            var grid = view.GetVisualDescendants().OfType<ItemsControl>().Single(i => Avalonia.Automation.AutomationProperties.GetAutomationId(i) == "ScrapeMatchCoverGrid");
            Assert.True(grid.IsEffectivelyVisible);
            window.Close();
        });
    }

    [Fact]
    public void Columns_follow_the_picker()
    {
        WithDataGridTheme("default", () =>
        {
            var vm = Dialog();
            var view = new ComicVineMatchReviewDialogView { DataContext = vm };
            var window = Show(view);
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();

            Assert.False(grid.Columns.Single(c => Equals(c.Tag, "Status")).IsVisible);
            vm.Columns.Single(c => c.Key == "Status").IsVisible = true;
            vm.Columns.Single(c => c.Key == "Publisher").IsVisible = false;

            Assert.True(grid.Columns.Single(c => Equals(c.Tag, "Status")).IsVisible);
            Assert.False(grid.Columns.Single(c => Equals(c.Tag, "Publisher")).IsVisible);
            window.Close();
        });
    }

    [Fact]
    public void RenderMatchScreen()
    {
        string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(outDir))
        {
            return;
        }

        Directory.CreateDirectory(outDir);
        foreach (string theme in new[] { "default", "daylight", "matrix" })
        {
            WithDataGridTheme(theme, () =>
            {
                var vm = Dialog();
                vm.ToggleExpandCommand.Execute(vm.Candidates.Single(c => c.Volume.Id == 2));
                var window = Show(new ComicVineMatchReviewDialogView { DataContext = vm });
                var shot = new RenderTargetBitmap(new PixelSize(960, 680));
                shot.Render(window);
                shot.Save(Path.Combine(outDir, $"match-screen-{theme}.png"), PngBitmapEncoderOptions.Default);
                vm.ShowGridCommand.Execute(null);
                FocusTestHarness.RunLayout(window);
                var gridShot = new RenderTargetBitmap(new PixelSize(960, 680));
                gridShot.Render(window);
                gridShot.Save(Path.Combine(outDir, $"match-screen-grid-{theme}.png"), PngBitmapEncoderOptions.Default);
                window.Close();
            });
        }
    }
}
