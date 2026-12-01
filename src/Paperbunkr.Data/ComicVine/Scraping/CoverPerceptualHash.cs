using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Paperbunkr.Data.ComicVine.Scraping;

public static class CoverPerceptualHash
{
    private const int HashSize = 8;
    private const int PixelCount = HashSize * HashSize;

    public static ulong? HashFromFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(filePath);
            return Hash(stream);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    public static ulong? HashFromBytes(byte[]? imageBytes)
    {
        if (imageBytes is null || imageBytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(imageBytes);
            return Hash(stream);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    public static double Similarity(ulong hash1, ulong hash2) => 1.0 - BitOperations.PopCount(hash1 ^ hash2) / (double)PixelCount;

    private static ulong Hash(Stream stream)
    {
        using var image = Image.Load<Rgba32>(stream);
        image.Mutate(context => context
            .Resize(HashSize, HashSize)
            .Grayscale(GrayscaleMode.Bt601)
            .AutoOrient());

        uint average = 0;
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < HashSize; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < HashSize; x++)
                {
                    average += row[x].R;
                }
            }
        });
        average /= PixelCount;

        ulong hash = 0;
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < HashSize; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < HashSize; x++)
                {
                    hash <<= 1;
                    if (row[x].R >= average)
                    {
                        hash |= 1;
                    }
                }
            }
        });

        return hash;
    }
}
