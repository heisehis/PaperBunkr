using System.Globalization;
using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Paperbunkr.Data.ComicVine.Scraping;

public static class MetronCoverHash
{
    public const int MatchDistance = 10;

    private const int Size = 32;
    private const int LowFrequencies = 8;

    private static readonly double[,] Cosines = BuildCosines();

    public static ulong? FromFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        try
        {
            using var image = Image.Load<Rgb24>(filePath);
            return Hash(image);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    public static ulong? FromBytes(byte[]? imageBytes)
    {
        if (imageBytes is null || imageBytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var image = Image.Load<Rgb24>(imageBytes);
            return Hash(image);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            return null;
        }
    }

    public static ulong? Parse(string? hex) =>
        hex is { Length: 16 } && ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong value) ? value : null;

    public static string Format(ulong hash) => hash.ToString("x16", CultureInfo.InvariantCulture);

    public static int Distance(ulong a, ulong b) => BitOperations.PopCount(a ^ b);

    public static bool IsMatch(ulong a, ulong b) => Distance(a, b) <= MatchDistance;

    private static ulong Hash(Image<Rgb24> image)
    {
        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(Size, Size),
            Mode = ResizeMode.Stretch,
            Sampler = KnownResamplers.Lanczos3,
        }));

        var luma = new double[Size, Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Rgb24 pixel = image[x, y];
                luma[y, x] = Math.Round((pixel.R * 299 + pixel.G * 587 + pixel.B * 114) / 1000.0);
            }
        }

        var rows = new double[Size, LowFrequencies];
        for (int y = 0; y < Size; y++)
        {
            for (int u = 0; u < LowFrequencies; u++)
            {
                double sum = 0;
                for (int x = 0; x < Size; x++)
                {
                    sum += luma[y, x] * Cosines[x, u];
                }

                rows[y, u] = sum;
            }
        }

        var low = new double[LowFrequencies * LowFrequencies];
        for (int v = 0; v < LowFrequencies; v++)
        {
            for (int u = 0; u < LowFrequencies; u++)
            {
                double sum = 0;
                for (int y = 0; y < Size; y++)
                {
                    sum += rows[y, u] * Cosines[y, v];
                }

                low[v * LowFrequencies + u] = sum;
            }
        }

        var sorted = (double[])low.Clone();
        Array.Sort(sorted);
        double median = (sorted[31] + sorted[32]) / 2.0;

        ulong hash = 0;
        foreach (double coefficient in low)
        {
            hash = (hash << 1) | (coefficient > median ? 1UL : 0UL);
        }

        return hash;
    }

    private static double[,] BuildCosines()
    {
        var table = new double[Size, LowFrequencies];
        for (int x = 0; x < Size; x++)
        {
            for (int u = 0; u < LowFrequencies; u++)
            {
                table[x, u] = Math.Cos((2 * x + 1) * u * Math.PI / (2 * Size));
            }
        }

        return table;
    }
}
