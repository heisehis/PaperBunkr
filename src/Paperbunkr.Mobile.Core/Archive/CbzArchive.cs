using System.IO.Compression;

namespace Paperbunkr.Mobile.Core.Archive;

public sealed class CbzArchive : IDisposable
{
    private static readonly ushort[] SupportedMethods = { 0, 8, 9 };

    internal const long MaxEntryBytes = 256L * 1024 * 1024;

    private readonly ZipArchive zip;
    private readonly ushort[]? methods;
    private readonly Lock readLock = new();
    private Stream? ownedStream;
    private bool disposed;

    private CbzArchive(ZipArchive zip, ushort[]? methods, IReadOnlyList<ArchiveEntryInfo> entries, IReadOnlyList<PageEntry> pages)
    {
        this.zip = zip;
        this.methods = methods;
        Entries = entries;
        Pages = pages;
    }

    public IReadOnlyList<ArchiveEntryInfo> Entries { get; }

    public IReadOnlyList<PageEntry> Pages { get; }

    public static CbzArchive Open(Stream stream, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("CbzArchive needs a readable, seekable stream; wrap it with SeekableStreamAdapter.", nameof(stream));

        bool handedOver = false;
        try
        {
            if (!HasZipSignature(stream))
                throw new ArchiveException(ArchiveError.NotAnArchive, "This file isn't a CBZ (zip) archive.");

            ushort[]? methods = ZipCentralDirectory.TryReadMethods(stream);

            ZipArchive zip;
            try
            {
                zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentOutOfRangeException or EndOfStreamException)
            {
                throw new ArchiveException(ArchiveError.Corrupt, "This archive is damaged or incomplete.", ex);
            }

            IReadOnlyList<ArchiveEntryInfo> entries;
            try
            {
                var list = new List<ArchiveEntryInfo>(zip.Entries.Count);
                for (int i = 0; i < zip.Entries.Count; i++)
                {
                    var e = zip.Entries[i];
                    list.Add(new ArchiveEntryInfo(i, PageList.NormalizeEntryName(e.FullName), e.Length));
                }
                entries = list;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                zip.Dispose();
                throw new ArchiveException(ArchiveError.Corrupt, "This archive is damaged or incomplete.", ex);
            }

            if (methods is not null && methods.Length != entries.Count)
                methods = null;

            var pages = PageList.Build(entries);
            if (pages.Count == 0)
            {
                zip.Dispose();
                throw new ArchiveException(ArchiveError.Empty, "This archive has no pages this reader can show.");
            }

            var archive = new CbzArchive(zip, methods, entries, pages);
            archive.ownedStream = leaveOpen ? null : stream;
            handedOver = true;
            return archive;
        }
        finally
        {
            if (!handedOver && !leaveOpen)
                stream.Dispose();
        }
    }

    public byte[] ReadPage(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, Pages.Count);
        return ReadEntry(Pages[pageIndex].EntryOrdinal);
    }

    public byte[] ReadEntry(int ordinal)
    {
        lock (readLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var entry = zip.Entries[ordinal];
            if (methods is not null && Array.IndexOf(SupportedMethods, methods[ordinal]) < 0)
                throw new ArchiveException(ArchiveError.UnsupportedCompression,
                    $"This page is compressed in a way Paperbunkr can't open yet (zip method {methods[ordinal]}).");
            if (entry.IsEncrypted)
                throw new ArchiveException(ArchiveError.EntryUnreadable, "This page is password-protected.");
            if (entry.Length > MaxEntryBytes)
                throw new ArchiveException(ArchiveError.EntryUnreadable, "This page is too large to open.");
            try
            {
                using var input = entry.Open();
                var buffer = new MemoryStream((int)entry.Length);
                input.CopyTo(buffer);
                byte[] data = buffer.ToArray();
                if (data.LongLength != entry.Length || Crc32.Compute(data) != entry.Crc32)
                    throw new ArchiveException(ArchiveError.EntryUnreadable, "This page is damaged (its checksum doesn't match).");
                return data;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException)
            {
                throw new ArchiveException(ArchiveError.EntryUnreadable, "This page couldn't be read; the archive may be damaged.", ex);
            }
        }
    }

    public ComicInfoData? ReadComicInfo()
    {
        foreach (var e in Entries)
        {
            if (!string.Equals(e.Name, ComicInfoReader.FileName, StringComparison.OrdinalIgnoreCase))
                continue;
            byte[] bytes;
            try
            {
                bytes = ReadEntry(e.Ordinal);
            }
            catch (ArchiveException)
            {
                return null;
            }
            return ComicInfoReader.Read(bytes);
        }
        return null;
    }

    public void Dispose()
    {
        lock (readLock)
        {
            if (disposed)
                return;
            disposed = true;
            zip.Dispose();
            ownedStream?.Dispose();
        }
    }

    private static bool HasZipSignature(Stream stream)
    {
        if (stream.Length < 4)
            return false;
        Span<byte> sig = stackalloc byte[4];
        stream.Position = 0;
        stream.ReadExactly(sig);
        stream.Position = 0;
        return sig[0] == (byte)'P' && sig[1] == (byte)'K'
            && ((sig[2] == 3 && sig[3] == 4) || (sig[2] == 5 && sig[3] == 6) || (sig[2] == 7 && sig[3] == 8));
    }
}
