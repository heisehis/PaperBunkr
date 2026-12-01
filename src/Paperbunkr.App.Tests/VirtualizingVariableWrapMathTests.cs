using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Tests;

public class VirtualizingVariableWrapMathTests
{
    [Fact]
    public void ComputeLayout_PacksItemsLeftToRight_WrappingWhenTheNextItemWouldOverflow()
    {
        double[] widths = { 100, 100, 100, 100 };
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 330, itemHeight: 150, itemSpacing: 10, lineSpacing: 12);

        Assert.Equal(new[] { 0, 0, 0, 1 }, layout.RowOfItem);
        Assert.Equal(new[] { 0.0, 110.0, 220.0, 0.0 }, layout.XOfItem);
        Assert.Equal(2, layout.TotalRows);
        Assert.Equal(2 * (150 + 12) - 12, layout.TotalHeight);
    }

    [Fact]
    public void ComputeLayout_WideAndNarrowTilesShareARow_UntilTheRowIsFull()
    {
        double[] widths = { 220, 90, 90, 90 };
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 500, itemHeight: 146, itemSpacing: 10, lineSpacing: 10);

        Assert.Equal(new[] { 0, 0, 0, 1 }, layout.RowOfItem);
        Assert.Equal(3, layout.FirstItemOfRow[1]);
    }

    [Fact]
    public void ComputeLayout_AlwaysPlacesAtLeastOneItemPerRow_EvenIfItAloneOverflows()
    {
        double[] widths = { 600, 600, 600 };
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 300, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);

        Assert.Equal(new[] { 0, 1, 2 }, layout.RowOfItem);
        Assert.Equal(3, layout.TotalRows);
    }

    [Fact]
    public void ComputeLayout_FirstItemOfRow_HasOneEntryPerRowPlusACountSentinel()
    {
        double[] widths = { 100, 100, 100, 100, 100 };
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 330, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);

        Assert.Equal(2, layout.TotalRows);
        Assert.Equal(new[] { 0, 3, 5 }, layout.FirstItemOfRow);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(150)]
    public void ComputeLayout_ReturnsEmpty_ForDegenerateInputs(double itemHeight)
    {
        var empty = VirtualizingVariableWrapMath.ComputeLayout(
            itemHeight == 0 ? new[] { 100.0 } : System.Array.Empty<double>(),
            availableWidth: 500, itemHeight: itemHeight, itemSpacing: 10, lineSpacing: 10);

        Assert.Equal(0, empty.TotalRows);
        Assert.Equal(0, empty.TotalHeight);
    }

    [Fact]
    public void ComputeLayout_ReturnsEmpty_ForInfiniteAvailableWidth()
    {
        var layout = VirtualizingVariableWrapMath.ComputeLayout(
            new[] { 100.0, 120.0 }, availableWidth: double.PositiveInfinity, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(0, layout.TotalRows);
    }

    [Fact]
    public void ComputeRealizedRange_PicksItemsWhoseRowsIntersectTheViewport_PlusBuffer()
    {
        double[] widths = System.Linq.Enumerable.Repeat(100.0, 12).ToArray();
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 330, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(4, layout.TotalRows);

        var range = VirtualizingVariableWrapMath.ComputeRealizedRange(layout, viewportTop: 320, viewportBottom: 480, itemHeight: 150, lineSpacing: 10, bufferRows: 1);
        Assert.Equal(3, range.FirstIndex);
        Assert.Equal(11, range.LastIndex);
    }

    [Fact]
    public void ComputeRealizedRange_ClampsToRealItems_AtBothEnds()
    {
        double[] widths = System.Linq.Enumerable.Repeat(100.0, 10).ToArray();
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 300, itemHeight: 100, itemSpacing: 10, lineSpacing: 10);

        var whole = VirtualizingVariableWrapMath.ComputeRealizedRange(layout, viewportTop: 0, viewportBottom: 100000, itemHeight: 100, lineSpacing: 10, bufferRows: 2);
        Assert.Equal(0, whole.FirstIndex);
        Assert.Equal(9, whole.LastIndex);
    }

    [Fact]
    public void ComputeRealizedRange_IsEmpty_ForAnEmptyLayout()
    {
        var range = VirtualizingVariableWrapMath.ComputeRealizedRange(VariableWrapLayout.Empty, 0, 500, 150, 10, 2);
        Assert.True(range.IsEmpty);
    }

    [Fact]
    public void NearestInRow_ReturnsTheItemClosestInXToTheAnchor()
    {
        double[] widths = { 100, 100, 100, 80, 200, 90 };
        var layout = VirtualizingVariableWrapMath.ComputeLayout(widths, availableWidth: 500, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(2, layout.TotalRows);

        Assert.Equal(5, VirtualizingVariableWrapMath.NearestInRow(layout, targetRow: 1, anchorX: 225));
    }

    [Fact]
    public void NearestInRow_ReturnsMinusOne_ForARowOutOfRange()
    {
        var layout = VirtualizingVariableWrapMath.ComputeLayout(new[] { 100.0, 100.0 }, availableWidth: 300, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(-1, VirtualizingVariableWrapMath.NearestInRow(layout, targetRow: -1, anchorX: 0));
        Assert.Equal(-1, VirtualizingVariableWrapMath.NearestInRow(layout, targetRow: 5, anchorX: 0));
    }
}
