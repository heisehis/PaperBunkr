using System.IO;
using System.IO.Compression;
using System.Text;

namespace Paperbunkr.App.Tests;

internal static class EpubFixture
{
    public static string Create(string path, string title = "Test Novel", string author = "Ada Author", string? seriesName = null, bool firstChapterEmpty = false, bool firstChapterCoverImageOnly = false, bool withParts = false, string? extraMetadataXml = null, bool packedChapter2 = false, string? printPageList = null)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);

        var mimetype = zip.CreateEntry("mimetype", CompressionLevel.NoCompression);
        using (var s = mimetype.Open())
        using (var w = new StreamWriter(s, new UTF8Encoding(false)))
        {
            w.Write("application/epub+zip");
        }

        WriteEntry(zip, "META-INF/container.xml", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
              <rootfiles>
                <rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/>
              </rootfiles>
            </container>
            """);

        string seriesMeta = seriesName is null ? string.Empty : $"""
                <meta name="calibre:series" content="{seriesName}"/>

            """;

        string coverManifestItem = firstChapterCoverImageOnly
            ? "    <item id=\"cover\" href=\"cover.jpg\" media-type=\"image/jpeg\"/>\n"
            : string.Empty;

        string chap3ManifestItem = withParts ? "    <item id=\"chap3\" href=\"chap3.xhtml\" media-type=\"application/xhtml+xml\"/>\n" : string.Empty;
        string chap3SpineItem = withParts ? "    <itemref idref=\"chap3\"/>\n" : string.Empty;

        WriteEntry(zip, "OEBPS/content.opf", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <package xmlns="http://www.idpf.org/2007/opf" version="3.0" unique-identifier="bookid">
              <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
                <dc:identifier id="bookid">urn:uuid:00000000-0000-0000-0000-000000000001</dc:identifier>
                <dc:title>{title}</dc:title>
                <dc:creator>{author}</dc:creator>
                <dc:language>en</dc:language>
            {seriesMeta}{extraMetadataXml}  </metadata>
              <manifest>
                <item id="nav" href="nav.xhtml" media-type="application/xhtml+xml" properties="nav"/>
                <item id="chap1" href="chap1.xhtml" media-type="application/xhtml+xml"/>
                <item id="chap2" href="chap2.xhtml" media-type="application/xhtml+xml"/>
            {chap3ManifestItem}{coverManifestItem}  </manifest>
              <spine>
                <itemref idref="chap1"/>
                <itemref idref="chap2"/>
            {chap3SpineItem}  </spine>
            </package>
            """);

        string chap2NavItems = packedChapter2
            ? "      <li><a href=\"chap2.xhtml#c2a\">The End</a></li>\n      <li><a href=\"chap2.xhtml#c2b\">Epilogue</a></li>"
            : "      <li><a href=\"chap2.xhtml\">The End</a></li>";
        string navPageList = printPageList == "nav"
            ? "  <nav epub:type=\"page-list\" hidden=\"\"><ol><li><a href=\"chap1.xhtml\">1</a></li><li><a href=\"chap2.xhtml#pg2\">2</a></li></ol></nav>"
            : string.Empty;

        WriteEntry(zip, "OEBPS/nav.xhtml", withParts ? """
            <?xml version="1.0" encoding="UTF-8"?>
            <html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops">
            <head><title>Table of Contents</title></head>
            <body>
              <nav epub:type="toc">
                <ol>
                  <li><a href="chap1.xhtml">The Beginning</a></li>
                  <li><span>Part One</span>
                    <ol>
                      <li><a href="chap2.xhtml">The End</a></li>
                      <li><a href="chap3.xhtml">The Real End</a></li>
                    </ol>
                  </li>
                </ol>
              </nav>
            </body>
            </html>
            """ : $$"""
            <?xml version="1.0" encoding="UTF-8"?>
            <html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops">
            <head><title>Table of Contents</title></head>
            <body>
              <nav epub:type="toc">
                <ol>
                  <li><a href="chap1.xhtml">The Beginning</a></li>
            {{chap2NavItems}}
                </ol>
              </nav>
            {{navPageList}}
            </body>
            </html>
            """);

        WriteEntry(zip, "OEBPS/chap1.xhtml", firstChapterEmpty || firstChapterCoverImageOnly
            ? """
            <?xml version="1.0" encoding="UTF-8"?>
            <html xmlns="http://www.w3.org/1999/xhtml">
            <head><title>Cover</title></head>
            <body>
              <img src="cover.jpg" alt="Cover" />
            </body>
            </html>
            """
            : """
            <?xml version="1.0" encoding="UTF-8"?>
            <html xmlns="http://www.w3.org/1999/xhtml">
            <head><title>The Beginning</title></head>
            <body>
              <h1>The Beginning</h1>
              <p>It was a <b>dark</b> and stormy night.</p>
              <p>She walked <i>slowly</i> into the fog.</p>
            </body>
            </html>
            """);

        WriteEntry(zip, "OEBPS/chap2.xhtml", packedChapter2 ? """
            <?xml version="1.0" encoding="UTF-8"?>
            <html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops">
            <head><title>The End</title></head>
            <body>
              <h1 id="c2a">The End</h1>
              <p>And so it ended, quietly.</p>
              <span epub:type="pagebreak" id="pg2" title="2"></span>
              <h1 id="c2b">Epilogue</h1>
              <p>Years later, someone remembered.</p>
            </body>
            </html>
            """ : """
            <?xml version="1.0" encoding="UTF-8"?>
            <html xmlns="http://www.w3.org/1999/xhtml">
            <head><title>The End</title></head>
            <body>
              <h1>The End</h1>
              <p>And so it ended, quietly.</p>
            </body>
            </html>
            """);

        if (printPageList == "ncx")
        {
            WriteEntry(zip, "OEBPS/toc.ncx", """
                <?xml version="1.0" encoding="UTF-8"?>
                <ncx xmlns="http://www.daisy.org/z3986/2005/ncx/" version="2005-1">
                  <navMap><navPoint id="n1"><navLabel><text>The Beginning</text></navLabel><content src="chap1.xhtml"/></navPoint></navMap>
                  <pageList>
                    <pageTarget id="p1" type="normal" value="1"><navLabel><text>1</text></navLabel><content src="chap1.xhtml"/></pageTarget>
                    <pageTarget id="p2" type="normal" value="2"><navLabel><text>2</text></navLabel><content src="chap2.xhtml#pg2"/></pageTarget>
                  </pageList>
                </ncx>
                """);
        }

        if (withParts)
        {
            WriteEntry(zip, "OEBPS/chap3.xhtml", """
                <?xml version="1.0" encoding="UTF-8"?>
                <html xmlns="http://www.w3.org/1999/xhtml">
                <head><title>The Real End</title></head>
                <body>
                  <h1>The Real End</h1>
                  <p>No, really, it ended here.</p>
                </body>
                </html>
                """);
        }

        if (firstChapterCoverImageOnly)
        {
            byte[] jpegBytes = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 };
            var coverEntry = zip.CreateEntry("OEBPS/cover.jpg", CompressionLevel.Fastest);
            using var coverStream = coverEntry.Open();
            coverStream.Write(jpegBytes, 0, jpegBytes.Length);
        }

        return path;
    }

    private static void WriteEntry(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Fastest);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }
}
