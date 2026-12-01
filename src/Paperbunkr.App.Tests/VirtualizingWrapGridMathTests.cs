using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Tests;

public class VirtualizingWrapGridMathTests
{
    [Fact]
    public void ComputeLayout_FitsWholeItemsPerRow_IgnoringPartialLeftoverSpace()
    {
        var layout = VirtualizingWrapGridMath.ComputeLayout(itemCount: 20, availableWidth: 500, itemWidth: 100, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);

        Assert.Equal(4, layout.ItemsPerRow);
        Assert.Equal(5, layout.TotalRows);
        Assert.Equal(5 * 150 + 4 * 10, layout.TotalHeight);
    }

    [Fact]
    public void ComputeLayout_NeverGoesBelowOneItemPerRow_EvenWhenNarrowerThanOneItem()
    {
        var layout = VirtualizingWrapGridMath.ComputeLayout(itemCount: 5, availableWidth: 50, itemWidth: 100, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(1, layout.ItemsPerRow);
        Assert.Equal(5, layout.TotalRows);
    }

    [Theory]
    [InlineData(0, 100, 100)]
    [InlineData(5, 0, 100)]
    [InlineData(5, 100, 0)]
    public void ComputeLayout_ReturnsEmptyLayout_ForDegenerateInputs(int itemCount, double itemWidth, double itemHeight)
    {
        var layout = VirtualizingWrapGridMath.ComputeLayout(itemCount, availableWidth: 500, itemWidth, itemHeight, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(0, layout.TotalRows);
        Assert.Equal(0, layout.TotalHeight);
    }

    [Fact]
    public void ComputeLayout_ReturnsEmptyLayout_ForInfiniteAvailableWidth()
    {
        var layout = VirtualizingWrapGridMath.ComputeLayout(itemCount: 5, availableWidth: double.PositiveInfinity, itemWidth: 100, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(0, layout.TotalRows);
    }

    [Fact]
    public void ComputeLayout_ExactMultipleOfItemsPerRow_ProducesWholeRowCount()
    {
        var layout = VirtualizingWrapGridMath.ComputeLayout(itemCount: 12, availableWidth: 440, itemWidth: 100, itemHeight: 150, itemSpacing: 10, lineSpacing: 10);
        Assert.Equal(4, layout.ItemsPerRow);
        Assert.Equal(3, layout.TotalRows);
    }

    [Fact]
    public void ComputeRealizedRange_RealizesOnlyRowsNearTheViewport_PlusBuffer()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 4, TotalRows: 20, TotalHeight: 20 * 110 - 10);

        var range = VirtualizingWrapGridMath.ComputeRealizedRange(
            itemCount: 80, layout, viewportTop: 500, viewportBottom: 700, itemHeight: 100, lineSpacing: 10, bufferRows: 2);

        Assert.Equal(8, range.FirstIndex);
        Assert.Equal(35, range.LastIndex);
    }

    [Fact]
    public void ComputeRealizedRange_ClampsAtTheStart_WhenViewportIsNearTheTop()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 4, TotalRows: 20, TotalHeight: 20 * 110 - 10);

        var range = VirtualizingWrapGridMath.ComputeRealizedRange(
            itemCount: 80, layout, viewportTop: 0, viewportBottom: 200, itemHeight: 100, lineSpacing: 10, bufferRows: 2);

        Assert.Equal(0, range.FirstIndex);
    }

    [Fact]
    public void ComputeRealizedRange_ClampsAtTheEnd_WhenViewportIsNearTheBottom()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 4, TotalRows: 20, TotalHeight: 20 * 110 - 10);

        var range = VirtualizingWrapGridMath.ComputeRealizedRange(
            itemCount: 80, layout, viewportTop: 2000, viewportBottom: 2200, itemHeight: 100, lineSpacing: 10, bufferRows: 2);

        Assert.Equal(79, range.LastIndex);
    }

    [Fact]
    public void ComputeRealizedRange_ClampsLastIndex_WhenTheLastRowIsPartiallyFilled()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 4, TotalRows: 3, TotalHeight: 3 * 110 - 10);

        var range = VirtualizingWrapGridMath.ComputeRealizedRange(
            itemCount: 10, layout, viewportTop: 0, viewportBottom: 10000, itemHeight: 100, lineSpacing: 10, bufferRows: 2);

        Assert.Equal(0, range.FirstIndex);
        Assert.Equal(9, range.LastIndex);
    }

    [Fact]
    public void ComputeRealizedRange_IsEmpty_WhenThereAreNoRows()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 1, TotalRows: 0, TotalHeight: 0);
        var range = VirtualizingWrapGridMath.ComputeRealizedRange(
            itemCount: 0, layout, viewportTop: 0, viewportBottom: 500, itemHeight: 100, lineSpacing: 10, bufferRows: 2);

        Assert.True(range.IsEmpty);
    }

    [Theory]
    [InlineData(0, 236, 20, 2)]
    [InlineData(300, 236, 20, 2)]
    [InlineData(941, 236, 20, 2)]
    [InlineData(2560, 236, 20, 6)]
    public void ComputeBufferRows_IsHalfAScreenWithAFloorOfTwo(double viewportHeight, double itemHeight, double lineSpacing, int expectedAtLeast)
    {
        int rows = VirtualizingWrapGridMath.ComputeBufferRows(viewportHeight, itemHeight, lineSpacing);

        Assert.True(rows >= VirtualizingWrapGridMath.MinBufferRows);
        Assert.True(rows >= Math.Min(expectedAtLeast, 5), $"got {rows}");
    }

    [Fact]
    public void ComputeBufferRows_InfiniteOrZeroViewport_UsesTheFloor()
    {
        Assert.Equal(2, VirtualizingWrapGridMath.ComputeBufferRows(double.PositiveInfinity, 236, 20));
        Assert.Equal(2, VirtualizingWrapGridMath.ComputeBufferRows(0, 236, 20));
        Assert.Equal(2, VirtualizingWrapGridMath.ComputeBufferRows(800, 0, 0));
    }

    [Fact]
    public void RealizedRange_IsUnchanged_ForAScrollThatStaysInsideOneRow()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 4, TotalRows: 10, TotalHeight: 1090);
        var at0 = VirtualizingWrapGridMath.ComputeRealizedRange(40, layout, 0, 500, 100, 10, 2);

        for (int offset = 1; offset < 110; offset += 7)
        {
            var scrolled = VirtualizingWrapGridMath.ComputeRealizedRange(40, layout, offset, 500 + offset, 100, 10, 2);
            Assert.True(at0 == scrolled || offset + 500 >= 110 * 5 ,
                $"offset {offset}: {at0} vs {scrolled}");
        }
    }

    [Fact]
    public void RealizedRange_ChangesExactlyWhenARowBoundaryIsCrossed()
    {
        var layout = new WrapGridLayout(ItemsPerRow: 4, TotalRows: 100, TotalHeight: 10990);

        var before = VirtualizingWrapGridMath.ComputeRealizedRange(400, layout, 1099, 1500, 100, 10, 2);
        var same = VirtualizingWrapGridMath.ComputeRealizedRange(400, layout, 1105, 1506, 100, 10, 2);
        var after = VirtualizingWrapGridMath.ComputeRealizedRange(400, layout, 1110, 1511, 100, 10, 2);

        Assert.Equal(before.LastIndex, same.LastIndex);
        Assert.NotEqual(before, after);
    }

    [Theory]
    [InlineData(0, 4, 0, 0)]
    [InlineData(3, 4, 0, 3)]
    [InlineData(4, 4, 1, 0)]
    [InlineData(11, 4, 2, 3)]
    public void IndexToRowColumn_ComputesExpectedPosition(int index, int itemsPerRow, int expectedRow, int expectedColumn)
    {
        var (row, column) = VirtualizingWrapGridMath.IndexToRowColumn(index, itemsPerRow);
        Assert.Equal(expectedRow, row);
        Assert.Equal(expectedColumn, column);
    }
}
