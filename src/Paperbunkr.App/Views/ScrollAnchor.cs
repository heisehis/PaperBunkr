using System.Collections.Generic;

namespace Paperbunkr.App.Views;

public static class ScrollAnchor
{
    public static int FirstVisibleIndex(IReadOnlyList<double> mainSizes, double gap, double scrollOffset)
    {
        double cumulative = 0;
        for (int i = 0; i < mainSizes.Count; i++)
        {
            if (cumulative + mainSizes[i] > scrollOffset)
            {
                return i;
            }

            cumulative += mainSizes[i] + gap;
        }

        return -1;
    }

    public static double OffsetDelta(IReadOnlyList<double> mainSizesBefore, double gap, double scrollOffset, int changedIndex, double newMainSize)
    {
        if (changedIndex < 0 || changedIndex >= mainSizesBefore.Count)
        {
            return 0;
        }

        int firstVisible = FirstVisibleIndex(mainSizesBefore, gap, scrollOffset);
        if (firstVisible < 0 || changedIndex >= firstVisible)
        {
            return 0;
        }

        return newMainSize - mainSizesBefore[changedIndex];
    }
}
