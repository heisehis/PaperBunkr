using System.IO;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

internal static class GridCoverDecoder
{
    public static Bitmap? DecodeAndCache(string stem, int bucket)
    {
        if (GridCoverCache.Shared.TryGet(stem, bucket, out var cached))
        {
            return cached;
        }

        if (CoverPipelineStats.SimulatedDecodeDelayMs > 0)
        {
            System.Threading.Thread.Sleep(CoverPipelineStats.SimulatedDecodeDelayMs);
        }

        string path = CoverImageCache.ResolveCoverFile(stem);
        if (path.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var decoded = Bitmap.DecodeToWidth(stream, bucket, BitmapInterpolationMode.HighQuality);
            var stored = GridCoverCache.Shared.Add(stem, bucket, decoded);
            if (!ReferenceEquals(stored, decoded))
            {
                decoded.Dispose();
            }

            Performance.MemoryPressureTrimmer.Shared.Check();
            return stored;
        }
        catch
        {
            return null;
        }
    }
}
