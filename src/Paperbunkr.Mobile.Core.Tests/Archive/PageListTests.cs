using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Archive;

public class PageListTests
{
    private static IReadOnlyList<string> Order(params string[] names) =>
        PageList.Build(names.Select((n, i) => new ArchiveEntryInfo(i, n, 1000))).Select(p => p.Name).ToList();

    [Fact]
    public void Numbers_sort_numerically_not_lexically()
    {
        Assert.Equal(new[] { "1.jpg", "2.jpg", "10.jpg" }, Order("10.jpg", "2.jpg", "1.jpg"));
    }

    [Fact]
    public void Zero_padded_and_unpadded_numbers_interleave_by_value()
    {
        Assert.Equal(new[] { "001.jpg", "002.jpg", "010.jpg", "100.jpg" }, Order("100.jpg", "010.jpg", "002.jpg", "001.jpg"));
    }

    [Fact]
    public void Case_is_ignored_and_numbers_still_compare_by_value()
    {
        Assert.Equal(new[] { "Page2.JPG", "page10.jpg" }, Order("page10.jpg", "Page2.JPG"));
    }

    [Fact]
    public void Nested_folders_sort_by_folder_first()
    {
        var order = Order(@"Chapter 10\001.jpg", @"Chapter 2\002.jpg", @"Chapter 2\001.jpg", @"Chapter 1\005.jpg");
        Assert.Equal(new[] { @"Chapter 1\005.jpg", @"Chapter 2\001.jpg", @"Chapter 2\002.jpg", @"Chapter 10\001.jpg" }, order);
    }

    [Fact]
    public void Mac_metadata_folders_are_skipped()
    {
        var order = Order(@"__MACOSX\._001.jpg", @"comic\.DS_Store\thumb.png", "001.jpg", @"comic\__MACOSX\002.jpg");
        Assert.Equal(new[] { "001.jpg" }, order);
    }

    [Fact]
    public void Ignore_check_is_case_sensitive_like_CE()
    {
        // ComicProvider.IsImageThumbnailFolder uses string.Contains (ordinal): "__macosx\" is not ignored.
        Assert.Equal(new[] { @"__macosx\001.jpg" }, Order(@"__macosx\001.jpg"));
    }

    [Fact]
    public void Non_image_entries_are_skipped()
    {
        var order = Order("ComicInfo.xml", "readme.txt", "001.jpg", "cover", "folder", "002.png", "notes.jpg.txt");
        Assert.Equal(new[] { "001.jpg", "002.png" }, order);
    }

    [Theory]
    [InlineData("a.JPG")] [InlineData("a.Jpeg")] [InlineData("a.JIF")] [InlineData("a.jiff")] [InlineData("a.GIF")]
    [InlineData("a.PNG")] [InlineData("a.TIF")] [InlineData("a.tiff")] [InlineData("a.BMP")] [InlineData("a.DjVu")]
    [InlineData("a.WEBP")] [InlineData("a.HEIC")] [InlineData("a.heif")] [InlineData("a.AVIF")] [InlineData("a.JP2")]
    [InlineData("a.j2k")] [InlineData("a.JXL")]
    public void Every_CE_extension_is_kept_in_any_case(string name)
    {
        Assert.True(PageList.IsSupportedImage(name));
    }

    [Theory]
    [InlineData("a.jpg.")] [InlineData("a.jpgx")] [InlineData("a.xml")] [InlineData("jpg")] [InlineData("a.jp g")]
    [InlineData("a.jpg\u0001")] [InlineData("")]
    public void Other_names_are_dropped(string name)
    {
        Assert.False(PageList.IsSupportedImage(name));
    }

    [Fact]
    public void Page_entries_keep_their_archive_ordinal()
    {
        var pages = PageList.Build(new[] { new ArchiveEntryInfo(0, "b.jpg", 5), new ArchiveEntryInfo(1, "x.xml", 1), new ArchiveEntryInfo(2, "a.jpg", 7) });
        Assert.Equal(new[] { (2, "a.jpg", 7L), (0, "b.jpg", 5L) }, pages.Select(p => (p.EntryOrdinal, p.Name, p.Size)));
    }

    [Theory]
    [InlineData("a/b/c.jpg", @"a\b\c.jpg")]
    [InlineData(@"a\b.jpg", @"a\b.jpg")]
    [InlineData("folder/", "folder")]
    [InlineData("001.jpg", "001.jpg")]
    public void Entry_names_are_normalised_to_backslashes(string raw, string expected)
    {
        Assert.Equal(expected, PageList.NormalizeEntryName(raw));
    }
}
