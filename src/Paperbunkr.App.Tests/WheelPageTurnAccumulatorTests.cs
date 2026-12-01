using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

public class WheelPageTurnAccumulatorTests
{
    [Theory]
    [InlineData(-1.0, 1)]
    [InlineData(1.0, -1)]
    [InlineData(-3.0, 1)]
    public void FullDetent_TurnsImmediately(double deltaY, int expected)
    {
        var acc = new WheelPageTurnAccumulator();
        Assert.Equal(expected, acc.Accumulate(WheelPageTurnAccumulator.ForwardScalar(0, deltaY)));
    }

    [Fact]
    public void RepeatedFullDetents_TurnEveryTime()
    {
        var acc = new WheelPageTurnAccumulator();
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(1, acc.Accumulate(WheelPageTurnAccumulator.ForwardScalar(0, -1.0)));
        }
    }

    [Fact]
    public void SubDetentDeltas_DoNotTurnUntilAFullDetentAccumulates()
    {
        var acc = new WheelPageTurnAccumulator();

        Assert.Equal(0, acc.Accumulate(0.3));
        Assert.Equal(0, acc.Accumulate(0.3));
        Assert.Equal(0, acc.Accumulate(0.3));
        Assert.Equal(1, acc.Accumulate(0.3));
        Assert.Equal(0, acc.Accumulate(0.3));
    }

    [Fact]
    public void OneLongSwipe_TurnsRoughlyProportionalToDistance_NotPerEvent()
    {
        var acc = new WheelPageTurnAccumulator();
        int turns = 0;
        for (int i = 0; i < 20; i++)
        {
            if (acc.Accumulate(0.25) != 0)
            {
                turns++;
            }
        }

        Assert.Equal(5, turns);
    }

    [Fact]
    public void ReversingDirection_ClearsPartialBuildup()
    {
        var acc = new WheelPageTurnAccumulator();

        acc.Accumulate(0.6);
        Assert.Equal(0, acc.Accumulate(-0.6));
        Assert.Equal(-1, acc.Accumulate(-0.6));
    }

    [Fact]
    public void Reset_DropsPartialBuildup()
    {
        var acc = new WheelPageTurnAccumulator();

        acc.Accumulate(0.9);
        acc.Reset();
        Assert.Equal(0, acc.Accumulate(0.9));
    }

    [Theory]
    [InlineData(0, -1.0, true)]
    [InlineData(0, 1.0, false)]
    [InlineData(1.0, 0, true)]
    [InlineData(-1.0, 0, false)]
    public void ForwardScalar_MatchesPageCanvasConvention(double deltaX, double deltaY, bool forward)
    {
        double scalar = WheelPageTurnAccumulator.ForwardScalar(deltaX, deltaY);
        Assert.Equal(forward, scalar > 0);
    }

    [Fact]
    public void ZeroDelta_IsNoOp()
    {
        var acc = new WheelPageTurnAccumulator();
        Assert.Equal(0, acc.Accumulate(0));
    }
}
