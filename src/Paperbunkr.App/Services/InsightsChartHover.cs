using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services;

public static class InsightsChartHover
{
    private const double BarHalfWidth = 0.4;

    public static string? DescribeBar(double x, double y, IReadOnlyList<(string Label, int Value)> bars, string unit)
    {
        if (bars.Count == 0)
        {
            return null;
        }

        int index = (int)Math.Round(x);
        if (index < 0 || index >= bars.Count || Math.Abs(x - index) > BarHalfWidth)
        {
            return null;
        }

        var (label, value) = bars[index];
        if (y < 0 || y > Math.Max(value, 1))
        {
            return null;
        }

        return $"{label}: {value:N0} {unit}";
    }

    public static string? DescribeGrowth(double x, IReadOnlyList<string> monthLabels, IReadOnlyList<(string Name, double[] Values)> series)
    {
        if (monthLabels.Count == 0 || series.Count == 0)
        {
            return null;
        }

        int index = (int)Math.Round(x);
        if (index < 0 || index >= monthLabels.Count || Math.Abs(x - index) > 0.5)
        {
            return null;
        }

        var parts = series
            .Where(s => index < s.Values.Length)
            .OrderByDescending(s => s.Values[index])
            .Select(s => series.Count == 1 ? $"{s.Values[index]:N0}" : $"{s.Name} {s.Values[index]:N0}");
        return $"{monthLabels[index]} · {string.Join(" · ", parts)}";
    }
}
