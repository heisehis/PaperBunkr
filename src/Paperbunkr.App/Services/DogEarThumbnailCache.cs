using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public static class DogEarThumbnailCache
{
    private const int MaxEntries = 200;

    public const int DecodeWidth = 96;

    private static readonly LruCache<string, Bitmap> Cache = new(MaxEntries);

    public static Bitmap? TryGetCached(string stem) => Cache.TryGetValue(stem, out var cached) ? cached : null;

    public static Bitmap? Get(string stem, string filePath)
    {
        if (Cache.TryGetValue(stem, out var cached))
        {
            return cached;
        }

        var decoded = PageDecodeCore.DecodeSinglePageToWidth(filePath, pageIndex: 1, DecodeWidth);
        if (decoded is null)
        {
            return null;
        }

        Cache.Add(stem, decoded);
        return decoded;
    }
}
