using System.Drawing.Imaging;
using System.IO;
using Avalonia.Media.Imaging;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;
using GdiBitmap = System.Drawing.Bitmap;

namespace Paperbunkr.App.Services;

internal static class PageDecodeCore
{
    public static AvaloniaBitmap? DecodeSinglePage(string filePath, int pageIndex = 0)
    {
        var provider = TryOpenProvider(filePath);
        if (provider is null || pageIndex < 0 || pageIndex >= provider.Count)
        {
            provider?.Dispose();
            return null;
        }

        try
        {
            return Decode(provider, pageIndex);
        }
        catch
        {
            return null;
        }
        finally
        {
            provider.Dispose();
        }
    }

    public static AvaloniaBitmap? DecodeSinglePageToWidth(string filePath, int pageIndex, int width)
    {
        var provider = TryOpenProvider(filePath);
        if (provider is null || pageIndex < 0 || pageIndex >= provider.Count)
        {
            provider?.Dispose();
            return null;
        }

        try
        {
            try
            {
                if (provider.GetByteImage(pageIndex) is { Length: > 0 } bytes)
                {
                    using var stream = new MemoryStream(bytes, writable: false);
                    return AvaloniaBitmap.DecodeToWidth(stream, width, Avalonia.Media.Imaging.BitmapInterpolationMode.MediumQuality);
                }
            }
            catch
            {
            }

            using var full = Decode(provider, pageIndex);
            if (full.PixelSize.Width <= width)
            {
                return full.CreateScaledBitmap(full.PixelSize);
            }

            int height = System.Math.Max(1, (int)System.Math.Round(full.PixelSize.Height * (width / (double)full.PixelSize.Width)));
            return full.CreateScaledBitmap(new Avalonia.PixelSize(width, height), Avalonia.Media.Imaging.BitmapInterpolationMode.MediumQuality);
        }
        catch
        {
            return null;
        }
        finally
        {
            provider.Dispose();
        }
    }

    public static ImageProvider? TryOpenProvider(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        var provider = Providers.Readers.CreateSourceProvider(filePath);
        if (provider is null)
        {
            return null;
        }

        try
        {
            provider.Open(async: false);
        }
        catch
        {
            provider.Dispose();
            return null;
        }

        if (provider.Count == 0)
        {
            provider.Dispose();
            return null;
        }

        return provider;
    }

    public static AvaloniaBitmap Decode(ImageProvider provider, int pageIndex)
    {
        try
        {
            byte[]? bytes = provider.GetByteImage(pageIndex);
            var direct = TryDecodeBytes(bytes);
            if (direct is not null)
            {
                return direct;
            }
        }
        catch
        {
        }

        using GdiBitmap gdiBitmap = provider.GetImage(pageIndex);
        using var pngStream = new MemoryStream();
        gdiBitmap.Save(pngStream, ImageFormat.Png);
        pngStream.Position = 0;
        return new AvaloniaBitmap(pngStream);
    }

    public static AvaloniaBitmap? TryDecodeBytes(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            return new AvaloniaBitmap(stream);
        }
        catch
        {
            return null;
        }
    }
}
