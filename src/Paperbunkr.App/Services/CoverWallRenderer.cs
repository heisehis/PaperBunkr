using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public static class CoverWallRenderer
{
    public static readonly SKColor DefaultBaseColor = new(8, 8, 10);

    public static Bitmap? Render(IReadOnlyList<Bitmap> covers, PixelSize targetSize, SKColor? baseColor = null, float blurSigma = 42f)
    {
        if (covers is null || covers.Count == 0 || targetSize.Width <= 0 || targetSize.Height <= 0)
        {
            return null;
        }

        SKColor scrimColor = baseColor ?? DefaultBaseColor;
        SKColor vignetteColor = new(
            (byte)(scrimColor.Red * 0.75f),
            (byte)(scrimColor.Green * 0.75f),
            (byte)(scrimColor.Blue * 0.75f));

        var info = new SKImageInfo(targetSize.Width, targetSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul);

        using var tileSurface = SKSurface.Create(info);
        var tile = tileSurface.Canvas;
        tile.Clear(scrimColor);

        int count = covers.Count;
        int cols = count <= 3 ? Math.Max(1, count) : (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (int)Math.Ceiling(count / (double)cols);
        float cellW = (float)targetSize.Width / cols;
        float cellH = (float)targetSize.Height / rows;

        for (int i = 0; i < count; i++)
        {
            var src = covers[i];
            var srcSize = src.PixelSize;
            if (srcSize.Width <= 0 || srcSize.Height <= 0)
            {
                continue;
            }

            using SKImage skImage = BackdropBlurRenderer.ToSkImage(src, srcSize);

            int cx = i % cols;
            int cy = i / cols;
            var cell = new SKRect(cx * cellW - 4f, cy * cellH - 4f, (cx + 1) * cellW + 4f, (cy + 1) * cellH + 4f);

            float scale = Math.Max(cell.Width / srcSize.Width, cell.Height / srcSize.Height);
            float drawW = srcSize.Width * scale;
            float drawH = srcSize.Height * scale;
            var dest = new SKRect(
                cell.MidX - drawW / 2f,
                cell.MidY - drawH / 2f,
                cell.MidX + drawW / 2f,
                cell.MidY + drawH / 2f);

            tile.Save();
            tile.ClipRect(cell);
            tile.DrawImage(skImage, dest);
            tile.Restore();
        }

        tile.Flush();
        using var tiled = tileSurface.Snapshot();

        using var outSurface = SKSurface.Create(info);
        var canvas = outSurface.Canvas;
        canvas.Clear(SKColors.Black);

        var full = new SKRect(0, 0, targetSize.Width, targetSize.Height);
        using (var blurPaint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(blurSigma, blurSigma, SKShaderTileMode.Clamp) })
        {
            canvas.DrawImage(tiled, full, blurPaint);
        }

        using (var scrim = new SKPaint { Color = scrimColor.WithAlpha(205) })
        {
            canvas.DrawRect(full, scrim);
        }

        using (var vignette = new SKPaint
               {
                   Shader = SKShader.CreateRadialGradient(
                       new SKPoint(targetSize.Width / 2f, targetSize.Height * 0.35f),
                       Math.Max(targetSize.Width, targetSize.Height) * 0.75f,
                       new[] { scrimColor.WithAlpha(0), vignetteColor.WithAlpha(235) },
                       new[] { 0.35f, 1f },
                       SKShaderTileMode.Clamp),
               })
        {
            canvas.DrawRect(full, vignette);
        }

        canvas.Flush();

        using var snapshot = outSurface.Snapshot();
        using var pixmap = snapshot.PeekPixels();
        byte[] pixelBytes = pixmap.GetPixelSpan().ToArray();

        var writeable = new WriteableBitmap(targetSize, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = writeable.Lock())
        {
            Marshal.Copy(pixelBytes, 0, fb.Address, pixelBytes.Length);
        }

        return writeable;
    }
}
