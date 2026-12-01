using System.Xml;

namespace Paperbunkr.Mobile.Core.Archive;

/// <summary>CE's <c>MangaYesNo</c> (_reference/ComicRackCE/ComicRack.Engine/MangaYesNo.cs), same names and values.</summary>
public enum MangaYesNo
{
    Unknown = -1,
    No,
    Yes,
    YesAndRightToLeft,
}

/// <summary>The part of ComicInfo.xml this milestone uses: <see cref="Manga"/> for direction, the rest for labels.
/// Strings default to empty like CE's <c>ComicInfo</c> fields.</summary>
public sealed record ComicInfoData(MangaYesNo Manga, string Series, string Number, string Title)
{
    public static readonly ComicInfoData Empty = new(MangaYesNo.Unknown, string.Empty, string.Empty, string.Empty);
}

/// <summary>
/// Reads ComicInfo.xml with the same accept/reject outcome as CE's <c>XmlSerializer</c>-based
/// <c>ComicInfo.Deserialize</c> (ComicRack.Engine/ComicInfo.cs; any exception returns null), without reflection-based
/// serialization (trim-safe). What that means in practice:
/// <list type="bullet">
/// <item>The root must be <c>&lt;ComicInfo&gt;</c> in no namespace; otherwise the whole file is ignored.</item>
/// <item>Any typed field that fails to parse (an int that isn't an int, a <c>Manga</c>/<c>BlackAndWhite</c> value that isn't
/// exactly one of the enum names, a non-float <c>CommunityRating</c>) makes CE throw, so the whole ComicInfo is ignored,
/// labels included. Ints and floats use <see cref="XmlConvert"/>, which trims whitespace; enum names are matched exactly.</item>
/// <item>A known field that contains child elements throws too. Repeats of a field after the first are ignored.</item>
/// </list>
/// Known gap, logged in the evidence: the <c>&lt;Pages&gt;</c> array's typed attributes are not validated, so a ComicInfo whose
/// only problem is a malformed <c>&lt;Page&gt;</c> attribute is read here but ignored by the desktop.
/// MetronInfo.xml (CE's second, lower-priority provider) is not read: CE maps no Manga value from it, so it can't affect
/// direction; only labels would differ.
/// </summary>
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
            DtdProcessing = DtdProcessing.Parse, // XmlSerializer's XmlTextReader parses an internal DTD; keep entities bounded.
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
