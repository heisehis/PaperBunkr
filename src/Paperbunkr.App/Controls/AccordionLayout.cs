using System;

namespace Paperbunkr.App.Controls;

public static class AccordionLayout
{
    public const int MinSlivers = 3;

    public static double[] Compute(int count, int openIndex, int peekIndex, double width, double openWidth, double minWidth,
        double spacing, double peekWeight)
    {
        var widths = new double[Math.Max(0, count)];
        if (count <= 0 || width <= 0)
        {
            return widths;
        }

        if (count == 1)
        {
            widths[0] = width;
            return widths;
        }

        openIndex = Math.Clamp(openIndex, 0, count - 1);

        int closedTotal = count - 1;
        int keep = closedTotal;
        double open = Math.Min(openWidth, width);
        while (keep > Math.Min(MinSlivers, closedTotal) && open + (keep * (minWidth + spacing)) > width)
        {
            keep--;
        }

        double reserved = keep * (minWidth + spacing);
        open = Math.Max(minWidth, Math.Min(open, width - reserved));

        var kept = new bool[count];
        int taken = 0;
        for (int i = 0; i < count && taken < keep; i++)
        {
            if (i != openIndex)
            {
                kept[i] = true;
                taken++;
            }
        }

        double remaining = width - open - (keep * spacing);
        double totalWeight = 0;
        for (int i = 0; i < count; i++)
        {
            if (kept[i])
            {
                totalWeight += i == peekIndex ? peekWeight : 1;
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (i == openIndex)
            {
                widths[i] = open;
            }
            else if (kept[i] && totalWeight > 0)
            {
                widths[i] = Math.Max(0, remaining * (i == peekIndex ? peekWeight : 1) / totalWeight);
            }
        }

        return widths;
    }
}
