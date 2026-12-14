using System;
using Avalonia.Media;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services.Splash;

public sealed record SplashPalette(
    bool IsLight,
    Color Surface,
    Color Text,
    Color TextMuted,
    Color TextFaint,
    Color Border,
    Color Accent,
    Color AccentText,
    Color AccentSoft,
    double CornerRadius,
    string Effect = "dots")
{
    public static SplashPalette Default { get; } = FromColors(new SkinColors(), isLight: false, cornerRadius: 14)!;

    public static SplashPalette? FromTheme(ThemeDefinition theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        return FromColors(theme.Colors, string.Equals(theme.Mode, "Light", StringComparison.OrdinalIgnoreCase), theme.RadiusLg);
    }

    private static SplashPalette? FromColors(SkinColors c, bool isLight, double cornerRadius)
    {
        if (Color.TryParse(c.Bg, out var surface) && Color.TryParse(c.Text, out var text) && Color.TryParse(c.TextMuted, out var muted)
            && Color.TryParse(c.TextFaint, out var faint) && Color.TryParse(c.Border, out var border) && Color.TryParse(c.Accent, out var accent)
            && Color.TryParse(c.AccentText, out var accentText) && Color.TryParse(c.AccentSoft, out var accentSoft))
        {
            return new SplashPalette(isLight, surface, text, muted, faint, border, accent, accentText, accentSoft, cornerRadius);
        }

        return null;
    }
}
