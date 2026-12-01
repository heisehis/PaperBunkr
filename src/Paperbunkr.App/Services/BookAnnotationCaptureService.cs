using System;
using System.IO;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public static class BookAnnotationCaptureService
{
    public static string CropAndSave(Bitmap sourcePage, double rectX, double rectY, double rectWidth, double rectHeight, string destinationDirectory)
    {
        var srcSize = sourcePage.PixelSize;
        int cropX = Math.Clamp((int)Math.Round(rectX * srcSize.Width), 0, srcSize.Width - 1);
        int cropY = Math.Clamp((int)Math.Round(rectY * srcSize.Height), 0, srcSize.Height - 1);
        int cropWidth = Math.Clamp((int)Math.Round(rectWidth * srcSize.Width), 1, srcSize.Width - cropX);
        int cropHeight = Math.Clamp((int)Math.Round(rectHeight * srcSize.Height), 1, srcSize.Height - cropY);

        using SKImage skImage = BackdropBlurRenderer.ToSkImage(sourcePage, srcSize);

        var info = new SKImageInfo(cropWidth, cropHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        var srcRect = new SKRect(cropX, cropY, cropX + cropWidth, cropY + cropHeight);
        var destRect = new SKRect(0, 0, cropWidth, cropHeight);
        canvas.DrawImage(skImage, srcRect, destRect);
        canvas.Flush();

        Directory.CreateDirectory(destinationDirectory);
        string path = Path.Combine(destinationDirectory, $"{Guid.NewGuid():N}.png");

        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        data.SaveTo(stream);

        return path;
    }
}
