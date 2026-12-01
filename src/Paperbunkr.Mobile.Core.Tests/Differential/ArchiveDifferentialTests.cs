extern alias Desktop;

using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.Versioning;
using System.Text;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Tests.Archive;
using SharpCompress.Archives;
using CompressionType = SharpCompress.Common.CompressionType;
using SharpCompress.Writers;
using SharpCompress.Writers.Zip;
using Xunit.Abstractions;
using DesktopCbzProvider = Desktop::cYo.Projects.ComicRack.Engine.IO.Provider.Readers.CbzComicProvider;
using DesktopComicInfo = Desktop::cYo.Projects.ComicRack.Engine.ComicInfo;
using DesktopSevenZip = Desktop::cYo.Projects.ComicRack.Engine.IO.Provider.Readers.Archive.SevenZipEngine;
using KnownFileFormats = Desktop::cYo.Projects.ComicRack.Engine.IO.Provider.KnownFileFormats;

namespace Paperbunkr.Mobile.Core.Tests.Differential;

/// <summary>
/// Mobile's ZipArchive reader against the desktop's default CBZ engine (7z.dll, library mode, via CbzComicProvider) on the
/// same fixture files, plus the ZipArchive-vs-SharpCompress comparison the plan's Step 2 asks for. Windows host only.
/// </summary>
[SupportedOSPlatform("windows")]
public class ArchiveDifferentialTests
{
    private readonly ITestOutputHelper output;

    public ArchiveDifferentialTests(ITestOutputHelper output) => this.output = output;

    private static IReadOnlyList<string> DesktopEntryNames(string path) =>
        new DesktopSevenZip(KnownFileFormats.CBZ, libraryMode: true).GetEntryList(path).Select(i => i.Name).ToList();

    private static IReadOnlyList<string> DesktopPageNames(string path)
    {
        using var provider = new DesktopCbzProvider();
        provider.Open(path, async: false);
        return Enumerable.Range(0, provider.Count).Select(i => provider.GetImageInfo(i).Name).ToList();
    }

    private static IReadOnlyList<string> MobilePageNames(string path)
    {
        using var archive = CbzArchive.Open(File.OpenRead(path));
        return archive.Pages.Select(p => p.Name).ToList();
    }

    private static readonly string[] SeparatorFixture =
    {
        "Chapter 10/001.jpg", "Chapter 2/002.jpg", "Chapter 2/001.jpg", "Chapter 1/005.jpg", "Chapter 1/", "Chapter 1 extra.jpg",
        "Chapter 1-a/001.jpg", "Chapter 1_a/001.jpg", "Chapter 1.5/001.jpg", "cover.jpg", "Cover.JPG", "a/b/c/001.png",
        "a/b/c/", "a/b/", "a/", "__MACOSX/Chapter 2/._001.jpg", "Chapter 2/.DS_Store/x.png", "ComicInfo.xml", "notes.txt",
        "Ünïcødé 3/1.jpg", "日本語 2/01.png", "日本語 11/01.png", "z.webp", "y.HEIC", "x.jxl", "w.djvu",
    };

    [Fact]
    public void Entry_names_match_7zip_with_forward_slash_zip()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("fwd.cbz"), SeparatorFixture.Select(n => (n, n.EndsWith('/') ? Array.Empty<byte>() : Fixtures.PageBytes(n))));
        using var guard = new SourceGuard(path);

        using var archive = CbzArchive.Open(File.OpenRead(path));
        var desktop = DesktopEntryNames(path);
        output.WriteLine("7-Zip kpidPath: " + string.Join(" | ", desktop));
        Assert.Equal(desktop, archive.Entries.Select(e => e.Name));
    }

    [Fact]
    public void Entry_names_match_7zip_with_backslash_zip()
    {
        using var dir = new TempDir();
        var names = SeparatorFixture.Where(n => !n.EndsWith('/')).Select(n => n.Replace('/', '\\')).ToArray();
        var path = Fixtures.CreateCbz(dir.File("back.cbz"), names.Select(n => (n, Fixtures.PageBytes(n))));
        using var guard = new SourceGuard(path);

        using var archive = CbzArchive.Open(File.OpenRead(path));
        Assert.Equal(DesktopEntryNames(path), archive.Entries.Select(e => e.Name));
    }

    [Fact]
    public void Page_list_matches_desktop_CbzComicProvider()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("pages.cbz"), SeparatorFixture.Select(n => (n, n.EndsWith('/') ? Array.Empty<byte>() : Fixtures.PageBytes(n, 400))));
        using var guard = new SourceGuard(path);

        var desktop = DesktopPageNames(path);
        output.WriteLine("Desktop pages: " + string.Join(" | ", desktop));
        Assert.Equal(desktop, MobilePageNames(path));
    }

    [Fact]
    public void Page_list_matches_desktop_on_a_large_shuffled_fixture()
    {
        using var dir = new TempDir();
        var rng = new Random(17);
        var names = Enumerable.Range(1, 300)
            .Select(i => rng.Next(4) switch
            {
                0 => $"Vol {i % 7}/Chapter {i % 13}/Page {i}.jpg",
                1 => $"v{i % 3:00}/c{i:000}/p{i % 20}.PNG",
                2 => $"img_{i}.webp",
                _ => $"IMG{i:0000}.Jpeg",
            })
            .Distinct()
            .OrderBy(_ => rng.Next())
            .ToList();
        var path = Fixtures.CreateCbz(dir.File("large.cbz"), names.Select(n => (n, Fixtures.PageBytes(n, 32))));
        Assert.Equal(DesktopPageNames(path), MobilePageNames(path));
    }

    public static readonly string[] ComicInfoSamples =
    {
        "<ComicInfo><Manga>YesAndRightToLeft</Manga><Series>S</Series><Number>1</Number><Title>T</Title></ComicInfo>",
        "<ComicInfo><Manga>Yes</Manga></ComicInfo>",
        "<ComicInfo><Manga>No</Manga></ComicInfo>",
        "<ComicInfo><Manga>Unknown</Manga></ComicInfo>",
        "<ComicInfo><Manga>yes</Manga></ComicInfo>",
        "<ComicInfo><Manga>2</Manga></ComicInfo>",
        "<ComicInfo><Manga> Yes </Manga></ComicInfo>",
        "<ComicInfo><Manga></Manga></ComicInfo>",
        "<ComicInfo><Series>X</Series><Year>abc</Year></ComicInfo>",
        "<ComicInfo><Year></Year></ComicInfo>",
        "<ComicInfo><Year> 1990 </Year></ComicInfo>",
        "<ComicInfo><Count>-1</Count><Volume>2001</Volume><PageCount>12</PageCount><Day>31</Day></ComicInfo>",
        "<ComicInfo><BlackAndWhite>maybe</BlackAndWhite></ComicInfo>",
        "<ComicInfo><BlackAndWhite>Yes</BlackAndWhite></ComicInfo>",
        "<ComicInfo><CommunityRating>great</CommunityRating></ComicInfo>",
        "<ComicInfo><CommunityRating>4.5</CommunityRating></ComicInfo>",
        "<ComicInfo><Summary><b>bold</b></Summary></ComicInfo>",
        "<ComicInfo><Series>A</Series><Series>B</Series></ComicInfo>",
        "<ComicInfo><Series>  spaced  </Series><Title><![CDATA[cdata & co]]></Title></ComicInfo>",
        "<comicinfo><Manga>Yes</Manga></comicinfo>",
        "<ComicInfo xmlns=\"urn:other\"><Manga>Yes</Manga></ComicInfo>",
        "<ComicInfo xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\"><Series>S</Series><Manga>YesAndRightToLeft</Manga></ComicInfo>",
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<ComicInfo>\n  <Series>Line\r\nBreak</Series>\n  <Unknown>ignored</Unknown>\n</ComicInfo>",
        "<ComicInfo><Pages><Page Image=\"0\" Type=\"FrontCover\"/></Pages><Manga>Yes</Manga></ComicInfo>",
        "<ComicInfo/>",
        "<ComicInfo>text<Series>S</Series></ComicInfo>",
        "not xml",
        "",
    };

    [Fact]
    public void ComicInfo_outcome_matches_desktop_Deserialize()
    {
        foreach (var xml in ComicInfoSamples)
        {
            var desktop = DesktopComicInfo.Deserialize(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
            var mobile = ComicInfoReader.Read(Encoding.UTF8.GetBytes(xml));
            Assert.True((desktop is null) == (mobile is null), $"accept/reject differs for: {xml} (desktop {(desktop is null ? "null" : "ok")})");
            if (desktop is null)
                continue;
            Assert.True((int)desktop.Manga == (int)mobile!.Manga, $"Manga differs for: {xml}");
            Assert.True(desktop.Series == mobile.Series, $"Series differs for: {xml}: '{desktop.Series}' vs '{mobile.Series}'");
            Assert.True(desktop.Number == mobile.Number, $"Number differs for: {xml}");
            Assert.True(desktop.Title == mobile.Title, $"Title differs for: {xml}: '{desktop.Title}' vs '{mobile.Title}'");
        }
    }

    [Fact]
    public void Damaged_stored_page_is_refused_like_7zip()
    {
        using var dir = new TempDir();
        byte[] first = Fixtures.RandomBytes(8000, 1), second = Fixtures.RandomBytes(8000, 2);
        var path = Fixtures.CreateCbz(dir.File("bad.cbz"), new[] { ("001.jpg", first), ("002.jpg", second) });
        var bytes = File.ReadAllBytes(path);
        for (int i = 2000; i < 2400; i++)
            bytes[i] ^= 0x5A;
        File.WriteAllBytes(path, bytes);

        byte[]? desktop;
        using (var provider = new DesktopCbzProvider())
        {
            provider.Open(path, async: false);
            desktop = provider.GetByteImage(0);
        }
        output.WriteLine($"Desktop 7-Zip on the damaged page: {(desktop is null ? "null (refused)" : $"{desktop.Length} bytes, equal to original: {desktop.AsSpan().SequenceEqual(first)}")}");
        Assert.True(desktop is null || !desktop.AsSpan().SequenceEqual(first));

        using var archive = CbzArchive.Open(File.OpenRead(path));
        Assert.Equal(ArchiveError.EntryUnreadable, Assert.Throws<ArchiveException>(() => archive.ReadPage(0)).Error);
    }

    // ---- ZipArchive vs SharpCompress (plan Step 2) ----

    private static string CreateWithSharpCompress(string path, CompressionType compression, params string[] names)
    {
        using var fs = File.Create(path);
        using var writer = new ZipWriter(fs, new ZipWriterOptions(compression));
        foreach (var name in names)
            writer.Write(name, new MemoryStream(Fixtures.PageBytes(name, 3000)));
        return path;
    }

    [Theory]
    [InlineData(CompressionType.BZip2, 12)]
    [InlineData(CompressionType.LZMA, 14)]
    public void Zip_methods_ZipArchive_lacks_are_reported_while_SharpCompress_and_7zip_read_them(CompressionType compression, int method)
    {
        using var dir = new TempDir();
        var path = CreateWithSharpCompress(dir.File($"{compression}.cbz"), compression, "1.jpg", "2.jpg");
        using var guard = new SourceGuard(path);

        using (var archive = CbzArchive.Open(File.OpenRead(path)))
        {
            Assert.Equal(2, archive.Pages.Count);
            var ex = Assert.Throws<ArchiveException>(() => archive.ReadPage(0));
            Assert.Equal(ArchiveError.UnsupportedCompression, ex.Error);
            Assert.Contains(method.ToString(), ex.Message);
        }

        using (var sc = ArchiveFactory.OpenArchive(File.OpenRead(path)))
        {
            var entry = sc.Entries.Single(e => e.Key == "1.jpg");
            using var s = entry.OpenEntryStream();
            var ms = new MemoryStream();
            s.CopyTo(ms);
            Assert.Equal(Fixtures.PageBytes("1.jpg", 3000), ms.ToArray());
        }

        using var provider = new DesktopCbzProvider();
        provider.Open(path, async: false);
        Assert.Equal(Fixtures.PageBytes("1.jpg", 3000), provider.GetByteImage(0));
        output.WriteLine($"{compression} (zip method {method}): ZipArchive -> UnsupportedCompression; SharpCompress and desktop 7-Zip read it.");
    }

    [Fact]
    public void Timing_list_and_read_all_pages_ZipArchive_vs_SharpCompress()
    {
        using var dir = new TempDir();
        var rng = new Random(3);
        var pages = Enumerable.Range(1, 200).Select(i =>
        {
            var data = new byte[300_000];
            rng.NextBytes(data.AsSpan(0, 150_000)); // half random, half compressible, like a JPEG-ish mix
            return ($"{i:000}.jpg", data);
        }).ToList();
        var path = Fixtures.CreateCbz(dir.File("timing.cbz"), pages, CompressionLevel.Optimal);
        long size = new FileInfo(path).Length;

        // Warm both code paths once.
        RunZipArchive(path);
        RunSharpCompress(path);

        var zipTimes = new List<double>();
        var scTimes = new List<double>();
        for (int i = 0; i < 5; i++)
        {
            zipTimes.Add(RunZipArchive(path));
            scTimes.Add(RunSharpCompress(path));
        }
        zipTimes.Sort();
        scTimes.Sort();
        output.WriteLine($"Fixture: 200 pages x 300 KB, {size / 1024 / 1024.0:F1} MB on disk, deflate. Median of 5 (Windows host, Debug build):");
        output.WriteLine($"ZipArchive open+list+read all: {zipTimes[2]:F1} ms (min {zipTimes[0]:F1}, max {zipTimes[4]:F1})");
        output.WriteLine($"SharpCompress open+list+read all: {scTimes[2]:F1} ms (min {scTimes[0]:F1}, max {scTimes[4]:F1})");
    }

    private static double RunZipArchive(string path)
    {
        var sw = Stopwatch.StartNew();
        using var archive = CbzArchive.Open(File.OpenRead(path));
        long total = 0;
        for (int i = 0; i < archive.Pages.Count; i++)
            total += archive.ReadPage(i).Length;
        Assert.Equal(200L * 300_000, total);
        return sw.Elapsed.TotalMilliseconds;
    }

    private static double RunSharpCompress(string path)
    {
        var sw = Stopwatch.StartNew();
        using var archive = ArchiveFactory.OpenArchive(File.OpenRead(path));
        long total = 0;
        foreach (var entry in archive.Entries.Where(e => !e.IsDirectory).ToList())
        {
            using var s = entry.OpenEntryStream();
            var ms = new MemoryStream();
            s.CopyTo(ms);
            total += ms.Length;
        }
        Assert.Equal(200L * 300_000, total);
        return sw.Elapsed.TotalMilliseconds;
    }
}
