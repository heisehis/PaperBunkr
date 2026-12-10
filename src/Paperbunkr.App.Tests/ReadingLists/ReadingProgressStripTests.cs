using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Tests.ReadingLists;

[Collection(nameof(AvaloniaTestCollection))]
public class ReadingProgressStripTests
{
    [Fact]
    public void Measure_MatchesTheOldRowOfFourPixelDotsTwoPixelsApart()
    {
        var strip = new ReadingProgressStrip { Segments = Segments(24, read: 10) };
        strip.Measure(new Size(1000, 1000));

        Assert.Equal(new Size(142, 4), strip.DesiredSize);
    }

    [Fact]
    public void Measure_IsEmptyWithoutSegments()
    {
        var strip = new ReadingProgressStrip { Segments = Array.Empty<ReadingProgressSegment>() };
        strip.Measure(new Size(1000, 1000));

        Assert.Equal(default, strip.DesiredSize);
    }

    [Fact]
    public void Render_PaintsReadDotsWithTheReadBrushAndTheRestWithTheUnreadBrush()
    {
        var strip = new ReadingProgressStrip
        {
            Segments = Segments(3, read: 1),
            ReadBrush = Brushes.Red,
            UnreadBrush = Brushes.Blue,
        };
        var host = new Border { Background = Brushes.White, Width = 20, Height = 4, Child = strip };
        host.Measure(new Size(20, 4));
        host.Arrange(new Rect(0, 0, 20, 4));

        using var bitmap = new RenderTargetBitmap(new PixelSize(20, 4), new Vector(96, 96));
        bitmap.Render(host);
        uint[] pixels = Pixels(bitmap);

        Assert.Equal((255, 0, 0), Rgb(pixels[(2 * 20) + 2]));
        Assert.Equal((0, 0, 255), Rgb(pixels[(2 * 20) + 8]));
        Assert.Equal((0, 0, 255), Rgb(pixels[(2 * 20) + 14]));
        Assert.Equal((255, 255, 255), Rgb(pixels[(2 * 20) + 5]));
    }

    private static List<ReadingProgressSegment> Segments(int count, int read) =>
        Enumerable.Range(0, count).Select(i => new ReadingProgressSegment(i < read)).ToList();

    private static uint[] Pixels(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        var raw = new uint[size.Width * size.Height];
        var handle = GCHandle.Alloc(raw, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, size.Width, size.Height), handle.AddrOfPinnedObject(), raw.Length * 4, size.Width * 4);
        }
        finally
        {
            handle.Free();
        }

        return raw;
    }

    private static (int R, int G, int B) Rgb(uint bgra) => ((int)((bgra >> 16) & 0xFF), (int)((bgra >> 8) & 0xFF), (int)(bgra & 0xFF));
}
