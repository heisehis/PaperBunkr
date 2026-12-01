using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Theming;

namespace Paperbunkr.App.Services;

public static class DetailAccentScope
{
    private static readonly string[] Keys =
    {
        "PbAccentColor", "PbAccentBrush", "PbAccentTextColor", "PbAccentTextBrush", "PbAccentSoftColor", "PbAccentSoftBrush",
        "PbOnAccentColor", "PbOnAccentBrush", "PbAccentHoverColor", "PbAccentHoverBrush",
    };

    private static readonly Color InkDark = Color.Parse("#241505");
    private static readonly Color InkLight = Color.Parse("#FFF8EC");

    public static Color? Apply(Control scopeRoot, Bitmap? cover, bool enabled)
        => Apply(scopeRoot, enabled ? CoverPalette.FromBitmap(cover) : new List<Color>());

    public static Color? Apply(Control scopeRoot, IReadOnlyList<Color> palette)
    {
        foreach (string key in Keys)
        {
            scopeRoot.Resources.Remove(key);
        }

        if (palette.Count == 0)
        {
            return null;
        }

        Color bg = scopeRoot.TryFindResource("PbBgColor", out object? bgValue) && bgValue is Color c ? c : Colors.Black;
        Color accent = palette[0];
        Color text = ThemeService.AdjustForContrast(accent, bg, targetRatio: 4.5);
        Color soft = Color.FromArgb(0x29, accent.R, accent.G, accent.B);

        scopeRoot.Resources["PbAccentColor"] = accent;
        scopeRoot.Resources["PbAccentBrush"] = new SolidColorBrush(accent).ToImmutable();
        scopeRoot.Resources["PbAccentTextColor"] = text;
        scopeRoot.Resources["PbAccentTextBrush"] = new SolidColorBrush(text).ToImmutable();
        scopeRoot.Resources["PbAccentSoftColor"] = soft;
        scopeRoot.Resources["PbAccentSoftBrush"] = new SolidColorBrush(soft).ToImmutable();

        Color onAccent = ThemeColorMath.ReadableOn(accent, InkDark, InkLight);
        Color hover = ThemeColorMath.IsLight(bg) ? ThemeColorMath.Darken(accent, 0.10) : ThemeColorMath.Lighten(accent, 0.10);
        scopeRoot.Resources["PbOnAccentColor"] = onAccent;
        scopeRoot.Resources["PbOnAccentBrush"] = new SolidColorBrush(onAccent).ToImmutable();
        scopeRoot.Resources["PbAccentHoverColor"] = hover;
        scopeRoot.Resources["PbAccentHoverBrush"] = new SolidColorBrush(hover).ToImmutable();
        return accent;
    }
}
