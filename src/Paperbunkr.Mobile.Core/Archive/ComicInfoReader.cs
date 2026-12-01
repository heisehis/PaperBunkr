using System.Xml;

namespace Paperbunkr.Mobile.Core.Archive;

public enum MangaYesNo
{
    Unknown = -1,
    No,
    Yes,
    YesAndRightToLeft,
}

public sealed record ComicInfoData(MangaYesNo Manga, string Series, string Number, string Title)
{
    public static readonly ComicInfoData Empty = new(MangaYesNo.Unknown, string.Empty, string.Empty, string.Empty);
}

public static class ComicInfoReader
{
    public const string FileName = "ComicInfo.xml";

    private static readonly HashSet<string> IntFields = new(StringComparer.Ordinal)
    {
        "Count", "Volume", "AlternateCount", "Year", "Month", "Day", "PageCount", "PreferredFrontCover",
    };

    private static readonly HashSet<string> StringFields = new(StringComparer.Ordinal)
    {
        "Title", "Series", "Number", "AlternateSeries", "AlternateNumber", "StoryArc", "SeriesGroup", "Summary", "Notes",
        "Review", "Writer", "Penciller", "Inker", "Colorist", "Letterer", "CoverArtist", "Editor", "Translator", "Publisher",
        "Imprint", "Genre", "Web", "LanguageISO", "Format", "AgeRating", "Characters", "Teams", "MainCharacterOrTeam",
        "Locations", "ScanInformation", "Tags",
    };

    private static readonly string[] YesNoNames = { "Unknown", "No", "Yes" };

    public static ComicInfoData? Read(byte[] xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        using var stream = new MemoryStream(xml, writable: false);
        return Read(stream);
    }

    public static ComicInfoData? Read(Stream xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        try
        {
            return ReadCore(xml);
        }
        catch (Exception ex) when (ex is XmlException or FormatException or OverflowException or InvalidOperationException)
        {
            return null;
        }
    }

    private static ComicInfoData? ReadCore(Stream xml)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = 1_000_000,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        using var reader = XmlReader.Create(xml, settings);
        reader.MoveToContent();
        if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "ComicInfo" || reader.NamespaceURI.Length != 0)
            return null;

        var manga = MangaYesNo.Unknown;
        string series = string.Empty, number = string.Empty, title = string.Empty;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (reader.IsEmptyElement)
            return ComicInfoData.Empty;

        reader.ReadStartElement();
        while (true)
        {
            reader.MoveToContent();
            if (reader.NodeType == XmlNodeType.EndElement || reader.EOF)
                break;
            if (reader.NodeType != XmlNodeType.Element)
            {
                reader.Read();
                continue;
            }

            string name = reader.LocalName;
            bool known = reader.NamespaceURI.Length == 0
                && (IntFields.Contains(name) || StringFields.Contains(name) || name is "Manga" or "BlackAndWhite" or "CommunityRating");
            if (!known || !seen.Add(name))
            {
                reader.Skip();
                continue;
            }

            string text = reader.ReadElementContentAsString();
            switch (name)
            {
                case "Manga":
                    manga = text switch
                    {
                        "Unknown" => MangaYesNo.Unknown,
                        "No" => MangaYesNo.No,
                        "Yes" => MangaYesNo.Yes,
                        "YesAndRightToLeft" => MangaYesNo.YesAndRightToLeft,
                        _ => throw new FormatException($"Unknown Manga value '{text}'."),
                    };
                    break;
                case "BlackAndWhite":
                    if (Array.IndexOf(YesNoNames, text) < 0)
                        throw new FormatException($"Unknown BlackAndWhite value '{text}'.");
                    break;
                case "CommunityRating":
                    XmlConvert.ToSingle(text);
                    break;
                case "Series":
                    series = text;
                    break;
                case "Number":
                    number = text;
                    break;
                case "Title":
                    title = text;
                    break;
                default:
                    if (IntFields.Contains(name))
                        XmlConvert.ToInt32(text);
                    break;
            }
        }
        return new ComicInfoData(manga, series, number, title);
    }
}
