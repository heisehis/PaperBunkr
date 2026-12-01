using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public static class ControlImageExporter
{
    public static void RenderToPng(Panel host, Control content, Size size, string path, double dpiScale = 1, double maxPixels = 16000)
    {
        var pixels = new PixelSize((int)Math.Ceiling(size.Width * dpiScale), (int)Math.Ceiling(size.Height * dpiScale));
        if (pixels.Width <= 0 || pixels.Height <= 0 || pixels.Width > maxPixels || pixels.Height > maxPixels)
        {
            throw new ArgumentOutOfRangeException(nameof(size), $"Can't render a {pixels.Width} × {pixels.Height} px image.");
        }

        host.Children.Add(content);
        try
        {
            content.Measure(size);
            content.Arrange(new Rect(size));
            using var bitmap = new RenderTargetBitmap(pixels, new Vector(96 * dpiScale, 96 * dpiScale));
            bitmap.Render(content);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
        }
        catch
        {
            TryDelete(path);
            throw;
        }
        finally
        {
            host.Children.Remove(content);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
        }
    }
}
