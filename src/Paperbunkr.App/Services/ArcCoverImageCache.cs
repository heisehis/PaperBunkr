using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class ArcCoverImageCache
{
    private const int MaxEntries = 50;

    private static readonly LruCache<int, Bitmap> _cache = new(MaxEntries);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static Bitmap? Get(int readingListId)
    {
        if (_cache.TryGetValue(readingListId, out var cached))
        {
            return cached;
        }

        string path = ArcCoverPaths.GetCachePath(readingListId);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var bitmap = new Bitmap(path);
            _cache.Add(readingListId, bitmap);
            return bitmap;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException)
        {
            return null;
        }
    }

    public static async Task<Bitmap?> DownloadAndCacheAsync(int readingListId, string url, CancellationToken cancellationToken)
    {
        string path = ArcCoverPaths.GetCachePath(readingListId);
        try
        {
            byte[] bytes = await Http.GetByteArrayAsync(url, cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(path, bytes, cancellationToken).ConfigureAwait(false);

            var bitmap = new Bitmap(path);
            _cache.Add(readingListId, bitmap);
            return bitmap;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or NotSupportedException or TaskCanceledException)
        {
            return null;
        }
    }

    private const int ThumbnailLongestEdge = 400;
    private const int JpegQuality = 85;

    public static bool TrySetCustomCover(int readingListId, string sourceImagePath)
    {
        string destPath = ArcCoverPaths.GetCachePath(readingListId);
        try
        {
            using var source = new Bitmap(sourceImagePath);
            var size = source.PixelSize;
            int longest = Math.Max(size.Width, size.Height);
            if (longest <= 0)
            {
                return false;
            }

            double scale = Math.Min(1.0, (double)ThumbnailLongestEdge / longest);
            var target = new PixelSize(
                Math.Max(1, (int)Math.Round(size.Width * scale)),
                Math.Max(1, (int)Math.Round(size.Height * scale)));

            using Bitmap scaled = source.CreateScaledBitmap(target, BitmapInterpolationMode.HighQuality);
            scaled.Save(destPath, new JpegBitmapEncoderOptions { Quality = JpegQuality });

            _cache.Add(readingListId, new Bitmap(destPath));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void Invalidate(int readingListId)
    {
        _cache.Remove(readingListId);
        try
        {
            string path = ArcCoverPaths.GetCachePath(readingListId);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
