using System.Collections.Generic;
using Avalonia;
using Avalonia.Styling;
using ScottPlot;

namespace Paperbunkr.App.Services;

public static class InsightsChartTheme
{
    private static ScottPlot.Color Resolve(string colorKey, string fallbackHex)
    {
        if (Application.Current?.TryGetResource(colorKey, null, out object? value) == true
            && value is Avalonia.Media.Color c)
        {
            return new ScottPlot.Color(c.R, c.G, c.B, c.A);
        }

        return ScottPlot.Color.FromHex(fallbackHex);
    }

    public static ScottPlot.Color Text => Resolve("PbTextColor", "#c9ccd3");

    public static ScottPlot.Color Muted => Resolve("PbTextMutedColor", "#8b8f9a");

    public static ScottPlot.Color Accent => Visible(Resolve("PbAccentColor", "#5b8def"));

    public static ScottPlot.Color Badge => Visible(Resolve("PbBadgeColor", "#d7ac4c"));

    public static ScottPlot.Color Success => Visible(Resolve("PbSuccessColor", "#5fa889"));

    public static ScottPlot.Color Danger => Visible(Resolve("PbDangerColor", "#d96c6c"));

    public static ScottPlot.Color Blue => Visible(Resolve("PbChartBlueColor", "#5b8dbe"));

    public static ScottPlot.Color Violet => Visible(Resolve("PbChartVioletColor", "#9b7ebd"));

    public const double MinGraphicContrast = 3.0;

    public static ScottPlot.Color Visible(ScottPlot.Color color)
    {
        var bg = Application.Current?.TryGetResource("PbBgColor", null, out object? value) == true && value is Avalonia.Media.Color c
            ? c
            : Avalonia.Media.Color.FromRgb(0x14, 0x16, 0x1B);
        return EnsureContrast(color, bg);
    }

    public static ScottPlot.Color EnsureContrast(ScottPlot.Color color, Avalonia.Media.Color background)
    {
        var fg = Avalonia.Media.Color.FromRgb(color.R, color.G, color.B);
        var adjusted = ThemeService.AdjustForContrast(fg, background, MinGraphicContrast);
        return adjusted == fg ? color : new ScottPlot.Color(adjusted.R, adjusted.G, adjusted.B, color.A);
    }

    public static ScottPlot.Color Grid => Resolve("PbBorderColor", "#33353d");

    public static IReadOnlyList<ScottPlot.Color> CategoricalPalette => new[] { Accent, Blue, Badge, Success, Violet, Danger };

    public static void Apply(Plot plot)
    {
        plot.FigureBackground.Color = ScottPlot.Colors.Transparent;
        plot.DataBackground.Color = ScottPlot.Colors.Transparent;
        plot.Axes.Color(Muted);
        plot.Grid.MajorLineColor = Grid.WithAlpha(0.35);
        plot.Grid.IsBeneathPlottables = true;
    }
}
