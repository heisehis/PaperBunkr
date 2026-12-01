using System;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Paperbunkr.App.Services.Reader;

public static class PageEdgeColors
{
    public const double EdgeFraction = 0.06;

    public const double Darken = 0.55;

    public readonly record struct Edges(Color Top, Color Bottom, Color Left, Color Right);

    public static Edges? FromPixels(ReadOnlySpan<uint> argb, int width, int height)
    {
        if (width <= 0 || height <= 0 || argb.Length < width * height)
        {
            return null;
        }

        int bandY = Math.Max(1, (int)Math.Round(height * EdgeFraction));
        int bandX = Math.Max(1, (int)Math.Round(width * EdgeFraction));
        return new Edges(
            Average(argb, width, 0, bandY, 0, width),
            Average(argb, width, height - bandY, height, 0, width),
            Average(argb, width, 0, height, 0, bandX),
            Average(argb, width, 0, height, width - bandX, width));
    }

    private static Color Average(ReadOnlySpan<uint> argb, int width, int y0, int y1, int x0, int x1)
    {
        long r = 0, g = 0, b = 0, n = 0;
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                uint p = argb[(y * width) + x];
                r += (p >> 16) & 0xFF;
                g += (p >> 8) & 0xFF;
                b += p & 0xFF;
                n++;
            }
        }

        return n == 0 ? Colors.Black : Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }

    public static Color Soften(Color color)
    {
        double grey = (color.R + color.G + color.B) / 3.0;
        byte Channel(byte c) => (byte)Math.Clamp(((c * 0.85) + (grey * 0.15)) * Darken, 0, 255);
        return Color.FromRgb(Channel(color.R), Channel(color.G), Channel(color.B));
    }

    public static IBrush BuildBrush(Edges edges)
    {
        var top = Soften(edges.Top);
        var bottom = Soften(edges.Bottom);
        var sides = Soften(Mix(edges.Left, edges.Right, 0.5));
        var mid = Mix(Mix(top, bottom, 0.5), sides, 0.5);
        return new ImmutableLinearGradientBrush(
            new[]
            {
                new ImmutableGradientStop(0, top),
                new ImmutableGradientStop(0.5, mid),
                new ImmutableGradientStop(1, bottom),
            },
            startPoint: new Avalonia.RelativePoint(0.5, 0, Avalonia.RelativeUnit.Relative),
            endPoint: new Avalonia.RelativePoint(0.5, 1, Avalonia.RelativeUnit.Relative));
    }

    public static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round((a.R * (1 - t)) + (b.R * t)),
        (byte)Math.Round((a.G * (1 - t)) + (b.G * t)),
        (byte)Math.Round((a.B * (1 - t)) + (b.B * t)));

    public static Edges Average(Edges a, Edges b) => new(Mix(a.Top, b.Top, 0.5), Mix(a.Bottom, b.Bottom, 0.5), Mix(a.Left, b.Left, 0.5), Mix(a.Right, b.Right, 0.5));
}
