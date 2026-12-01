using System.Buffers.Binary;

namespace Paperbunkr.Mobile.Core.Archive;

/// <summary>
/// Reads each entry's compression method straight from the zip central directory, in central-directory order (the same
/// order <see cref="System.IO.Compression.ZipArchive.Entries"/> uses). <c>ZipArchiveEntry</c> doesn't expose the method
/// in .NET 10, and an unsupported method only surfaces as a generic <see cref="InvalidDataException"/> on open, which
/// can't be told apart from a damaged entry. Returns null when the directory can't be parsed; callers then fall back to
/// reporting <see cref="ArchiveError.EntryUnreadable"/>.
/// </summary>
internal static class ZipCentralDirectory
{
    private const uint EocdSignature = 0x06054b50;
    private const uint Zip64LocatorSignature = 0x07064b50;
    private const uint Zip64EocdSignature = 0x06064b50;
    private const uint CentralHeaderSignature = 0x02014b50;
    private const int EocdSize = 22;
    private const int MaxCommentLength = ushort.MaxValue;

    public static ushort[]? TryReadMethods(Stream stream)
    {
        long origin = stream.Position;
        try
        {
            return ReadMethods(stream);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or OverflowException)
        {
            return null;
        }
        finally
        {
            stream.Position = origin;
        }
    }

    private static ushort[]? ReadMethods(Stream stream)
    {
        long length = stream.Length;
        if (length < EocdSize)
            return null;

        int tailLength = (int)Math.Min(length, EocdSize + MaxCommentLength);
        var tail = new byte[tailLength];
        stream.Position = length - tailLength;
        stream.ReadExactly(tail);

        int eocd = -1;
        for (int i = tailLength - EocdSize; i >= 0; i--)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(i)) == EocdSignature)
            {
                eocd = i;
                break;
            }
        }
        if (eocd < 0)
            return null;

        long entryCount = BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(eocd + 10));
        long cdSize = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(eocd + 12));
        long cdOffset = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(eocd + 16));

        if (entryCount == 0xFFFF || cdSize == 0xFFFFFFFF || cdOffset == 0xFFFFFFFF)
        {
            long locatorPos = length - tailLength + eocd - 20;
            if (locatorPos < 0)
                return null;
            var locator = new byte[20];
            stream.Position = locatorPos;
            stream.ReadExactly(locator);
            if (BinaryPrimitives.ReadUInt32LittleEndian(locator) != Zip64LocatorSignature)
                return null;
            long zip64EocdPos = (long)BinaryPrimitives.ReadUInt64LittleEndian(locator.AsSpan(8));
            var zip64 = new byte[56];
            stream.Position = zip64EocdPos;
            stream.ReadExactly(zip64);
            if (BinaryPrimitives.ReadUInt32LittleEndian(zip64) != Zip64EocdSignature)
                return null;
            entryCount = checked((long)BinaryPrimitives.ReadUInt64LittleEndian(zip64.AsSpan(32)));
            cdSize = checked((long)BinaryPrimitives.ReadUInt64LittleEndian(zip64.AsSpan(40)));
            cdOffset = checked((long)BinaryPrimitives.ReadUInt64LittleEndian(zip64.AsSpan(48)));
        }

        if (cdOffset + cdSize > length || cdSize > int.MaxValue || entryCount > cdSize / 46 + 1)
            return null;

        var cd = new byte[cdSize];
        stream.Position = cdOffset;
        stream.ReadExactly(cd);

        var methods = new List<ushort>((int)entryCount);
        int pos = 0;
        while (pos + 46 <= cd.Length && BinaryPrimitives.ReadUInt32LittleEndian(cd.AsSpan(pos)) == CentralHeaderSignature)
        {
            methods.Add(BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 10)));
            int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 28));
            int extraLength = BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 30));
            int commentLength = BinaryPrimitives.ReadUInt16LittleEndian(cd.AsSpan(pos + 32));
            pos += 46 + nameLength + extraLength + commentLength;
        }
        return methods.ToArray();
    }
}
