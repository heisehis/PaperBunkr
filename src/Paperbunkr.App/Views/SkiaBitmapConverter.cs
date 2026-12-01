using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Paperbunkr.App.Views;

internal static class SkiaBitmapConverter
{
    public static SKImage ToSkImage(Bitmap source)
    {
        var pixelSize = source.PixelSize;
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

    public static SKImage ShareSkImage(Bitmap source) => TryShareSkImage(source) ?? ToSkImage(source);

    private static readonly System.Reflection.PropertyInfo? s_platformImpl = typeof(Bitmap).GetProperty(
        "PlatformImpl", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, System.Reflection.FieldInfo?> s_imageFields = new();

    internal static SKImage? TryShareSkImage(Bitmap source)
    {
        IDisposable? keepAlive = null;
        try
        {
            if (s_platformImpl?.GetValue(source) is not { } reference)
            {
                return null;
            }

            var referenceType = reference.GetType();
            object? impl = referenceType.GetProperty("Item")?.GetValue(reference);
            if (impl is null || impl.GetType().FullName != "Avalonia.Skia.ImmutableBitmap")
            {
                return null;
            }

            var imageField = s_imageFields.GetOrAdd(impl.GetType(), static type =>
                type.GetField("_image", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic));
            if (imageField?.GetValue(impl) is not SKImage inner)
            {
                return null;
            }

            keepAlive = referenceType.GetMethod("Clone", Type.EmptyTypes)?.Invoke(reference, null) as IDisposable;
            if (keepAlive is null)
            {
                return null;
            }

            using var pixmap = inner.PeekPixels();
            if (pixmap is null || pixmap.GetPixels() == IntPtr.Zero)
            {
                return null;
            }

            var held = keepAlive;
            var shared = SKImage.FromPixels(pixmap, (_, _) => held.Dispose());
            if (shared is not null)
            {
                keepAlive = null;
            }

            return shared;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
        finally
        {
            keepAlive?.Dispose();
        }
    }

    public static Bitmap ToImmutableBitmap(SKBitmap source)
    {
        var pixelFormat = source.ColorType switch
        {
            SKColorType.Bgra8888 => PixelFormat.Bgra8888,
            SKColorType.Rgba8888 => PixelFormat.Rgba8888,
            _ => throw new NotSupportedException($"ToImmutableBitmap: unsupported SKColorType '{source.ColorType}'."),
        };
        var alphaFormat = source.AlphaType == SKAlphaType.Opaque ? AlphaFormat.Opaque : source.AlphaType == SKAlphaType.Unpremul ? AlphaFormat.Unpremul : AlphaFormat.Premul;
        return new Bitmap(pixelFormat, alphaFormat, source.GetPixels(), new PixelSize(source.Width, source.Height), new Vector(96, 96), source.RowBytes);
    }

    public static WriteableBitmap FromSkBitmap(SKBitmap source)
    {
        var pixelSize = new PixelSize(source.Width, source.Height);
        var pixelFormat = source.ColorType switch
        {
            SKColorType.Bgra8888 => PixelFormat.Bgra8888,
            SKColorType.Rgba8888 => PixelFormat.Rgba8888,
            _ => throw new NotSupportedException($"FromSkBitmap: unsupported SKColorType '{source.ColorType}' - only Bgra8888/Rgba8888 are wired up (both are 4-byte, byte-for-byte-mappable to an Avalonia PixelFormat; anything else would need a per-pixel conversion this method deliberately doesn't do).")
        };
        var alphaFormat = source.AlphaType switch
        {
            SKAlphaType.Opaque => AlphaFormat.Opaque,
            SKAlphaType.Premul => AlphaFormat.Premul,
            SKAlphaType.Unpremul => AlphaFormat.Unpremul,
            _ => AlphaFormat.Opaque
        };
        var writeable = new WriteableBitmap(pixelSize, new Vector(96, 96), pixelFormat, alphaFormat);

        using var framebuffer = writeable.Lock();
        int sourceRowBytes = source.RowBytes;
        int destRowBytes = framebuffer.RowBytes;
        IntPtr sourcePixels = source.GetPixels();

        if (sourceRowBytes == destRowBytes)
        {
            int length = sourceRowBytes * source.Height;
            var buffer = new byte[length];
            Marshal.Copy(sourcePixels, buffer, 0, length);
            Marshal.Copy(buffer, 0, framebuffer.Address, length);
        }
        else
        {
            int rowBytesToCopy = Math.Min(sourceRowBytes, destRowBytes);
            var rowBuffer = new byte[rowBytesToCopy];
            for (int y = 0; y < source.Height; y++)
            {
                IntPtr srcRow = IntPtr.Add(sourcePixels, y * sourceRowBytes);
                IntPtr dstRow = IntPtr.Add(framebuffer.Address, y * destRowBytes);
                Marshal.Copy(srcRow, rowBuffer, 0, rowBytesToCopy);
                Marshal.Copy(rowBuffer, 0, dstRow, rowBytesToCopy);
            }
        }

        return writeable;
    }
}
