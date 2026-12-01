using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using SvgSkia = Svg.Skia;

namespace Paperbunkr.App.Services;

public static class SvgMarkRenderer
{
    private static readonly ConcurrentDictionary<string, Bitmap?> Cache = new();

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap, object> Plates = new();

    public static IconPlate PlateOf(Bitmap? bitmap) =>
        bitmap is not null && Plates.TryGetValue(bitmap, out object? plate) ? (IconPlate)plate : IconPlate.None;

    public static Bitmap? Render(string avaresPath, int targetHeight, Color? tint = null)
    {
        if (string.IsNullOrWhiteSpace(avaresPath) || targetHeight <= 0)
        {
            return null;
        }

        string key = $"{avaresPath}|{targetHeight}|{(tint is { } c ? c.ToUInt32() : 0u)}";
        return Cache.GetOrAdd(key, _ => RenderUncached(avaresPath, targetHeight, tint));
    }

    private static IconPlate ClassifyBgraPremul(byte[] bgra)
    {
        var pixels = new SKColor[bgra.Length / 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte b = bgra[i * 4], g = bgra[i * 4 + 1], r = bgra[i * 4 + 2], a = bgra[i * 4 + 3];
            if (a is > 0 and < 255)
            {
                r = (byte)Math.Min(255, r * 255 / a);
                g = (byte)Math.Min(255, g * 255 / a);
                b = (byte)Math.Min(255, b * 255 / a);
            }

            pixels[i] = new SKColor(r, g, b, a);
        }

        return PublisherIconBitmaps.ClassifyPlate(pixels);
    }

    private static Bitmap? RenderUncached(string avaresPath, int targetHeight, Color? tint)
    {
        try
        {
            var uri = new Uri(avaresPath);
            if (!AssetLoader.Exists(uri))
            {
                return null;
            }

            using Stream stream = AssetLoader.Open(uri);
            return RenderStream(stream, targetHeight, tint, fitBox: false);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static Bitmap? RenderFile(string path, int box)
    {
        if (string.IsNullOrWhiteSpace(path) || box <= 0)
        {
            return null;
        }

        try
        {
            using Stream stream = File.OpenRead(path);
            return RenderStream(stream, box, tint: null, fitBox: true);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Bitmap? RenderStream(Stream stream, int targetHeight, Color? tint, bool fitBox)
    {
        {
            using var svg = SvgSkia.SKSvg.CreateFromStream(stream);

            SKPicture? picture = svg.Picture;
            if (picture is null)
            {
                return null;
            }

            SKRect bounds = picture.CullRect;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return null;
            }

            float fit = fitBox ? targetHeight / MathF.Max(bounds.Width, bounds.Height) : targetHeight / bounds.Height;
            int w = Math.Max(1, (int)MathF.Round(bounds.Width * fit));
            int h = Math.Max(1, (int)MathF.Round(bounds.Height * fit));
            var target = new PixelSize(w, h);

            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info);
            SKCanvas canvas = surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(fit);
            canvas.Translate(-bounds.Left, -bounds.Top);

            if (tint is { } t)
            {
                using var paint = new SKPaint
                {
                    ColorFilter = SKColorFilter.CreateBlendMode(new SKColor(t.R, t.G, t.B, t.A), SKBlendMode.SrcIn),
                };
                canvas.DrawPicture(picture, paint);
            }
            else
            {
                canvas.DrawPicture(picture);
            }

            canvas.Flush();

            using SKImage snapshot = surface.Snapshot();
            using SKPixmap pixmap = snapshot.PeekPixels();
            byte[] pixelBytes = pixmap.GetPixelSpan().ToArray();

            var writeable = new WriteableBitmap(target, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            using (ILockedFramebuffer fb = writeable.Lock())
            {
                Marshal.Copy(pixelBytes, 0, fb.Address, pixelBytes.Length);
            }

            Plates.Add(writeable, ClassifyBgraPremul(pixelBytes));
            return writeable;
        }
    }
}
