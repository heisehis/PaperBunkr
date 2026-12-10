using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Paperbunkr.App.Controls;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests.Controls;

[Collection(nameof(AvaloniaTestCollection))]
public class VirtualizingWrapPanelRecycleTests
{
    private sealed record Row(int Id);

    private int _built;

    private (Window Window, ScrollViewer Scroll, ItemsControl Items) Show(IReadOnlyList<Row> rows)
    {
        var items = new ItemsControl
        {
            ItemsSource = rows,
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingWrapPanel { ItemWidth = 100, ItemHeight = 100, ItemSpacing = 0, LineSpacing = 0 }),
            ItemTemplate = new FuncDataTemplate<Row>((_, _) =>
            {
                _built++;
                return new TextBlock { [!TextBlock.TextProperty] = new Binding(nameof(Row.Id)) };
            }, supportsRecycling: true),
        };
        var scroll = new ScrollViewer { Content = items };
        var window = new Window { Content = scroll, Width = 500, Height = 400 };
        window.Show();
        RunLayout(window);
        return (window, scroll, items);
    }

    private static List<(Row Expected, TextBlock View)> Visible(ItemsControl items) =>
        items.ItemsPanelRoot!.Children
            .Where(c => c.IsVisible)
            .Select(c => ((Row)items.Items[items.IndexFromContainer(c)]!, (TextBlock)((ContentPresenter)c).Child!))
            .ToList();

    [Fact]
    public void Scrolling_ReusesTheBuiltItemViews_AndEachShowsItsOwnItem()
    {
        WithThemeAndTokens(() =>
        {
            var rows = Enumerable.Range(0, 2000).Select(i => new Row(i)).ToList();
            var (window, scroll, items) = Show(rows);
            int builtAtTop = _built;
            var viewsAtTop = Visible(items).Select(v => v.View).ToHashSet();

            for (int step = 1; step <= 12; step++)
            {
                scroll.Offset = new Vector(0, step * 1000);
                RunLayout(window);
            }

            var visible = Visible(items);
            Assert.NotEmpty(visible);
            Assert.All(visible, v =>
            {
                Assert.Same(v.Expected, v.View.DataContext);
                Assert.Equal(v.Expected.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), v.View.Text);
            });
            Assert.True(_built <= builtAtTop * 2, $"built {_built} views for {builtAtTop} on screen");
            Assert.Contains(visible, v => viewsAtTop.Contains(v.View));
            window.Close();
        });
    }

    [Fact]
    public void ReplacingTheItems_LeavesNoHiddenViewHoldingAnOldItem()
    {
        WithThemeAndTokens(() =>
        {
            var (window, scroll, items) = Show(Enumerable.Range(0, 500).Select(i => new Row(i)).ToList());
            scroll.Offset = new Vector(0, 3000);
            RunLayout(window);

            var fresh = Enumerable.Range(1000, 50).Select(i => new Row(i)).ToList();
            items.ItemsSource = fresh;
            scroll.Offset = default;
            RunLayout(window);

            foreach (var container in items.ItemsPanelRoot!.Children.OfType<ContentPresenter>())
            {
                Assert.True(container.Content is null || fresh.Contains((Row)container.Content), $"a view still holds {container.Content}");
            }

            Assert.All(Visible(items), v => Assert.Same(v.Expected, v.View.DataContext));
            window.Close();
        });
    }
}
