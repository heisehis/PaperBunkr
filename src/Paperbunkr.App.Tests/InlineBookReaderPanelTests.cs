using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Paperbunkr.App.Models;
using Paperbunkr.App.Views;
using static Paperbunkr.App.Tests.FocusTestHarness;
using static Paperbunkr.App.Tests.Theming.FoundationStyleTests;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class InlineBookReaderPanelTests
{
    [Fact]
    public void InlineDrawer_StaysInVisualTreeAndTracksOpenState()
    {
        TestAppBuilder.EnsureInitialized();
        var drawer = new ReaderListDrawer { IsInline = true, DrawerContent = new TextBlock { Text = "Contents" } };

        Assert.NotNull(drawer.Content);
        Assert.False(drawer.IsVisible);
        drawer.IsOpen = true;
        Assert.True(drawer.IsVisible);
        drawer.IsOpen = false;
        Assert.False(drawer.IsVisible);
        Assert.NotNull(drawer.Content);
    }

    [Fact]
    public void InlineSettings_StaysInVisualTreeAndTracksOpenState()
    {
        TestAppBuilder.EnsureInitialized();
        var sheet = new ReaderSettingsSheet { IsInline = true };

        Assert.NotNull(sheet.Content);
        Assert.False(sheet.IsVisible);
        sheet.IsOpen = true;
        Assert.True(sheet.IsVisible);
        sheet.IsOpen = false;
        Assert.False(sheet.IsVisible);
    }

    [Fact]
    public void InlineSettings_WrapsLongTextWithinNarrowPanel()
    {
        WithFoundation("default", () =>
        {
            using var styles = AppStyles();
            var sheet = new ReaderSettingsSheet
            {
                IsInline = true,
                IsOpen = true,
                HasReadingAids = true,
                Settings = new BookReaderSettings(),
            };
            var panelContent = new Grid
            {
                RowDefinitions = new RowDefinitions
                {
                    new RowDefinition(GridLength.Auto),
                    new RowDefinition(GridLength.Star),
                },
                Children =
                {
                    new Border { Height = 44 },
                    sheet,
                },
            };
            Grid.SetRow(sheet, 1);
            var panel = new Border
            {
                Width = 356,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                BorderThickness = new Thickness(1, 0, 0, 0),
                Child = panelContent,
            };
            sheet.OverlayReference = panel;
            var window = new Window { Content = new Grid { Children = { panel } }, Width = 1366, Height = 768 };
            window.Show();
            RunLayout(window);

            var explanation = sheet.GetVisualDescendants().OfType<TextBlock>()
                .Single(block => block.Text?.StartsWith("Paged shows one screen", StringComparison.Ordinal) == true);

            Assert.True(explanation.Bounds.Width is >= 250 and <= 356,
                $"Text width {explanation.Bounds.Width}; panel {panel.Bounds.Width}; settings card {sheet.FindNameScope()!.Find<Border>("SheetCard")!.Bounds.Width}");
            Assert.Equal(panel.Bounds.Width, sheet.FindNameScope()!.Find<Grid>("OverlayRoot")!.Bounds.Width);
            Assert.True(explanation.Bounds.Height > explanation.FontSize * 2,
                $"Expected the full layout guidance to wrap; height was {explanation.Bounds.Height}");
            var settingsScroller = sheet.GetVisualDescendants().OfType<ScrollViewer>()
                .Single(scroller => scroller.Bounds.Width > 300);
            Assert.Equal(Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, settingsScroller.HorizontalScrollBarVisibility);

            window.Close();
        });
    }
}
