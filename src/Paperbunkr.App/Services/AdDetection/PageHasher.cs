using System.IO;
using System.Numerics;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Paperbunkr.App.Services.AdDetection;

public static class PageHasher
{
    public const int HashWidth = 9;
    public const int HashHeight = 8;

    public static int Distance(long a, long b) => BitOperations.PopCount((ulong)(a ^ b));

    public static long Compute(SKBitmap source)
    {
        const int Oversample = 8;
        const int Width = HashWidth * Oversample;
        const int Height = HashHeight * Oversample;

        using var image = SKImage.FromBitmap(source);
        using var scaled = new SKBitmap(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(scaled))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawImage(image, new SKRect(0, 0, Width, Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        var cells = new double[HashWidth, HashHeight];
        for (int cy = 0; cy < HashHeight; cy++)
        {
            for (int cx = 0; cx < HashWidth; cx++)
            {
                double sum = 0;
                for (int y = 0; y < Oversample; y++)
                {
                    for (int x = 0; x < Oversample; x++)
                    {
                        sum += Luminance(scaled.GetPixel(cx * Oversample + x, cy * Oversample + y));
                    }
                }

                cells[cx, cy] = sum / (Oversample * Oversample);
            }
        }

        ulong bits = 0;
        int bit = 0;
        for (int y = 0; y < HashHeight; y++)
        {
            for (int x = 0; x < HashWidth - 1; x++)
            {
                if (cells[x, y] > cells[x + 1, y])
                {
                    bits |= 1UL << bit;
                }

                bit++;
            }
        }

        return (long)bits;
    }

    public static long? TryCompute(byte[]? encoded)
    {
        if (encoded is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            using var bitmap = SKBitmap.Decode(encoded);
            return bitmap is null ? null : Compute(bitmap);
        }
        catch
        {
            return null;
        }
    }

    public static long? TryCompute(Bitmap? bitmap)
    {
        if (bitmap is null)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            return TryCompute(stream.ToArray());
        }
        catch
        {
            return null;
        }
    }

    private static double Luminance(SKColor c) => 0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue;
}
