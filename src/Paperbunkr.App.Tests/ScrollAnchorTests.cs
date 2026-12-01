using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

public class ScrollAnchorTests
{
    private static readonly double[] Even = [1000, 1000, 1000, 1000, 1000];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(999, 0)]
    [InlineData(1000, 1)]
    [InlineData(2500, 2)]
    [InlineData(4999, 4)]
    public void FirstVisibleIndex_IsTheFirstPageEndingBeyondTheOffset(double offset, int expected)
    {
        Assert.Equal(expected, ScrollAnchor.FirstVisibleIndex(Even, gap: 0, offset));
    }

    [Fact]
    public void FirstVisibleIndex_PastEveryPage_IsMinusOne()
    {
        Assert.Equal(-1, ScrollAnchor.FirstVisibleIndex(Even, gap: 0, 5000));
    }

    [Fact]
    public void FirstVisibleIndex_CountsTheGapBetweenPages()
    {
        Assert.Equal(1, ScrollAnchor.FirstVisibleIndex([100, 100, 100], gap: 50, 120));
    }

    [Fact]
    public void OffsetDelta_PageAboveTheViewportGrows_ShiftsByTheGrowth()
    {
        Assert.Equal(300, ScrollAnchor.OffsetDelta(Even, 0, scrollOffset: 2400, changedIndex: 1, newMainSize: 1300));
    }

    [Fact]
    public void OffsetDelta_PageAboveTheViewportShrinks_ShiftsBackwards()
    {
        Assert.Equal(-250, ScrollAnchor.OffsetDelta(Even, 0, 2400, 0, 750));
    }

    [Fact]
    public void OffsetDelta_TheFirstVisiblePageItself_NeedsNoCorrection()
    {
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 2400, 2, 1500));
    }

    [Fact]
    public void OffsetDelta_PagesBelowTheViewportTop_NeedNoCorrection()
    {
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 2400, 3, 1500));
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 2400, 4, 200));
    }

    [Fact]
    public void OffsetDelta_AtTheVeryTop_HasNothingAbove()
    {
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 0, 0, 1800));
    }

    [Fact]
    public void OffsetDelta_NoChange_IsZero()
    {
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 2400, 1, 1000));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void OffsetDelta_OutOfRangeIndex_IsZero(int index)
    {
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 2400, index, 1500));
    }

    [Fact]
    public void OffsetDelta_OffsetPastEverything_IsZero()
    {
        Assert.Equal(0, ScrollAnchor.OffsetDelta(Even, 0, 9999, 0, 1500));
    }

    [Fact]
    public void Anchoring_KeepsTheFirstVisiblePageTopOnScreen()
    {
        double gap = 10;
        double[] before = [800, 900, 1000, 1100];
        double offset = 2000;
        int firstVisible = ScrollAnchor.FirstVisibleIndex(before, gap, offset);
        double topBefore = StackTop(before, gap, firstVisible) - offset;

        double[] after = [800, 1250, 1000, 1100];
        double delta = ScrollAnchor.OffsetDelta(before, gap, offset, 1, 1250);
        double topAfter = StackTop(after, gap, firstVisible) - (offset + delta);

        Assert.Equal(topBefore, topAfter, precision: 6);
    }

    private static double StackTop(double[] sizes, double gap, int index)
    {
        double top = 0;
        for (int i = 0; i < index; i++)
        {
            top += sizes[i] + gap;
        }

        return top;
    }
}
