using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class AnimatedStackPanelTests
{
    private static void Layout(Window window) => window.GetLayoutManager()?.ExecuteLayoutPass();

    private static Border MakeItem(double height) => new() { Height = height, Width = 100 };

    [Fact]
    public void RemovingAChild_JumpsSurvivorsToTheirPreMoveOffset()
    {
        var top = MakeItem(40);
        var middle = MakeItem(40);
        var bottom = MakeItem(40);
        var panel = new AnimatedStackPanel { Children = { top, middle, bottom } };
        var window = new Window { Content = panel, Width = 200, Height = 400 };
        window.Show();
        Layout(window);

        Assert.True(bottom.RenderTransform is null || bottom.RenderTransform == TransformOperations.Identity);

        panel.Children.Remove(middle);
        Layout(window);

        Assert.NotNull(bottom.RenderTransform);
        Assert.NotEqual(TransformOperations.Identity, bottom.RenderTransform);
    }

    [Fact]
    public void NoPositionChange_NeverTouchesRenderTransform()
    {
        var only = MakeItem(40);
        var panel = new AnimatedStackPanel { Children = { only } };
        var window = new Window { Content = panel, Width = 200, Height = 400 };
        window.Show();
        Layout(window);

        Layout(window);

        Assert.True(only.RenderTransform is null || only.RenderTransform == TransformOperations.Identity);
    }
}
