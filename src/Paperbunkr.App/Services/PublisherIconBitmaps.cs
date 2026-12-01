using System;
using System.Collections.Concurrent;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public enum IconPlate
{
    None,

    Light,

    Dark,
}

public sealed record PublisherIconImage(Bitmap Bitmap, IconPlate Plate);

public static class PublisherIconBitmaps
{
    internal const double TransparentFractionForPlate = 0.05;

    internal const double LightLogoLuminance = 170;

    private static readonly ConcurrentDictionary<string, PublisherIconImage?> Cache = new();

    public static PublisherIconImage? Load(string avaresUri) =>
        string.IsNullOrWhiteSpace(avaresUri) ? null : Cache.GetOrAdd(avaresUri, LoadUncached);

    private static Stream? Open(string location)
    {
        if (Path.IsPathRooted(location) && !location.StartsWith("avares:", StringComparison.OrdinalIgnoreCase))
        {
            return File.Exists(location) ? new FileStream(location, FileMode.Open, FileAccess.Read, FileShare.ReadWrite) : null;
        }

        var uri = new Uri(location);
        return AssetLoader.Exists(uri) ? AssetLoader.Open(uri) : null;
    }

    private static PublisherIconImage? LoadUncached(string avaresUri)
    {
        try
        {
            Bitmap bitmap;
            using (Stream? stream = Open(avaresUri))
            {
                if (stream is null)
                {
                    return null;
                }

                bitmap = new Bitmap(stream);
            }

            IconPlate plate;
            using (Stream stream = Open(avaresUri)!)
            using (SKBitmap? sk = SKBitmap.Decode(stream))
            {
                plate = sk is null ? IconPlate.Light : ClassifyPlate(sk.Pixels);
            }

            return new PublisherIconImage(bitmap, plate);
        }
        catch (Exception)
        {
            return null;
        }
    }

    internal static IconPlate ClassifyPlate(ReadOnlySpan<SKColor> pixels)
    {
        if (pixels.Length == 0)
        {
            return IconPlate.Light;
        }

        int step = pixels.Length > 4096 ? 4 : 1;
        int total = 0, translucent = 0, visible = 0;
        double lumSum = 0;
        for (int i = 0; i < pixels.Length; i += step)
        {
            SKColor p = pixels[i];
            total++;
            if (p.Alpha < 200)
            {
                translucent++;
            }

            if (p.Alpha > 40)
            {
                visible++;
                lumSum += 0.299 * p.Red + 0.587 * p.Green + 0.114 * p.Blue;
            }
        }

        if ((double)translucent / total <= TransparentFractionForPlate)
        {
            return IconPlate.None;
        }

        return visible > 0 && lumSum / visible > LightLogoLuminance ? IconPlate.Dark : IconPlate.Light;
    }
}
