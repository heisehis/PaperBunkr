using System.Text;
using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Archive;

public class ArchiveComicInfoReaderTests
{
    private static ComicInfoData? Read(string xml) => ComicInfoReader.Read(Encoding.UTF8.GetBytes(xml));

    [Theory]
    [InlineData("Unknown", MangaYesNo.Unknown)]
    [InlineData("No", MangaYesNo.No)]
    [InlineData("Yes", MangaYesNo.Yes)]
    [InlineData("YesAndRightToLeft", MangaYesNo.YesAndRightToLeft)]
    public void Reads_each_Manga_value(string value, MangaYesNo expected)
    {
        Assert.Equal(expected, Read($"<ComicInfo><Manga>{value}</Manga></ComicInfo>")!.Manga);
    }

    [Fact]
    public void Missing_Manga_is_Unknown_and_strings_default_to_empty()
    {
        Assert.Equal(ComicInfoData.Empty, Read("<ComicInfo><Writer>x</Writer></ComicInfo>"));
        Assert.Equal(ComicInfoData.Empty, Read("<ComicInfo/>"));
    }

    [Fact]
    public void Typical_file_with_xsi_namespaces_reads_labels()
    {
        var xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <ComicInfo xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
              <Title>The Beginning</Title>
              <Series>Berserk</Series>
              <Number>1</Number>
              <Year>1990</Year>
              <PageCount>3</PageCount>
              <Manga>YesAndRightToLeft</Manga>
              <Pages><Page Image="0" Type="FrontCover" /></Pages>
            </ComicInfo>
            """;
        Assert.Equal(new ComicInfoData(MangaYesNo.YesAndRightToLeft, "Berserk", "1", "The Beginning"), Read(xml));
    }

    [Theory]
    [InlineData("<ComicInfo><Manga>yes</Manga></ComicInfo>")]            // enum names are case-sensitive
    [InlineData("<ComicInfo><Manga>2</Manga></ComicInfo>")]              // numbers aren't enum names
    [InlineData("<ComicInfo><Manga> Yes </Manga></ComicInfo>")]          // no trimming for enums
    [InlineData("<ComicInfo><Series>X</Series><Year>abc</Year></ComicInfo>")]
    [InlineData("<ComicInfo><Year></Year></ComicInfo>")]
    [InlineData("<ComicInfo><BlackAndWhite>maybe</BlackAndWhite></ComicInfo>")]
    [InlineData("<ComicInfo><CommunityRating>great</CommunityRating></ComicInfo>")]
    [InlineData("<ComicInfo><Summary><b>bold</b></Summary></ComicInfo>")]
    [InlineData("<comicinfo><Manga>Yes</Manga></comicinfo>")]
    [InlineData("<ComicInfo xmlns=\"urn:other\"><Manga>Yes</Manga></ComicInfo>")]
    [InlineData("not xml")]
    [InlineData("")]
    public void Files_CE_rejects_give_null(string xml)
    {
        Assert.Null(Read(xml));
    }

    [Fact]
    public void Ints_tolerate_surrounding_whitespace_like_XmlConvert()
    {
        Assert.NotNull(Read("<ComicInfo><Year> 1990 </Year></ComicInfo>"));
    }

    [Fact]
    public void First_occurrence_of_a_field_wins()
    {
        Assert.Equal("A", Read("<ComicInfo><Series>A</Series><Series>B</Series></ComicInfo>")!.Series);
    }
}
