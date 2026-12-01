using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public sealed record MyIconFile(string FileName, string Label);

public sealed record MyIconScan(IReadOnlyList<MyIconFile> Files, int Skipped);

public static class CollectionIconImages
{
    public const long MaxFileBytes = 2 * 1024 * 1024;

    public const int ScanBox = 40;

    private static readonly ConcurrentDictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsSupported(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() is ".svg" or ".png";

    public static MyIconScan Scan(string? folder = null)
    {
        folder ??= CollectionIconFolder.Path;
        if (!Directory.Exists(folder))
        {
            return new MyIconScan(Array.Empty<MyIconFile>(), 0);
        }

        var files = new List<MyIconFile>();
        int skipped = 0;
        IEnumerable<string> paths;
        try
        {
            paths = Directory.EnumerateFiles(folder).Where(IsSupported).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new MyIconScan(Array.Empty<MyIconFile>(), 0);
        }

        foreach (string path in paths)
        {
            string name = Path.GetFileName(path);
            if (Get(name, ScanBox, folder) is null)
            {
                skipped++;
                continue;
            }

            files.Add(new MyIconFile(name, Path.GetFileNameWithoutExtension(name)));
        }

        return new MyIconScan(files.OrderBy(f => f.Label, StringComparer.CurrentCultureIgnoreCase).ToList(), skipped);
    }

    public static Bitmap? Get(string fileName, int box, string? folder = null)
    {
        folder ??= CollectionIconFolder.Path;
        if (box <= 0 || string.IsNullOrWhiteSpace(fileName) || !IsSupported(fileName) || Path.GetFileName(fileName) != fileName)
        {
            return null;
        }

        string path = Path.Combine(folder, fileName);
        FileInfo info;
        try
        {
            info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxFileBytes)
            {
                return null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }

        string key = $"{path}|{info.LastWriteTimeUtc.Ticks}|{info.Length}|{box}";
        return Cache.GetOrAdd(key, _ => Load(path, box));
    }

    public static Task<Bitmap?> GetAsync(string fileName, int box, string? folder = null) => Task.Run(() => Get(fileName, box, folder));

    private static Bitmap? Load(string path, int box)
    {
        if (Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase))
        {
            return SvgMarkRenderer.RenderFile(path, box);
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var full = new Bitmap(stream);
            var size = full.PixelSize;
            if (size.Width <= 0 || size.Height <= 0)
            {
                return null;
            }

            double fit = Math.Min(1.0, (double)box / Math.Max(size.Width, size.Height));
            var target = new PixelSize(Math.Max(1, (int)Math.Round(size.Width * fit)), Math.Max(1, (int)Math.Round(size.Height * fit)));
            return full.CreateScaledBitmap(target, BitmapInterpolationMode.HighQuality);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
