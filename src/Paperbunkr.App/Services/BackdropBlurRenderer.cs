using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public static class BackdropBlurRenderer
{
    public static Bitmap? Render(Bitmap source, PixelSize targetSize, float blurSigma = 30f)
    {
        var srcSize = source.PixelSize;
        if (srcSize.Width <= 0 || srcSize.Height <= 0 || targetSize.Width <= 0 || targetSize.Height <= 0)
        {
            return null;
        }

        using SKImage skImage = ToSkImage(source, srcSize);

        var info = new SKImageInfo(targetSize.Width, targetSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        float scale = Math.Max((float)targetSize.Width / srcSize.Width, (float)targetSize.Height / srcSize.Height);
        float drawWidth = srcSize.Width * scale;
        float drawHeight = srcSize.Height * scale;
        var destRect = new SKRect(
            (targetSize.Width - drawWidth) / 2f,
            (targetSize.Height - drawHeight) / 2f,
            (targetSize.Width + drawWidth) / 2f,
            (targetSize.Height + drawHeight) / 2f);

        using var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(blurSigma, blurSigma, SKShaderTileMode.Clamp) };
        canvas.DrawImage(skImage, destRect, paint);
        canvas.Flush();

        using var snapshot = surface.Snapshot();
        using var pixmap = snapshot.PeekPixels();
        byte[] pixelBytes = pixmap.GetPixelSpan().ToArray();

        var writeable = new WriteableBitmap(targetSize, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = writeable.Lock())
        {
            Marshal.Copy(pixelBytes, 0, fb.Address, pixelBytes.Length);
        }

        return writeable;
    }

    internal static SKImage ToSkImage(Bitmap source, PixelSize pixelSize)
    {
        int width = pixelSize.Width;
        int height = pixelSize.Height;
        int stride = width * 4;
        int length = stride * height;

        var buffer = new byte[length];
        using (var readBitmap = new WriteableBitmap(pixelSize, new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Opaque))
        {
            using var framebuffer = readBitmap.Lock();
            source.CopyPixels(framebuffer);
            Marshal.Copy(framebuffer.Address, buffer, 0, length);
        }

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        return SKImage.FromPixels(info, SKData.CreateCopy(buffer), stride);
    }
}
