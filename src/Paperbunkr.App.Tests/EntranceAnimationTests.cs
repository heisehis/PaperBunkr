using System.Diagnostics;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Tests;

public class EntranceAnimationTests
{
    private static long Ms(double milliseconds) => (long)(milliseconds * Stopwatch.Frequency / 1000.0);

    [Fact]
    public void NeverArmed_IsClosed()
    {
        var window = new EntranceAnimation.EntranceWindow();

        Assert.False(window.IsOpen(Ms(0)));
        Assert.False(window.IsOpen(Ms(10_000)));
    }

    [Fact]
    public void Armed_OpensAtTheFirstQuery_AndStaysOpenForTheDuration()
    {
        var window = new EntranceAnimation.EntranceWindow();
        window.Arm();

        Assert.True(window.IsOpen(Ms(1_000)));
        Assert.True(window.IsOpen(Ms(1_499)));
        Assert.False(window.IsOpen(Ms(1_501)));
        Assert.False(window.IsOpen(Ms(60_000)));
    }

    [Fact]
    public void ASlowFirstLayout_CannotExpireTheWindow()
    {
        var window = new EntranceAnimation.EntranceWindow();
        window.Arm();

        Assert.True(window.IsOpen(Ms(30_000)));
        Assert.True(window.IsOpen(Ms(30_400)));
    }

    [Fact]
    public void ArmingAgain_ReopensAtTheNextQuery()
    {
        var window = new EntranceAnimation.EntranceWindow();
        window.Arm();
        Assert.True(window.IsOpen(Ms(0)));
        Assert.False(window.IsOpen(Ms(2_000)));

        window.Arm();

        Assert.True(window.IsOpen(Ms(5_000)));
        Assert.True(window.IsOpen(Ms(5_300)));
        Assert.False(window.IsOpen(Ms(5_600)));
    }

    [Fact]
    public void Duration_IsHalfASecond()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(500), EntranceAnimation.EntranceWindow.Duration);
    }
}
