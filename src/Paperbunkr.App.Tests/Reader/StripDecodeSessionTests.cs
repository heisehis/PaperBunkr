using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Paperbunkr.App.Services.Reader;
using SkiaSharp;

namespace Paperbunkr.App.Tests.Reader;

public class StripDecodeSessionTests
{
    private static void NoLock(Action action) => action();

    private static byte[] EncodeStrip(int width, int height, ImageFormat format)
    {
        using var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        var rect = new Rectangle(0, 0, width, height);
        var data = bitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        try
        {
            var row = new byte[data.Stride];
            for (int y = 0; y < height; y++)
            {
                byte r = (byte)(y % 256);
                byte g = (byte)((y / 256) % 256);
                for (int x = 0; x < width; x++)
                {
                    byte b = (byte)(x % 256);
                    int i = x * 3;
                    row[i] = b;
                    row[i + 1] = g;
                    row[i + 2] = r;
                }
                Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * data.Stride), data.Stride);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms, format);
        return ms.ToArray();
    }

    private static SKBitmap DecodeFullyForComparison(byte[] bytes)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(bytes));
        var info = new SKImageInfo(codec!.Info.Width, codec.Info.Height, codec.Info.ColorType, codec.Info.AlphaType);
        var bitmap = new SKBitmap(info);
        codec.GetPixels(info, bitmap.GetPixels());
        return bitmap;
    }

    private static void AssertBandMatchesFullDecode(SKBitmap band, SKBitmap full, int bandStartRow)
    {
        for (int y = 0; y < band.Height; y++)
        {
            for (int x = 0; x < band.Width; x += 37)
            {
                Assert.Equal(full.GetPixel(x, bandStartRow + y), band.GetPixel(x, y));
            }
        }
    }

    [Fact]
    public void TryCreate_Jpeg_Succeeds_AndScanlineDecodesCorrectly()
    {
        byte[] bytes = EncodeStrip(width: 200, height: 6000, ImageFormat.Jpeg);

        using var full = DecodeFullyForComparison(bytes);
        using var session = StripDecodeSession.TryCreate(bytes, NoLock);

        Assert.NotNull(session);
        Assert.Equal(200, session!.PixelSize.Width);
        Assert.Equal(6000, session.PixelSize.Height);

        using (var band0 = session.ReadBand(0, ReaderImagePipeline.BandHeight, NoLock))
        {
            Assert.NotNull(band0);
            AssertBandMatchesFullDecode(band0!, full, bandStartRow: 0);
        }

        using (var band1 = session.ReadBand(ReaderImagePipeline.BandHeight, ReaderImagePipeline.BandHeight, NoLock))
        {
            Assert.NotNull(band1);
            Assert.Equal(6000 - ReaderImagePipeline.BandHeight, band1!.Height);
            AssertBandMatchesFullDecode(band1, full, bandStartRow: ReaderImagePipeline.BandHeight);
        }
    }

    [Fact]
    public void TryCreate_Png_ReturnsNull_ScanlineDecodeUnsupported()
    {
        byte[] bytes = EncodeStrip(width: 200, height: 6000, ImageFormat.Png);

        var session = StripDecodeSession.TryCreate(bytes, NoLock);

        Assert.Null(session);
    }

    [Fact]
    public void ReadBand_BackwardRequest_Throws()
    {
        byte[] bytes = EncodeStrip(width: 100, height: 6000, ImageFormat.Jpeg);
        using var session = StripDecodeSession.TryCreate(bytes, NoLock)!;

        using (session.ReadBand(4096, 1000, NoLock)) { }

        Assert.Throws<InvalidOperationException>(() => session.ReadBand(0, 1000, NoLock));
    }

    [Fact]
    public void ReadBand_LargeSkip_ChunksTheLockCallback_NotOneGiantAcquisition()
    {
        byte[] bytes = EncodeStrip(width: 100, height: 10000, ImageFormat.Jpeg);
        using var session = StripDecodeSession.TryCreate(bytes, NoLock)!;

        int lockCallCount = 0;
        void CountingLock(Action action)
        {
            lockCallCount++;
            action();
        }

        using var band = session.ReadBand(8192, 1808, CountingLock);

        Assert.NotNull(band);
        Assert.Equal(3, lockCallCount);
    }

    [Fact]
    public void ReadBand_PastTheStripsRealHeight_ReturnsNull()
    {
        byte[] bytes = EncodeStrip(width: 100, height: 500, ImageFormat.Jpeg);
        using var session = StripDecodeSession.TryCreate(bytes, NoLock)!;

        Assert.Null(session.ReadBand(500, 100, NoLock));
    }
}
