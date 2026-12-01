using System.IO.Compression;
using System.Text;
using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Archive;

public class CbzArchiveTests
{
    private static CbzArchive OpenFile(string path) => CbzArchive.Open(File.OpenRead(path));

    private static ArchiveError OpenError(string path) =>
        Assert.Throws<ArchiveException>(() => OpenFile(path).Dispose()).Error;

    [Fact]
    public void Lists_entries_with_normalised_names_and_pages_in_CE_order()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "ch2/10.jpg", "ch2/2.jpg", "ch10/1.jpg", "ComicInfo.xml", "__MACOSX/ch2/._2.jpg");
        using var guard = new SourceGuard(path);
        using var archive = OpenFile(path);

        Assert.Equal(new[] { @"ch2\10.jpg", @"ch2\2.jpg", @"ch10\1.jpg", "ComicInfo.xml", @"__MACOSX\ch2\._2.jpg" }, archive.Entries.Select(e => e.Name));
        Assert.Equal(new[] { @"ch2\2.jpg", @"ch2\10.jpg", @"ch10\1.jpg" }, archive.Pages.Select(p => p.Name));
    }

    [Fact]
    public void Reads_a_page_by_index()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "b.jpg", "a.jpg");
        using var guard = new SourceGuard(path);
        using var archive = OpenFile(path);

        Assert.Equal(Fixtures.PageBytes("a.jpg"), archive.ReadPage(0));
        Assert.Equal(Fixtures.PageBytes("b.jpg"), archive.ReadPage(1));
    }

    [Fact]
    public void Reads_stored_and_deflated_entries()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateMixedCompressionCbz(dir.File("mixed.cbz"));
        using var guard = new SourceGuard(path);
        using (var fs = File.OpenRead(path))
            Assert.Equal(new ushort[] { 0, 8 }, ZipCentralDirectory.TryReadMethods(fs));
        using var archive = OpenFile(path);

        Assert.Equal(Fixtures.PageBytes("001.jpg", 4096), archive.ReadPage(0));
        Assert.Equal(Fixtures.PageBytes("002.jpg", 4096), archive.ReadPage(1));
    }

    [Fact]
    public void Unsupported_compression_method_fails_only_that_page()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("lzma.cbz"), new[] { ("001.jpg", Fixtures.PageBytes("001.jpg")), ("002.jpg", Fixtures.PageBytes("002.jpg")) }, CompressionLevel.NoCompression);
        Fixtures.PatchCompressionMethod(path, "002.jpg", 14); // LZMA
        using var guard = new SourceGuard(path);
        using var archive = OpenFile(path);

        Assert.Equal(2, archive.Pages.Count);
        Assert.Equal(Fixtures.PageBytes("001.jpg"), archive.ReadPage(0));
        var ex = Assert.Throws<ArchiveException>(() => archive.ReadPage(1));
        Assert.Equal(ArchiveError.UnsupportedCompression, ex.Error);
        Assert.Contains("14", ex.Message);
    }

    [Fact]
    public void Zero_byte_file_is_not_an_archive()
    {
        using var dir = new TempDir();
        var path = dir.File("empty.cbz");
        File.WriteAllBytes(path, Array.Empty<byte>());
        using var guard = new SourceGuard(path);
        Assert.Equal(ArchiveError.NotAnArchive, OpenError(path));
    }

    [Fact]
    public void Renamed_png_is_not_an_archive()
    {
        using var dir = new TempDir();
        var path = dir.File("cover.cbz");
        File.WriteAllBytes(path, Fixtures.PageBytes("cover.png", 2048));
        using var guard = new SourceGuard(path);
        Assert.Equal(ArchiveError.NotAnArchive, OpenError(path));
    }

    [Fact]
    public void Truncated_zip_is_corrupt()
    {
        using var dir = new TempDir();
        var full = Fixtures.CreateCbz(dir.File("full.cbz"), Enumerable.Range(1, 20).Select(i => ($"{i:000}.jpg", Fixtures.PageBytes($"{i}", 2000))));
        var bytes = File.ReadAllBytes(full);
        var path = dir.File("truncated.cbz");
        File.WriteAllBytes(path, bytes.AsSpan(0, bytes.Length / 2).ToArray());
        using var guard = new SourceGuard(path);
        Assert.Equal(ArchiveError.Corrupt, OpenError(path));
    }

    [Fact]
    public void Zip_without_images_is_empty()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("noimages.cbz"), new[] { ("ComicInfo.xml", Encoding.UTF8.GetBytes("<ComicInfo/>")), ("readme.txt", "hi"u8.ToArray()) });
        using var guard = new SourceGuard(path);
        Assert.Equal(ArchiveError.Empty, OpenError(path));
    }

    [Fact]
    public void Zip_with_no_entries_at_all_is_empty()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("nothing.cbz"), Array.Empty<(string, byte[])>());
        using var guard = new SourceGuard(path);
        Assert.Equal(ArchiveError.Empty, OpenError(path));
    }

    [Fact]
    public void Damaged_entry_data_fails_only_that_page()
    {
        using var dir = new TempDir();
        byte[] first = Fixtures.RandomBytes(8000, 1), second = Fixtures.RandomBytes(8000, 2);
        var path = Fixtures.CreateCbz(dir.File("bad.cbz"), new[] { ("001.jpg", first), ("002.jpg", second) });
        // Scribble over the middle of the first entry's data (random bytes don't compress, so it spans ~8 KB).
        var bytes = File.ReadAllBytes(path);
        for (int i = 2000; i < 2400; i++)
            bytes[i] ^= 0x5A;
        File.WriteAllBytes(path, bytes);
        using var guard = new SourceGuard(path);
        using var archive = OpenFile(path);

        Assert.Equal(ArchiveError.EntryUnreadable, Assert.Throws<ArchiveException>(() => archive.ReadPage(0)).Error);
        Assert.Equal(second, archive.ReadPage(1));
    }

    [Fact]
    public void Non_seekable_stream_is_refused()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "1.jpg");
        using var s = new NonSeekableStream(File.OpenRead(path));
        Assert.Throws<ArgumentException>(() => CbzArchive.Open(s));
    }

    [Fact]
    public void Disposing_the_archive_closes_the_stream_unless_leaveOpen()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "1.jpg");
        var fs = File.OpenRead(path);
        CbzArchive.Open(fs).Dispose();
        Assert.False(fs.CanRead);

        using var fs2 = File.OpenRead(path);
        CbzArchive.Open(fs2, leaveOpen: true).Dispose();
        Assert.True(fs2.CanRead);
    }

    [Fact]
    public void Failed_open_closes_the_stream()
    {
        using var dir = new TempDir();
        var path = dir.File("x.cbz");
        File.WriteAllBytes(path, Fixtures.PageBytes("x"));
        var fs = File.OpenRead(path);
        Assert.Throws<ArchiveException>(() => CbzArchive.Open(fs));
        Assert.False(fs.CanRead);
    }

    [Fact]
    public void ComicInfo_at_the_root_is_read_case_insensitively()
    {
        using var dir = new TempDir();
        var xml = "<ComicInfo><Series>Akira</Series><Number>1</Number><Title>Tetsuo</Title><Manga>YesAndRightToLeft</Manga></ComicInfo>";
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), new[] { ("comicinfo.XML", Encoding.UTF8.GetBytes(xml)), ("1.jpg", Fixtures.PageBytes("1")) });
        using var guard = new SourceGuard(path);
        using var archive = OpenFile(path);

        Assert.Equal(new ComicInfoData(MangaYesNo.YesAndRightToLeft, "Akira", "1", "Tetsuo"), archive.ReadComicInfo());
    }

    [Fact]
    public void ComicInfo_in_a_subfolder_is_ignored_like_CE()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), new[] { ("sub/ComicInfo.xml", Encoding.UTF8.GetBytes("<ComicInfo><Manga>Yes</Manga></ComicInfo>")), ("1.jpg", Fixtures.PageBytes("1")) });
        using var archive = OpenFile(path);
        Assert.Null(archive.ReadComicInfo());
    }

    [Fact]
    public void No_ComicInfo_gives_null()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "1.jpg");
        using var archive = OpenFile(path);
        Assert.Null(archive.ReadComicInfo());
    }

    [Fact]
    public void Crc32_matches_the_standard_check_value()
    {
        Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));
        Assert.Equal(0u, Crc32.Compute(ReadOnlySpan<byte>.Empty));
        // Odd lengths exercise the byte-at-a-time tail after the 8-byte blocks.
        var data = Fixtures.RandomBytes(1_000_003, 9);
        uint reference = 0xFFFFFFFFu;
        foreach (byte b in data)
        {
            reference ^= b;
            for (int k = 0; k < 8; k++)
                reference = (reference & 1) != 0 ? 0xEDB88320u ^ (reference >> 1) : reference >> 1;
        }
        Assert.Equal(~reference, Crc32.Compute(data));
    }
}
