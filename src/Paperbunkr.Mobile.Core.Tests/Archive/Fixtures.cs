using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Paperbunkr.Mobile.Core.Tests.Archive;

/// <summary>A fresh temp directory per test, removed afterwards. No fixture binaries are checked in.</summary>
public sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pb-mobile-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>Records a source file's bytes and timestamp and asserts on dispose that neither changed.</summary>
public sealed class SourceGuard : IDisposable
{
    private readonly string path;
    private readonly byte[] hash;
    private readonly DateTime written;

    public SourceGuard(string path)
    {
        this.path = path;
        hash = SHA256.HashData(File.ReadAllBytes(path));
        written = File.GetLastWriteTimeUtc(path);
    }

    public void Dispose()
    {
        Assert.Equal(hash, SHA256.HashData(File.ReadAllBytes(path)));
        Assert.Equal(written, File.GetLastWriteTimeUtc(path));
    }
}

public static class Fixtures
{
    public static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>Recognisable fake page bytes: a PNG signature plus the name, so reads can be checked.</summary>
    public static byte[] PageBytes(string name, int padding = 64)
    {
        var bytes = new List<byte>(PngSignature);
        bytes.AddRange(Encoding.UTF8.GetBytes(name));
        bytes.AddRange(Enumerable.Repeat((byte)'x', padding));
        return bytes.ToArray();
    }

    /// <summary>Incompressible bytes (seeded), for fixtures whose layout must not shrink under deflate.</summary>
    public static byte[] RandomBytes(int length, int seed)
    {
        var data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    public static string CreateCbz(string path, IEnumerable<(string Name, byte[] Data)> entries, CompressionLevel level = CompressionLevel.Optimal)
    {
        using (var fs = new FileStream(path, FileMode.CreateNew))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (name, data) in entries)
            {
                var entry = zip.CreateEntry(name, level);
                using var s = entry.Open();
                s.Write(data);
            }
        }
        return path;
    }

    public static string CreateCbz(string path, params string[] pageNames) =>
        CreateCbz(path, pageNames.Select(n => (n, PageBytes(n))));

    public static string CreateMixedCompressionCbz(string path)
    {
        using (var fs = new FileStream(path, FileMode.CreateNew))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (name, level) in new[] { ("001.jpg", CompressionLevel.NoCompression), ("002.jpg", CompressionLevel.Optimal) })
            {
                var entry = zip.CreateEntry(name, level);
                using var s = entry.Open();
                s.Write(PageBytes(name, padding: 4096));
            }
        }
        return path;
    }

    /// <summary>Rewrites one entry's compression method in both its local header and its central-directory header,
    /// the way a zip written by another tool with e.g. LZMA (14) or BZip2 (12) would look.</summary>
    public static void PatchCompressionMethod(string path, string entryName, ushort method)
    {
        var bytes = File.ReadAllBytes(path);
        var name = Encoding.UTF8.GetBytes(entryName);
        bool local = false, central = false;
        for (int i = 0; i + 46 < bytes.Length; i++)
        {
            uint sig = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i));
            if (sig == 0x04034b50 && NameAt(bytes, i + 30, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i + 26)), name))
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i + 8), method);
                local = true;
            }
            else if (sig == 0x02014b50 && NameAt(bytes, i + 46, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i + 28)), name))
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i + 10), method);
                central = true;
            }
        }
        Assert.True(local && central, "entry headers not found");
        File.WriteAllBytes(path, bytes);
    }

    private static bool NameAt(byte[] bytes, int offset, int length, byte[] name) =>
        length == name.Length && offset + length <= bytes.Length && bytes.AsSpan(offset, length).SequenceEqual(name);
}

/// <summary>A read-only, forward-only wrapper: what some cloud document providers hand back.</summary>
public sealed class NonSeekableStream : Stream
{
    private readonly Stream inner;
    private readonly long failAfter;
    private long read;

    public NonSeekableStream(Stream inner, long failAfter = long.MaxValue)
    {
        this.inner = inner;
        this.failAfter = failAfter;
    }

    public bool Disposed { get; private set; }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (read >= failAfter)
            throw new IOException("Simulated provider failure mid-stream.");
        int n = inner.Read(buffer, offset, (int)Math.Min(count, Math.Max(1, failAfter - read)));
        read += n;
        return n;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !Disposed)
        {
            Disposed = true;
            inner.Dispose();
        }
        base.Dispose(disposing);
    }
}
