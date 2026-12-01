using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia.Media.Imaging;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Covers;

namespace Paperbunkr.App.Services;

public static class CoverImageCache
{
    private static readonly BitmapByteCache<string> _cache = new(Performance.ImageMemoryBudget.ComicBytes);

    public static Bitmap? Get(string idKey)
    {
        if (_cache.TryGetValue(idKey, out var cached))
        {
            return cached;
        }

        var decoded = DecodeFromDisk(idKey);
        return decoded is null ? null : StoreIfAbsent(idKey, decoded);
    }

    public static Bitmap? Get(int issueId, string? filePath, long? fileSize) =>
        Get(issueId.ToString(CultureInfo.InvariantCulture));

    public static bool TryGetCached(string idKey, out Bitmap? bitmap) => _cache.TryGetValue(idKey, out bitmap);

    public static Bitmap? DecodeFromDisk(string idKey)
    {
        if (CoverPipelineStats.SimulatedDecodeDelayMs > 0)
        {
            System.Threading.Thread.Sleep(CoverPipelineStats.SimulatedDecodeDelayMs);
        }

        string path = ResolveFile(idKey);
        if (path.Length == 0)
        {
            return null;
        }

        try
        {
            return new Bitmap(path);
        }
        catch
        {
            return null;
        }
    }

    internal static string ResolveCoverFile(string idKey) => ResolveFile(idKey);

    private static string ResolveFile(string idKey)
    {
        if (idKey.StartsWith("series:", StringComparison.Ordinal)
            && int.TryParse(idKey.Substring("series:".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int seriesId))
        {
            try
            {
                using var context = PaperbunkrDb.CreateContext();
                string? relativePath = context.Series.Where(series => series.Id == seriesId)
                    .Select(series => series.CustomCoverPath).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(relativePath))
                {
                    string customSeries = CustomSeriesCoverPaths.GetPath(relativePath);
                    if (File.Exists(customSeries)) return customSeries;
                }
            }
            catch { }

            return string.Empty;
        }

        if (int.TryParse(idKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
        {
            string custom = CustomCoverPaths.GetCachePath(id);
            if (File.Exists(custom))
            {
                return custom;
            }
        }

        string generated = CoverThumbnailPaths.GetCachePath(idKey);
        if (File.Exists(generated))
        {
            return generated;
        }

        if (int.TryParse(idKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out int remoteId))
        {
            string peer = Sharing.PeerCoverPaths.GetCachePath(remoteId);
            if (File.Exists(peer))
            {
                return peer;
            }
        }

        return string.Empty;
    }

    public static Bitmap StoreIfAbsent(string idKey, Bitmap decoded)
    {
        if (_cache.TryGetValue(idKey, out var existing))
        {
            return existing!;
        }

        _cache.Add(idKey, decoded);
        Performance.MemoryPressureTrimmer.Shared.Check();
        return decoded;
    }

    public static void Invalidate(int issueId)
    {
        string key = issueId.ToString(CultureInfo.InvariantCulture);
        _cache.Remove(key);
        GridCoverCache.Shared.Remove(key);
        CoverThumbnailPaths.DeleteCachedThumbnail(issueId);
        CustomCoverPaths.Delete(issueId);
    }

    public static void Clear()
    {
        _cache.Clear();
        GridCoverCache.Shared.Clear();
    }

    internal static int CachedCount => _cache.Count;

    internal static long CachedBytes => _cache.Bytes;

    internal static void Trim(double fraction) => _cache.Trim((long)(Performance.ImageMemoryBudget.ComicBytes * fraction));

    public static void InvalidateMemoryOnly(string idKey)
    {
        _cache.Remove(idKey);
        GridCoverCache.Shared.Remove(idKey);
    }
}
