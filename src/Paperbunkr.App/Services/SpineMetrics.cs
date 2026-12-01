using System;
using Avalonia.Media;

namespace Paperbunkr.App.Services;

public static class SpineMetrics
{
    public const double CellHeight = 236;

    public const double BoardHeight = 12;

    public const double MinWidth = 24;
    public const double MaxWidth = 66;

    private const double BaseHeight = 196;
    private const double HeightJitter = 14;

    public static double WidthForPages(int? pages) => Math.Clamp(18 + ((pages is > 0 ? pages.Value : 32) / 3.0), MinWidth, 54);

    public static double WidthForSeries(int issueCount) => Math.Clamp(24 + (Math.Max(0, issueCount) * 0.9), 28, MaxWidth);

    public static double HeightFor(int seed)
    {
        uint h = unchecked((uint)seed * 2654435761u);
        h ^= h >> 15;
        double unit = (h % 1000) / 999.0;
        return Math.Round(BaseHeight + ((unit * 2 - 1) * HeightJitter));
    }

    public static Color BodyColor(Color dominant)
    {
        double grey = (dominant.R + dominant.G + dominant.B) / 3.0;
        byte Channel(byte c) => (byte)Math.Clamp(((c * 0.8) + (grey * 0.2)) * 0.72, 0, 255);
        return Color.FromRgb(Channel(dominant.R), Channel(dominant.G), Channel(dominant.B));
    }

    public static double Luminance(Color color)
    {
        static double Lin(byte c)
        {
            double s = c / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Lin(color.R)) + (0.7152 * Lin(color.G)) + (0.0722 * Lin(color.B));
    }

    public static bool UseDarkText(Color body) => Luminance(body) > 0.4;

    public static double RowHeight => CellHeight;
}
