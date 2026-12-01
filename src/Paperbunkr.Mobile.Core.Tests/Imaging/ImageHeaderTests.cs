using System.Buffers.Binary;
using Paperbunkr.Mobile.Core.Imaging;

namespace Paperbunkr.Mobile.Core.Tests.Imaging;

public class ImageHeaderTests
{
    private static (int, int)? Size(byte[] data) => ImageHeader.TryGetSize(data, out int w, out int h) ? (w, h) : null;

    [Fact]
    public void Png_reads_IHDR()
    {
        var d = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(d, 0);
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(8), 13);
        "IHDR"u8.CopyTo(d.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(16), 800);
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(20), 12000);
        Assert.Equal((800, 12000), Size(d));
    }

    [Fact]
    public void Gif_and_bmp_read_their_headers()
    {
        var gif = new byte[13];
        "GIF89a"u8.CopyTo(gif);
        BinaryPrimitives.WriteUInt16LittleEndian(gif.AsSpan(6), 640);
        BinaryPrimitives.WriteUInt16LittleEndian(gif.AsSpan(8), 480);
        Assert.Equal((640, 480), Size(gif));

        var bmp = new byte[54];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18), 1200);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22), -1800); // top-down BMPs store a negative height
        Assert.Equal((1200, 1800), Size(bmp));
    }

    [Fact]
    public void Jpeg_skips_segments_until_the_frame_header()
    {
        var d = new List<byte> { 0xFF, 0xD8 };
        d.AddRange(new byte[] { 0xFF, 0xE0, 0x00, 0x10 }); // APP0, length 16
        d.AddRange(new byte[14]);
        d.AddRange(new byte[] { 0xFF, 0xC4, 0x00, 0x04, 0x00, 0x00 }); // DHT, not a frame header
        d.AddRange(new byte[] { 0xFF, 0xC2, 0x00, 0x11, 0x08 });       // SOF2 (progressive)
        d.AddRange(new byte[] { 0x0B, 0xB8, 0x07, 0xD0 });             // height 3000, width 2000
        d.AddRange(new byte[12]);
        Assert.Equal((2000, 3000), Size(d.ToArray()));
    }

    [Fact]
    public void WebP_reads_all_three_chunk_kinds()
    {
        byte[] Riff(string chunk, params byte[] payload)
        {
            var d = new byte[30 + payload.Length];
            "RIFF"u8.CopyTo(d);
            "WEBP"u8.CopyTo(d.AsSpan(8));
            System.Text.Encoding.ASCII.GetBytes(chunk).CopyTo(d, 12);
            payload.CopyTo(d, 20);
            return d;
        }

        var vp8x = Riff("VP8X", 0, 0, 0, 0, 0x7F, 0x02, 0x00, 0x7F, 0x0C, 0x00); // 640 x 3200 (stored minus one)
        Assert.Equal((640, 3200), Size(vp8x));

        uint bits = (800 - 1) | ((1200u - 1) << 14);
        var lossless = Riff("VP8L", 0x2F, (byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), (byte)(bits >> 24));
        Assert.Equal((800, 1200), Size(lossless));

        var lossy = Riff("VP8 ", 0, 0, 0, 0x9D, 0x01, 0x2A, 0x20, 0x03, 0x58, 0x02); // 800 x 600
        Assert.Equal((800, 600), Size(lossy));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00 })]       // truncated JPEG
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A })] // truncated PNG
    [InlineData(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30 })]
    public void Unknown_or_truncated_data_returns_false(byte[] data)
    {
        Assert.Null(Size(data));
    }
}
