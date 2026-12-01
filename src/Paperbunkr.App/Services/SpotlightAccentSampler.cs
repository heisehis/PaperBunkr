using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public static class SpotlightAccentSampler
{
    public static readonly Color FallbackColor = Color.FromRgb(0x80, 0x80, 0x80);

    public static Color Sample(Bitmap cover)
    {
        var srcSize = cover.PixelSize;
        if (srcSize.Width <= 0 || srcSize.Height <= 0)
        {
            return FallbackColor;
        }

        using SKImage skImage = BackdropBlurRenderer.ToSkImage(cover, srcSize);

        const int side = 16;
        var info = new SKImageInfo(side, side, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.DrawImage(skImage, new SKRect(0, 0, side, side));
        canvas.Flush();

        using var snapshot = surface.Snapshot();
        using var pixmap = snapshot.PeekPixels();
        var pixels = new List<Color>(side * side);
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                SKColor p = pixmap.GetPixelColor(x, y);
                pixels.Add(Color.FromRgb(p.Red, p.Green, p.Blue));
            }
        }

        return PickVibrant(pixels);
    }

    public static Color PickVibrant(IReadOnlyList<Color> pixels)
    {
        if (pixels.Count == 0)
        {
            return FallbackColor;
        }

        const int bins = 12;
        var weight = new double[bins];
        var r = new double[bins];
        var g = new double[bins];
        var b = new double[bins];
        int qualifying = 0;

        foreach (var c in pixels)
        {
            double max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
            double min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0;
            double v = max;
            double s = max <= 0 ? 0 : (max - min) / max;
            if (s < 0.2 || v < 0.15)
            {
                continue;
            }

            qualifying++;
            double w = s * v;
            int bin = (int)(Hue(c) / 360.0 * bins) % bins;
            weight[bin] += w;
            r[bin] += c.R * w;
            g[bin] += c.G * w;
            b[bin] += c.B * w;
        }

        if (qualifying < pixels.Count * 0.1)
        {
            return Color.FromRgb(
                (byte)Math.Round(pixels.Average(p => p.R)),
                (byte)Math.Round(pixels.Average(p => p.G)),
                (byte)Math.Round(pixels.Average(p => p.B)));
        }

        int best = 0;
        for (int i = 1; i < bins; i++)
        {
            if (weight[i] > weight[best])
            {
                best = i;
            }
        }

        return Color.FromRgb(
            (byte)Math.Round(r[best] / weight[best]),
            (byte)Math.Round(g[best] / weight[best]),
            (byte)Math.Round(b[best] / weight[best]));
    }

    private static double Hue(Color c)
    {
        double rr = c.R / 255.0, gg = c.G / 255.0, bb = c.B / 255.0;
        double max = Math.Max(rr, Math.Max(gg, bb));
        double min = Math.Min(rr, Math.Min(gg, bb));
        double d = max - min;
        if (d <= 0)
        {
            return 0;
        }

        double h = max == rr ? (gg - bb) / d % 6 : max == gg ? (bb - rr) / d + 2 : (rr - gg) / d + 4;
        h *= 60;
        return h < 0 ? h + 360 : h;
    }
}
