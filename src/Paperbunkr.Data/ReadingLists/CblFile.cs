using System.Xml;
using System.Xml.Linq;

namespace Paperbunkr.Data.ReadingLists;

public enum CblFileKind
{
    Invalid,

    ReadingList,

    SmartList,
}

public static class CblFile
{
    public static CblFileKind Detect(string path)
    {
        try
        {
            return Detect(XDocument.Load(path));
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException)
        {
            return CblFileKind.Invalid;
        }
    }

    public static CblFileKind Detect(XDocument document)
    {
        XElement? root = document.Root;
        if (root is null || root.Name.LocalName != "ReadingList")
        {
            return CblFileKind.Invalid;
        }

        bool hasBooks = root.Element("Books")?.Elements("Book").Any() == true;
        bool hasMatchers = root.Element("Matchers")?.Elements("ComicBookMatcher").Any() == true;
        return hasMatchers && !hasBooks ? CblFileKind.SmartList : CblFileKind.ReadingList;
    }
}
