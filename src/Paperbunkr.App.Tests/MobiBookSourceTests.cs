using System;
using System.IO;
using System.Linq;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;

namespace Paperbunkr.App.Tests;

public class MobiBookSourceTests : IDisposable
{
    private readonly string _mobiPath;
    private readonly string _drmPath;
    private readonly string _huffmanPath;

    public MobiBookSourceTests()
    {
        _mobiPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_mobi_test_{Guid.NewGuid():N}.mobi");
        _drmPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_mobi_drm_test_{Guid.NewGuid():N}.mobi");
        _huffmanPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_mobi_huffman_test_{Guid.NewGuid():N}.mobi");
    }

    public void Dispose()
    {
        foreach (string path in new[] { _mobiPath, _drmPath, _huffmanPath })
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Metadata_ExtractsTitleAuthorAndCover_FromExth()
    {
        MobiFixture.Create(_mobiPath, title: "The Long Way Home", author: "Ada Author");

        using var source = new MobiBookSource(_mobiPath);

        Assert.Equal("The Long Way Home", source.Metadata.Title);
        Assert.Equal("Ada Author", source.Metadata.Author);
        Assert.NotNull(source.Metadata.CoverImageBytes);
        Assert.True(source.Metadata.CoverImageBytes!.Length > 0);
    }

    [Fact]
    public void MultiRecordText_DecompressesAndReassemblesAcrossRecordBoundary()
    {
        MobiFixture.Create(_mobiPath, compressed: true);

        using var source = new MobiBookSource(_mobiPath);

        string allText = string.Join(" ", source.Chapters.SelectMany(c => c.Paragraphs).Select(p => p.Text));
        Assert.Contains("It was a dark and stormy night.", allText);
        Assert.Contains("And so it ended, quietly.", allText);
    }

    [Fact]
    public void Chapters_SplitOnHeadingTags_WithTitlesFromHeadingText()
    {
        MobiFixture.Create(_mobiPath);

        using var source = new MobiBookSource(_mobiPath);

        Assert.Equal(2, source.Chapters.Count);
        Assert.Equal("The Beginning", source.Chapters[0].Title);
        Assert.Equal("The End", source.Chapters[1].Title);
        Assert.Contains(source.Chapters[1].Paragraphs, p => p.Text == "And so it ended, quietly.");
    }

    [Fact]
    public void Html_IsPopulated_WithTheChapterHeadingAndBodyMarkup()
    {
        MobiFixture.Create(_mobiPath);

        using var source = new MobiBookSource(_mobiPath);

        string html = source.Chapters[0].Html ?? string.Empty;
        Assert.Contains("<h1>The Beginning</h1>", html);
        Assert.Contains("It was a dark and stormy night.", html);
    }

    [Fact]
    public void UncompressedText_ReadsCorrectly_WhenCompressionTypeIsNone()
    {
        MobiFixture.Create(_mobiPath, compressed: false, htmlBody: "<html><body><h1>Only Chapter</h1><p>Plain uncompressed text.</p></body></html>");

        using var source = new MobiBookSource(_mobiPath);

        var chapter = Assert.Single(source.Chapters);
        Assert.Equal("Only Chapter", chapter.Title);
        Assert.Contains(chapter.Paragraphs, p => p.Text == "Plain uncompressed text.");
    }

    [Fact]
    public void DrmProtectedFile_RefusesCleanly_NotACrashOrGarbageText()
    {
        MobiFixture.CreateDrmProtected(_drmPath);

        var ex = Assert.Throws<NotSupportedException>(() => new MobiBookSource(_drmPath));
        Assert.Contains("DRM", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HuffmanCompressedFile_RefusesCleanly_NotACrashOrGarbageText()
    {
        MobiFixture.CreateHuffmanCompressed(_huffmanPath);

        var ex = Assert.Throws<NotSupportedException>(() => new MobiBookSource(_huffmanPath));
        Assert.Contains("compression", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly byte[] PngBytes = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };

    [Fact]
    public void InBodyRecindexImage_IsInlinedAsDataUri()
    {
        MobiFixture.Create(_mobiPath,
            htmlBody: "<html><body><h1>Plates</h1><p>See the map.</p><p><img align=\"baseline\" recindex=\"00002\" height=\"10\" /></p></body></html>",
            extraImages: new[] { PngBytes });

        using var source = new MobiBookSource(_mobiPath);

        string html = source.Chapters.Single().Html!;
        Assert.Contains("src=\"data:image/png;base64," + Convert.ToBase64String(PngBytes) + "\"", html);
        Assert.DoesNotContain("recindex", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("height=\"10\"", html);
    }

    [Fact]
    public void FirstRecindex_IsTheFirstImageRecord()
    {
        MobiFixture.Create(_mobiPath, htmlBody: "<html><body><p>Cover again <img recindex=1></p></body></html>");

        using var source = new MobiBookSource(_mobiPath);

        Assert.Contains("data:image/gif;base64,", source.Chapters.Single().Html!);
    }

    [Fact]
    public void ImageOnlyChapter_IsKept()
    {
        MobiFixture.Create(_mobiPath,
            htmlBody: "<html><body><h1>One</h1><p>Words.</p><mbp:pagebreak/><p><img recindex=\"00002\" /></p><mbp:pagebreak/><h1>Two</h1><p>More words.</p></body></html>",
            extraImages: new[] { PngBytes });

        using var source = new MobiBookSource(_mobiPath);

        Assert.Equal(3, source.Chapters.Count);
        Assert.Contains("data:image/png", source.Chapters[1].Html!);
    }

    [Fact]
    public void RecindexPastTheLastRecord_IsLeftAlone()
    {
        MobiFixture.Create(_mobiPath, htmlBody: "<html><body><p>Missing <img recindex=\"00009\" /></p></body></html>");

        using var source = new MobiBookSource(_mobiPath);

        string html = source.Chapters.Single().Html!;
        Assert.Contains("recindex=\"00009\"", html);
        Assert.DoesNotContain("data:image", html);
    }
}
