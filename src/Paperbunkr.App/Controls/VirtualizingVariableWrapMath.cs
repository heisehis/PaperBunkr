using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Controls;

public readonly record struct VariableWrapLayout(
    IReadOnlyList<int> RowOfItem,
    IReadOnlyList<double> XOfItem,
    IReadOnlyList<int> FirstItemOfRow,
    int TotalRows,
    double TotalHeight)
{
    public static readonly VariableWrapLayout Empty =
        new(Array.Empty<int>(), Array.Empty<double>(), new[] { 0 }, 0, 0);
}

public static class VirtualizingVariableWrapMath
{
    public static VariableWrapLayout ComputeLayout(
        IReadOnlyList<double> itemWidths, double availableWidth,
        double itemHeight, double itemSpacing, double lineSpacing)
    {
        int count = itemWidths.Count;
        if (count == 0 || itemHeight <= 0 || double.IsInfinity(availableWidth) || availableWidth <= 0)
        {
            return VariableWrapLayout.Empty;
        }

        var rowOf = new int[count];
        var xOf = new double[count];
        var firstOfRow = new List<int>(Math.Max(4, count / 8)) { 0 };

        int row = 0;
        double x = 0;
        for (int i = 0; i < count; i++)
        {
            double w = Math.Max(1, itemWidths[i]);
            bool rowHasItem = i > firstOfRow[row];
            if (rowHasItem && x + w > availableWidth + 0.5)
            {
                row++;
                x = 0;
                firstOfRow.Add(i);
            }

            rowOf[i] = row;
            xOf[i] = x;
            x += w + itemSpacing;
        }

        firstOfRow.Add(count);
        int totalRows = row + 1;
        double rowStride = itemHeight + lineSpacing;
        double totalHeight = totalRows * rowStride - lineSpacing;
        return new VariableWrapLayout(rowOf, xOf, firstOfRow, totalRows, totalHeight);
    }

    public static RealizedRange ComputeRealizedRange(
        VariableWrapLayout layout, double viewportTop, double viewportBottom,
        double itemHeight, double lineSpacing, int bufferRows)
    {
        if (layout.TotalRows == 0)
        {
            return new RealizedRange(-1, -1);
        }

        double rowStride = itemHeight + lineSpacing;
        int firstRow = rowStride > 0 ? Math.Max(0, (int)(viewportTop / rowStride) - bufferRows) : 0;
        int lastRow = rowStride > 0
            ? Math.Min(layout.TotalRows - 1, (int)(viewportBottom / rowStride) + bufferRows)
            : layout.TotalRows - 1;

        if (firstRow > lastRow || firstRow >= layout.TotalRows)
        {
            return new RealizedRange(-1, -1);
        }

        int firstIndex = layout.FirstItemOfRow[firstRow];
        int lastIndex = layout.FirstItemOfRow[lastRow + 1] - 1;
        return firstIndex > lastIndex ? new RealizedRange(-1, -1) : new RealizedRange(firstIndex, lastIndex);
    }

    public static int NearestInRow(VariableWrapLayout layout, int targetRow, double anchorX)
    {
        if (targetRow < 0 || targetRow >= layout.TotalRows)
        {
            return -1;
        }

        int start = layout.FirstItemOfRow[targetRow];
        int end = layout.FirstItemOfRow[targetRow + 1];
        int best = start;
        double bestDist = double.MaxValue;
        for (int i = start; i < end; i++)
        {
            double d = Math.Abs(layout.XOfItem[i] - anchorX);
            if (d < bestDist)
            {
                bestDist = d;
                best = i;
            }
        }

        return best;
    }
}
