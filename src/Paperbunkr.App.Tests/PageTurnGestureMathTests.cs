using Avalonia;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

public class PageTurnGestureMathTests
{
    private static readonly Size Canvas = new(1000, 800);

    [Theory]
    [InlineData(200, false)]
    [InlineData(800, true)]
    [InlineData(500, true)]
    public void ResolveZone_TwoWay_Horizontal(double x, bool expectedForward)
    {
        Assert.Equal(expectedForward, PageTurnGestureMath.ResolveZone(new Point(x, 400), Canvas, vertical: false, divisions: 2));
    }

    [Theory]
    [InlineData(150, false)]
    [InlineData(650, true)]
    public void ResolveZone_TwoWay_Vertical(double y, bool expectedForward)
    {
        Assert.Equal(expectedForward, PageTurnGestureMath.ResolveZone(new Point(500, y), Canvas, vertical: true, divisions: 2));
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(900, true)]
    [InlineData(500, null)]
    public void ResolveZone_ThreeWay_Horizontal(double x, bool? expected)
    {
        Assert.Equal(expected, PageTurnGestureMath.ResolveZone(new Point(x, 400), Canvas, vertical: false, divisions: 3));
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(700, true)]
    [InlineData(400, null)]
    public void ResolveZone_ThreeWay_Vertical(double y, bool? expected)
    {
        Assert.Equal(expected, PageTurnGestureMath.ResolveZone(new Point(500, y), Canvas, vertical: true, divisions: 3));
    }

    [Fact]
    public void ResolveZone_ZeroExtent_ReturnsNull()
    {
        Assert.Null(PageTurnGestureMath.ResolveZone(new Point(0, 0), new Size(0, 0), vertical: false, divisions: 2));
    }

    [Fact]
    public void ResolveFlick_Horizontal_FlickLeft_IsForward()
    {
        Assert.True(PageTurnGestureMath.ResolveFlick(new Vector(-120, 5), vertical: false, minDistance: 60));
    }

    [Fact]
    public void ResolveFlick_Horizontal_FlickRight_IsBackward()
    {
        Assert.False(PageTurnGestureMath.ResolveFlick(new Vector(120, 5), vertical: false, minDistance: 60));
    }

    [Fact]
    public void ResolveFlick_Vertical_FlickUp_IsForward()
    {
        Assert.True(PageTurnGestureMath.ResolveFlick(new Vector(5, -120), vertical: true, minDistance: 60));
    }

    [Fact]
    public void ResolveFlick_Vertical_FlickDown_IsBackward()
    {
        Assert.False(PageTurnGestureMath.ResolveFlick(new Vector(5, 120), vertical: true, minDistance: 60));
    }

    [Fact]
    public void ResolveFlick_BelowMinDistance_ReturnsNull()
    {
        Assert.Null(PageTurnGestureMath.ResolveFlick(new Vector(-40, 2), vertical: false, minDistance: 60));
    }

    [Fact]
    public void ResolveFlick_TooDiagonal_ReturnsNull()
    {
        Assert.Null(PageTurnGestureMath.ResolveFlick(new Vector(-100, -100), vertical: false, minDistance: 60));
        Assert.Null(PageTurnGestureMath.ResolveFlick(new Vector(-100, -120), vertical: false, minDistance: 60));
    }

    [Fact]
    public void ResolveFlick_VerticalGestureIgnoresHorizontalFlick()
    {
        Assert.Null(PageTurnGestureMath.ResolveFlick(new Vector(-200, 10), vertical: true, minDistance: 60));
    }
}
