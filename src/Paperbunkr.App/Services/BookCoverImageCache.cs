using System.Globalization;
using System.IO;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services.Covers;

namespace Paperbunkr.App.Services;

public static class BookCoverImageCache
{
    private static readonly BitmapByteCache<string> _cache = new(Performance.ImageMemoryBudget.BookBytes);

    public static Bitmap? Get(string idKey)
    {
        if (_cache.TryGetValue(idKey, out var cached))
        {
            return cached;
        }

        string path = ResolveFile(idKey);
        if (path.Length == 0)
        {
            return null;
        }

        try
        {
            var bitmap = new Bitmap(path);
            _cache.Add(idKey, bitmap);
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public static Bitmap? DecodeFromDisk(string idKey)
    {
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

    public static Bitmap? Get(int bookId, string? filePath) =>
        Get(bookId.ToString(CultureInfo.InvariantCulture));

    private static string ResolveFile(string idKey)
    {
        if (int.TryParse(idKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
        {
            string custom = CustomBookCoverPaths.GetCachePath(id);
            if (File.Exists(custom))
            {
                return custom;
            }
        }

        string generated = BookCoverThumbnailPaths.GetCachePath(idKey);
        return File.Exists(generated) ? generated : string.Empty;
    }

    public static void Invalidate(int bookId)
    {
        string key = bookId.ToString(CultureInfo.InvariantCulture);
        _cache.Remove(key);
        BookCoverThumbnailPaths.DeleteCachedThumbnail(bookId);
        CustomBookCoverPaths.Delete(bookId);
    }

    public static void Clear() => _cache.Clear();

    internal static int CachedCount => _cache.Count;

    internal static long CachedBytes => _cache.Bytes;

    internal static void Trim(double fraction) => _cache.Trim((long)(Performance.ImageMemoryBudget.BookBytes * fraction));

    public static void InvalidateMemoryOnly(string idKey) => _cache.Remove(idKey);
}
