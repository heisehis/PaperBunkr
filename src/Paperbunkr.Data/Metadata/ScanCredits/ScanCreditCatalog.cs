using System.Globalization;
using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Metadata.ScanCredits;

public sealed class ScanCreditCatalog
{
    private static readonly Regex SeparatorOrSymbol = new(@"[\s_\-|/,.&]+", RegexOptions.Compiled);

    private static readonly Regex NumericTokenRx = new(@"^(?:\d+(?:px)?|[a-z]*\d+\+|[a-z]\+|\d+(?:st|nd|rd|th))$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly HashSet<string> _ignoredTokens;

    public IReadOnlyList<string> Scanners { get; }

    private ScanCreditCatalog(IEnumerable<string> scanners, IEnumerable<string> ignored)
    {
        Scanners = scanners
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(s => s.Length)
            .ThenBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _ignoredTokens = ignored.SelectMany(Tokens).Select(t => t.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
    }

    public static ScanCreditCatalog Default => DefaultCatalog.Value;

    private static readonly Lazy<ScanCreditCatalog> DefaultCatalog = new(() => Create(null));

    public static ScanCreditCatalog Create(ScanCreditSettings? user) => new(
        BuiltInScanners.Concat(user?.Scanners ?? []),
        BuiltInIgnoredWords.Concat(MonthWords()).Concat(LanguageWords).Concat(user?.Ignored ?? []));

    public bool IsNoiseToken(string token)
    {
        if (token.Length == 0 || NumericTokenRx.IsMatch(token))
        {
            return true;
        }

        return _ignoredTokens.Contains(token.ToLowerInvariant());
    }

    public static IEnumerable<string> Tokens(string text) => SeparatorOrSymbol.Split(text).Where(t => t.Length > 0);

    private static IEnumerable<string> MonthWords()
    {
        var format = CultureInfo.InvariantCulture.DateTimeFormat;
        return format.MonthNames.Concat(format.AbbreviatedMonthNames).Where(m => m.Length > 0).Append("sept");
    }

    private static readonly string[] BuiltInScanners =
    [
        "A-Team", "Agent Orange-Superman", "AnEvilScan", "Antscan", "Archangel", "bakhos", "Bat Dinger", "Batgrrl-cr", "Bchry", "Blasty-dcp", "Brent-NW", "BTX",
        "C-3PO Scan", "cape1736", "CaptainMarvel", "Clickwheel", "ComicHost + A-Team", "comradejoe", "Crypt Preist", "Cypher", "DangerAngel", "DarthDMT", "Digimortal",
        "digital-Empire", "digital-Empire-CheGuevera-TheGroup", "digital-Perestroika-TheGroup", "digital-TheGroup", "Dragonz", "Empire-Lizzy", "Empire-Megan",
        "Empire-Perestroika-TheGroup", "Evilmage", "Extremest", "FBScan", "Filecatchers", "Guardian of Asgard", "hh-webrip", "HHshark", "Hydrocardiac", "Imbie", "Invisikid",
        "IsThisRealLife", "Jojo", "kabamarou", "KaiserSoze", "KFRONE HAMPTA", "KidShenlongScans", "KingofKingz", "KingPowers", "Lizard", "Mal32-Gambit-Twobyfour",
        "MinuteMen-Syl3ntBob", "mmdsx&TerminatedToons", "Nastynat", "Nile", "NSD", "Oroboros-Danger CPS", "Overkill", "PeteThePIPster", "PhaRO", "Pikmin", "Pir8s 4 Kids",
        "Pyramid", "raynor_ni", "Re-em", "Rip-Wash", "Scalliwags", "ScanDog", "shinter", "Spintriae", "StormDrake", "TAPSniper-Comicscans", "Team-RIP", "Team Mal-DREGS",
        "tenchi", "Teth Adam", "TheRedStar", "TokerTheKid", "Tripfag", "tsarrack", "WebRip-Empire", "webrip-Temujin", "webrip-TheGroup", "webrip - Empire",
        "webrip - TheUndisclosed", "WhobutDrew!!", "WildBlueZero", "Woodman-Mal32", "Youngstar", "YoungStr", "YZ1", "Zeg",
        "Zone-Empire", "Minutemen-Slayer", "Mephisto-Empire", "Kileko-Empire", "Son of Ultron-Empire", "Oracle-Empire", "GreenGiant-DCP", "DCP", "CPS", "TheGroup",
    ];

    private static readonly string[] BuiltInIgnoredWords =
    [
        "of", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "both", "only", "shot", "oneshot", "cover", "covers", "variant", "variants",
        "printing", "print", "px",
        "series", "limited", "annual", "anthology", "crossover", "complete", "event", "special", "preview", "prologue", "epilogue", "sketch", "reference", "review", "reviewed",
        "script", "graphic", "novel", "magazine", "manga", "flyer", "giant", "king", "size", "trade", "paper", "back", "tpb", "hardcover", "hard", "box", "set", "pack", "in",
        "annotation", "annotations", "c2c", "cover2cover", "year", "minus", "point",
        "digital", "webrip", "web", "comic", "scanlation", "fixed", "noads", "ads", "ad", "no", "black", "white", "and",
        "adults", "adult", "mature", "teen", "teens", "everyone", "kids", "early", "childhood", "rating", "pending", "nsfw", "sfw", "not", "safe", "for", "work", "up", "pg",
        "dc", "dcuo", "mdcu", "mgc", "fcdb", "image",
    ];

    private static readonly string[] LanguageWords =
    [
        "english", "en", "eng", "german", "de", "ger", "deu", "french", "fr", "fra", "fre", "spanish", "castilian", "es", "spa", "italian", "it", "ita", "portuguese", "pt", "por",
        "dutch", "nl", "dut", "nld", "polish", "pl", "pol", "russian", "ru", "rus", "japanese", "ja", "jp", "jpn", "korean", "ko", "kor", "chinese", "mandarin", "zh", "chi", "zho",
        "cn", "czech", "czeck", "cs", "cze", "ces", "greek", "el", "gre", "ell", "finnish", "fi", "fin", "croatian", "hr", "hrv", "hungarian", "hu", "hun", "turkish", "tr", "tur",
        "slovak", "sk", "slo", "belarusian", "be", "bel", "breton", "br", "bre", "simplified", "traditional", "hans",
    ];
}
