using System.IO;
using Avalonia;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Views;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public static class SpreadComposer
{
    public readonly record struct Layout(PixelSize Canvas, PixelRect First, PixelRect Second);

    public static Layout ComputeLayout(PixelSize first, PixelSize second, bool rightToLeft)
    {
        var combined = SpreadLayoutMath.ComputeCombinedSize(first, second);
        int width = combined.Combined.Width;
        int height = combined.Combined.Height;
        int firstWidth = System.Math.Clamp((int)System.Math.Round(width * combined.LeftWidthFraction), 1, System.Math.Max(1, width - 1));
        int secondWidth = width - firstWidth;

        return rightToLeft
            ? new Layout(combined.Combined, new PixelRect(secondWidth, 0, firstWidth, height), new PixelRect(0, 0, secondWidth, height))
            : new Layout(combined.Combined, new PixelRect(0, 0, firstWidth, height), new PixelRect(firstWidth, 0, secondWidth, height));
    }

    public static SKBitmap ComposeSk(SKBitmap first, SKBitmap second, bool rightToLeft)
    {
        var layout = ComputeLayout(new PixelSize(first.Width, first.Height), new PixelSize(second.Width, second.Height), rightToLeft);
        var result = new SKBitmap(layout.Canvas.Width, layout.Canvas.Height);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        DrawInto(canvas, first, layout.First, sampling);
        DrawInto(canvas, second, layout.Second, sampling);
        return result;
    }

    public static Bitmap Compose(Bitmap first, Bitmap second, bool rightToLeft)
    {
        using var skFirst = ToSk(first);
        using var skSecond = ToSk(second);
        using var stitched = ComposeSk(skFirst, skSecond, rightToLeft);
        using var image = SKImage.FromBitmap(stitched);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(data.ToArray());
        return new Bitmap(stream);
    }

    private static void DrawInto(SKCanvas canvas, SKBitmap bitmap, PixelRect slot, SKSamplingOptions sampling)
    {
        using var image = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image, new SKRect(slot.X, slot.Y, slot.X + slot.Width, slot.Y + slot.Height), sampling);
    }

    private static SKBitmap ToSk(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }
}
