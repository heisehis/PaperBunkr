using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Paperbunkr.App.Tests;

internal static class MobiFixture
{
    public static string Create(string path, string title = "Test Novel", string author = "Ada Author", bool compressed = true, string? htmlBody = null, IReadOnlyList<(int Type, string Value)>? extraExth = null, IReadOnlyList<byte[]>? extraImages = null)
    {
        string html = htmlBody ?? "<html><body>"
            + "<h1>The Beginning</h1>"
            + "<p>It was a dark and stormy night. " + string.Concat(Enumerable.Repeat("Padding to force a second PalmDOC record. ", 150)) + "</p>"
            + "<h1>The End</h1>"
            + "<p>And so it ended, quietly.</p>"
            + "</body></html>";

        byte[] textBytes = Encoding.UTF8.GetBytes(html);
        var textRecords = compressed
            ? SplitAndCompress(textBytes, 4096)
            : SplitPlain(textBytes, 4096);

        byte[] coverBytes = { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00 };

        byte[] record0 = BuildRecord0(title, author, textBytes.Length, textRecords.Count, compressed ? 2 : 1, encryptionType: 0, coverRecordIndex: 0, extraExth, firstImageIndex: 1 + textRecords.Count);

        var allRecords = new List<byte[]> { record0 };
        allRecords.AddRange(textRecords);
        allRecords.Add(coverBytes);
        if (extraImages is not null)
        {
            allRecords.AddRange(extraImages);
        }

        File.WriteAllBytes(path, BuildPdb("test-book", allRecords));
        return path;
    }

    public static string CreateDrmProtected(string path)
    {
        byte[] record0 = BuildRecord0("DRM Book", "Someone", textLength: 0, textRecordCount: 0, compressionType: 1, encryptionType: 2, coverRecordIndex: null);
        File.WriteAllBytes(path, BuildPdb("drm-book", new List<byte[]> { record0 }));
        return path;
    }

    public static string CreateHuffmanCompressed(string path)
    {
        byte[] record0 = BuildRecord0("Huffman Book", "Someone", textLength: 0, textRecordCount: 0, compressionType: 17480, encryptionType: 0, coverRecordIndex: null);
        File.WriteAllBytes(path, BuildPdb("huff-book", new List<byte[]> { record0 }));
        return path;
    }

    private static List<byte[]> SplitPlain(byte[] textBytes, int recordSize)
    {
        var records = new List<byte[]>();
        for (int offset = 0; offset < textBytes.Length; offset += recordSize)
        {
            int length = Math.Min(recordSize, textBytes.Length - offset);
            var chunk = new byte[length];
            Array.Copy(textBytes, offset, chunk, 0, length);
            records.Add(chunk);
        }

        if (records.Count == 0)
        {
            records.Add(Array.Empty<byte>());
        }

        return records;
    }

    private static List<byte[]> SplitAndCompress(byte[] textBytes, int recordSize)
    {
        var plainRecords = SplitPlain(textBytes, recordSize);
        var compressed = new List<byte[]>();
        foreach (var plain in plainRecords)
        {
            using var output = new MemoryStream();
            int pos = 0;
            while (pos < plain.Length)
            {
                int chunkLength = Math.Min(8, plain.Length - pos);
                output.WriteByte((byte)chunkLength);
                output.Write(plain, pos, chunkLength);
                pos += chunkLength;
            }

            compressed.Add(output.ToArray());
        }

        return compressed;
    }

    private static byte[] BuildRecord0(string title, string author, int textLength, int textRecordCount, int compressionType, int encryptionType, int? coverRecordIndex, IReadOnlyList<(int Type, string Value)>? extraExth = null, int firstImageIndex = 0)
    {
        byte[] titleBytes = Encoding.UTF8.GetBytes(title);
        byte[] authorBytes = Encoding.UTF8.GetBytes(author);

        const int mobiHeaderLength = 232;
        int fullNameOffset = 16 + mobiHeaderLength;
        int exthStart = 16 + mobiHeaderLength;

        var exthRecords = new List<(int Type, byte[] Data)>
        {
            (100, authorBytes),
            (503, titleBytes),
        };

        if (extraExth is not null)
        {
            foreach (var (type, value) in extraExth)
            {
                exthRecords.Add((type, Encoding.UTF8.GetBytes(value)));
            }
        }

        if (coverRecordIndex is { } coverIndex)
        {
            exthRecords.Add((201, BigEndianBytes((uint)coverIndex)));
        }

        int exthHeaderLength = 12 + exthRecords.Sum(r => 8 + r.Data.Length);
        int exthPadding = (4 - exthHeaderLength % 4) % 4;

        int actualFullNameOffset = exthStart + exthHeaderLength + exthPadding;

        int totalLength = actualFullNameOffset + titleBytes.Length;
        var buffer = new byte[totalLength];

        WriteUInt16BE(buffer, 0, (ushort)compressionType);
        WriteUInt32BE(buffer, 4, (uint)textLength);
        WriteUInt16BE(buffer, 8, (ushort)textRecordCount);
        WriteUInt16BE(buffer, 10, 4096);
        WriteUInt16BE(buffer, 12, (ushort)encryptionType);

        Encoding.ASCII.GetBytes("MOBI").CopyTo(buffer, 16);
        WriteUInt32BE(buffer, 20, (uint)mobiHeaderLength);
        WriteUInt32BE(buffer, 28, 65001);
        WriteUInt32BE(buffer, 84, (uint)actualFullNameOffset);
        WriteUInt32BE(buffer, 88, (uint)titleBytes.Length);
        WriteUInt32BE(buffer, 108, (uint)firstImageIndex);
        WriteUInt32BE(buffer, 128, 0x40);

        int pos = exthStart;
        Encoding.ASCII.GetBytes("EXTH").CopyTo(buffer, pos);
        WriteUInt32BE(buffer, pos + 8, (uint)exthRecords.Count);
        pos += 12;
        foreach (var (type, data) in exthRecords)
        {
            WriteUInt32BE(buffer, pos, (uint)type);
            WriteUInt32BE(buffer, pos + 4, (uint)(8 + data.Length));
            data.CopyTo(buffer, pos + 8);
            pos += 8 + data.Length;
        }

        titleBytes.CopyTo(buffer, actualFullNameOffset);

        return buffer;
    }

    private static byte[] BuildPdb(string name, List<byte[]> records)
    {
        const int headerSize = 78;
        int recordTableSize = records.Count * 8;
        int dataStart = headerSize + recordTableSize;

        using var stream = new MemoryStream();
        var nameBytes = new byte[32];
        Encoding.ASCII.GetBytes(name).CopyTo(nameBytes, 0);
        stream.Write(nameBytes, 0, 32);
        WriteUInt16BEToStream(stream, 0);
        WriteUInt16BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        stream.Write(Encoding.ASCII.GetBytes("BOOK"), 0, 4);
        stream.Write(Encoding.ASCII.GetBytes("MOBI"), 0, 4);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt32BEToStream(stream, 0);
        WriteUInt16BEToStream(stream, (ushort)records.Count);

        int offset = dataStart;
        foreach (var record in records)
        {
            WriteUInt32BEToStream(stream, (uint)offset);
            stream.WriteByte(0);
            stream.WriteByte(0);
            stream.WriteByte(0);
            stream.WriteByte(0);
            offset += record.Length;
        }

        foreach (var record in records)
        {
            stream.Write(record, 0, record.Length);
        }

        return stream.ToArray();
    }

    private static byte[] BigEndianBytes(uint value) => new[]
    {
        (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value,
    };

    private static void WriteUInt16BE(byte[] buffer, int offset, ushort value)
    {
        buffer[offset] = (byte)(value >> 8);
        buffer[offset + 1] = (byte)value;
    }

    private static void WriteUInt32BE(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static void WriteUInt16BEToStream(MemoryStream stream, ushort value)
    {
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static void WriteUInt32BEToStream(MemoryStream stream, uint value)
    {
        stream.WriteByte((byte)(value >> 24));
        stream.WriteByte((byte)(value >> 16));
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }
}
