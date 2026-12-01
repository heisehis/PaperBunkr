using System;
using Avalonia.Media;

namespace Paperbunkr.App.Theming;

public static class ThemeColorMath
{
    public static double RelativeLuminance(Color c)
    {
        static double Lin(byte channel)
        {
            double v = channel / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Lin(c.R)) + (0.7152 * Lin(c.G)) + (0.0722 * Lin(c.B));
    }

    public static double ContrastRatio(Color a, Color b)
    {
        double l1 = RelativeLuminance(a);
        double l2 = RelativeLuminance(b);
        if (l2 > l1)
        {
            (l1, l2) = (l2, l1);
        }

        return (l1 + 0.05) / (l2 + 0.05);
    }

    public static bool IsLight(Color c) => RelativeLuminance(c) > 0.5;

    public static Color AdjustForContrast(Color fg, Color bg, double targetRatio)
    {
        if (ContrastRatio(fg, bg) >= targetRatio)
        {
            return fg;
        }

        bool bgIsLight = IsLight(bg);
        Color current = fg;
        for (int i = 0; i < 20; i++)
        {
            current = bgIsLight
                ? Color.FromRgb((byte)(current.R * 0.9), (byte)(current.G * 0.9), (byte)(current.B * 0.9))
                : Color.FromRgb(
                    (byte)Math.Min(255, current.R + ((255 - current.R) * 0.12)),
                    (byte)Math.Min(255, current.G + ((255 - current.G) * 0.12)),
                    (byte)Math.Min(255, current.B + ((255 - current.B) * 0.12)));

            if (ContrastRatio(current, bg) >= targetRatio)
            {
                return current;
            }
        }

        return bgIsLight ? Colors.Black : Colors.White;
    }

    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        static byte Lerp(byte x, byte y, double t) => (byte)Math.Round(x + ((y - x) * t));
        return Color.FromArgb(Lerp(a.A, b.A, t), Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t));
    }

    public static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    public static Color Opaque(Color c) => Color.FromRgb(c.R, c.G, c.B);

    public static Color Lighten(Color c, double amount) => Mix(c, Color.FromArgb(c.A, 255, 255, 255), amount);

    public static Color Darken(Color c, double amount) => Mix(c, Color.FromArgb(c.A, 0, 0, 0), amount);

    public static Color ReadableOn(Color background, Color dark, Color light) =>
        ContrastRatio(dark, background) >= ContrastRatio(light, background) ? dark : light;

    public static string ToHex(Color c) => c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    public static bool TryParse(string? text, out Color color)
    {
        color = default;
        return !string.IsNullOrWhiteSpace(text) && Color.TryParse(text.Trim(), out color);
    }
}
