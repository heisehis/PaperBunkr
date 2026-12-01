using System;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services.AdDetection;

public static class AdPageThumbnailLoader
{
    public const int ThumbnailHeight = 168;

    public static Bitmap? Load(string? filePath, int pageNumber)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return null;
        }

        try
        {
            using var full = PageDecodeCore.DecodeSinglePage(filePath, pageNumber);
            if (full is null)
            {
                return null;
            }

            double scale = ThumbnailHeight / (double)full.PixelSize.Height;
            var size = new PixelSize(Math.Max(1, (int)Math.Round(full.PixelSize.Width * scale)), ThumbnailHeight);
            return full.CreateScaledBitmap(size);
        }
        catch
        {
            return null;
        }
    }
}
