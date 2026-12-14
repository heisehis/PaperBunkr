using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Paperbunkr.App.Theming;

namespace Paperbunkr.App.Views;

public static class CoverArtFilterer
{
    private sealed class Entry
    {
        public string Key = string.Empty;
        public Bitmap? Result;
    }

    private static readonly ConditionalWeakTable<Bitmap, Entry> Cache = new();

    public static Bitmap? Filter(Bitmap? source)
    {
        string filter = PersonalityRuntime.Current.CoverArtFilter;
        if (source is null || filter == "none")
        {
            return source;
        }

        Color tint = filter == "tint" ? TintColor() : default;
        string key = filter + tint.ToUInt32();
        var entry = Cache.GetOrCreateValue(source);
        if (entry.Key == key && entry.Result is not null)
        {
            return entry.Result;
        }

        try
        {
            entry.Result = Render(source, filter, tint);
            entry.Key = key;
            return entry.Result ?? source;
        }
        catch (Exception)
        {
            return source;
        }
    }

    public static (byte R, byte G, byte B) Map(byte r, byte g, byte b, string filter, Color tint)
    {
        double luma = 0.299 * r + 0.587 * g + 0.114 * b;
        if (filter == "tint")
        {
            double k = luma / 255.0;
            return ((byte)(tint.R * k), (byte)(tint.G * k), (byte)(tint.B * k));
        }

        byte l = (byte)Math.Round(luma);
        return (l, l, l);
    }

    private static Color TintColor() =>
        Application.Current?.TryGetResource("PbAccentColor", Application.Current.ActualThemeVariant, out var value) == true && value is Color color
            ? color
            : Color.Parse("#00FF41");

    private static WriteableBitmap? Render(Bitmap source, string filter, Color tint)
    {
        var size = source.PixelSize;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return null;
        }

        int stride = size.Width * 4;
        var pixels = new byte[stride * size.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            source.CopyPixels(new PixelRect(0, 0, size.Width, size.Height), handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte alpha = pixels[i + 3];
            if (alpha == 0)
            {
                continue;
            }

            double a = alpha / 255.0;
            byte b = (byte)Math.Min(255, pixels[i] / a);
            byte g = (byte)Math.Min(255, pixels[i + 1] / a);
            byte r = (byte)Math.Min(255, pixels[i + 2] / a);
            var (nr, ng, nb) = Map(r, g, b, filter, tint);
            pixels[i] = (byte)(nb * a);
            pixels[i + 1] = (byte)(ng * a);
            pixels[i + 2] = (byte)(nr * a);
        }

        var result = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var locked = result.Lock();
        for (int y = 0; y < size.Height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixels, y * stride, locked.Address + y * locked.RowBytes, stride);
        }

        return result;
    }
}
