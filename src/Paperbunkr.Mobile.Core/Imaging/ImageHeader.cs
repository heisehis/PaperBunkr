using System.Buffers.Binary;

namespace Paperbunkr.Mobile.Core.Imaging;

/// <summary>
/// Reads an image's pixel size from its header without decoding it (PNG, JPEG, GIF, BMP, WebP). The reader uses it to decode a page
/// just large enough to fit the screen: without the real aspect, a very tall page (a webtoon strip) decoded "to the screen's width"
/// would come out many screens tall and take tens of megabytes (Step 9). Formats it doesn't know return false, and the caller falls back.
/// </summary>
public static class ImageHeader
{
    public static bool TryGetSize(ReadOnlySpan<byte> data, out int width, out int height)
    {
        width = height = 0;
        try
        {
            return TryPng(data, ref width, ref height)
                || TryGif(data, ref width, ref height)
                || TryBmp(data, ref width, ref height)
                || TryWebP(data, ref width, ref height)
                || TryJpeg(data, ref width, ref height);
        }
        catch (ArgumentOutOfRangeException)
        {
            width = height = 0;
            return false; // truncated header
        }
    }

    private static bool Valid(ref int width, ref int height, int w, int h)
    {
        if (w <= 0 || h <= 0)
            return false;
        width = w;
        height = h;
        return true;
    }

    private static bool TryPng(ReadOnlySpan<byte> d, ref int w, ref int h) =>
        d.Length >= 24 && d[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
        && d.Slice(12, 4).SequenceEqual("IHDR"u8)
        && Valid(ref w, ref h, BinaryPrimitives.ReadInt32BigEndian(d[16..]), BinaryPrimitives.ReadInt32BigEndian(d[20..]));

    private static bool TryGif(ReadOnlySpan<byte> d, ref int w, ref int h) =>
        d.Length >= 10 && (d[..6].SequenceEqual("GIF87a"u8) || d[..6].SequenceEqual("GIF89a"u8))
        && Valid(ref w, ref h, BinaryPrimitives.ReadUInt16LittleEndian(d[6..]), BinaryPrimitives.ReadUInt16LittleEndian(d[8..]));

    private static bool TryBmp(ReadOnlySpan<byte> d, ref int w, ref int h) =>
        d.Length >= 26 && d[0] == (byte)'B' && d[1] == (byte)'M'
        && Valid(ref w, ref h, BinaryPrimitives.ReadInt32LittleEndian(d[18..]), Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(d[22..])));

    private static bool TryWebP(ReadOnlySpan<byte> d, ref int w, ref int h)
    {
        if (d.Length < 30 || !d[..4].SequenceEqual("RIFF"u8) || !d.Slice(8, 4).SequenceEqual("WEBP"u8))
            return false;
        var chunk = d.Slice(12, 4);
        if (chunk.SequenceEqual("VP8X"u8))
            return Valid(ref w, ref h, 1 + (d[24] | d[25] << 8 | d[26] << 16), 1 + (d[27] | d[28] << 8 | d[29] << 16));
        if (chunk.SequenceEqual("VP8L"u8) && d[20] == 0x2F)
        {
            uint bits = BinaryPrimitives.ReadUInt32LittleEndian(d[21..]);
            return Valid(ref w, ref h, (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }
        if (chunk.SequenceEqual("VP8 "u8) && d[23] == 0x9D && d[24] == 0x01 && d[25] == 0x2A)
            return Valid(ref w, ref h, BinaryPrimitives.ReadUInt16LittleEndian(d[26..]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(d[28..]) & 0x3FFF);
        return false;
    }

    private static bool TryJpeg(ReadOnlySpan<byte> d, ref int w, ref int h)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8)
            return false;
        int i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF)
                return false;
            byte marker = d[i + 1];
            if (marker == 0xFF)
            {
                i++; // fill byte
                continue;
            }
            if (marker is 0xD8 or 0x01 || marker is >= 0xD0 and <= 0xD7)
            {
                i += 2; // markers without a length
                continue;
            }
            int length = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 2)..]);
            // SOF0-SOF15 carry the frame size, except DHT (C4), JPG (C8) and DAC (CC).
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                return Valid(ref w, ref h, BinaryPrimitives.ReadUInt16BigEndian(d[(i + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(d[(i + 5)..]));
            if (length < 2)
                return false;
            i += 2 + length;
        }
        return false;
    }
}
