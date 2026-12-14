using System.Text.RegularExpressions;

namespace Paperbunkr.Data.ComicVine.Scraping;

public enum ComicFormatKind
{
    Regular,
    Annual,
    TradePaperback,
    Hardcover,
    Omnibus,
    OneShot,
    GraphicNovel,
    Special,
    FreeComicBookDay,
}

public static class ComicFormatHints
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant;

    private static readonly (ComicFormatKind Kind, Regex Pattern)[] Patterns =
    {
        (ComicFormatKind.FreeComicBookDay, new Regex(@"\b(fcbd|free[ _.-]*comic[ _.-]*book[ _.-]*day)\b", Options)),
        (ComicFormatKind.Annual, new Regex(@"\bannual\b", Options)),
        (ComicFormatKind.Omnibus, new Regex(@"\bomnibus\b", Options)),
        (ComicFormatKind.TradePaperback, new Regex(@"\b(tpb|trade[ _.-]*paper[ _.-]*back)\b", Options)),
        (ComicFormatKind.Hardcover, new Regex(@"\b(hc|hard[ _.-]*cover|deluxe[ _.-]*edition)\b", Options)),
        (ComicFormatKind.GraphicNovel, new Regex(@"\b(o?gn|graphic[ _.-]*novel)\b", Options)),
        (ComicFormatKind.OneShot, new Regex(@"\bone[ _.-]*shot\b", Options)),
        (ComicFormatKind.Special, new Regex(@"\bspecial\b", Options)),
    };

    private static readonly Regex Bracketed = new(@"[\(\[\{][^\)\]\}]*[\)\]\}]", Options);
    private static readonly Regex YearGroup = new(@"\((?<year>(19|20)\d{2})(-|\s*-\s*(19|20)?\d{0,2})?\)", Options);
    private static readonly Regex IssueTail = new(@"\s*#\s*[\w.]+\s*$", Options);
    private static readonly Regex Spaces = new(@"\s{2,}", Options);

    public static ComicFormatKind Detect(string? format, string? filePath)
    {
        var fromField = FromText(format);
        if (fromField != ComicFormatKind.Regular || !string.IsNullOrWhiteSpace(format) && IsRegularWord(format))
        {
            return fromField;
        }

        if (string.IsNullOrWhiteSpace(filePath))
        {
            return ComicFormatKind.Regular;
        }

        var fromFile = FromText(Path.GetFileNameWithoutExtension(filePath));
        if (fromFile != ComicFormatKind.Regular)
        {
            return fromFile;
        }

        return FromText(Path.GetFileName(Path.GetDirectoryName(filePath)));
    }

    public static ComicFormatKind FromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return ComicFormatKind.Regular;
        }

        string normalized = text.Replace('_', ' ');
        foreach (var (kind, pattern) in Patterns)
        {
            if (pattern.IsMatch(normalized))
            {
                return kind;
            }
        }

        return ComicFormatKind.Regular;
    }

    public static double Agreement(ComicFormatKind book, string? candidateName)
    {
        var candidate = FromText(candidateName);
        if (book == candidate)
        {
            return book == ComicFormatKind.Regular ? 0 : 15;
        }

        if (book == ComicFormatKind.Regular)
        {
            return -15;
        }

        return book is ComicFormatKind.TradePaperback or ComicFormatKind.Hardcover or ComicFormatKind.Omnibus or ComicFormatKind.GraphicNovel
            && candidate == ComicFormatKind.Regular
            ? -5
            : -15;
    }

    public static ScoreReason? AgreementReason(ComicFormatKind book, string? candidateName)
    {
        double points = Agreement(book, candidateName);
        if (points == 0)
        {
            return null;
        }

        var candidate = FromText(candidateName);
        string text = points > 0
            ? $"Same format ({PlainName(book)})"
            : points == -5
                ? "Single-issue run for a collected edition"
                : $"Different format: {PlainName(candidate)} vs this book's {PlainName(book)}";
        return new ScoreReason(ScoreReasonKind.Format, points, text);
    }

    public static string PlainName(ComicFormatKind kind) => kind switch
    {
        ComicFormatKind.Regular => "single issues",
        ComicFormatKind.Annual => "annual",
        ComicFormatKind.TradePaperback => "trade paperback",
        ComicFormatKind.Hardcover => "hardcover",
        ComicFormatKind.Omnibus => "omnibus",
        ComicFormatKind.OneShot => "one-shot",
        ComicFormatKind.GraphicNovel => "graphic novel",
        ComicFormatKind.Special => "special",
        ComicFormatKind.FreeComicBookDay => "Free Comic Book Day",
        _ => kind.ToString(),
    };

    public static string CleanQuery(string seriesName)
    {
        string cleaned = seriesName.Replace('_', ' ');
        cleaned = Bracketed.Replace(cleaned, " ");
        cleaned = IssueTail.Replace(cleaned, string.Empty);
        cleaned = Spaces.Replace(cleaned, " ").Trim();
        return cleaned.Length == 0 ? seriesName.Trim() : cleaned;
    }

    public static int? YearHint(string? seriesName, string? filePath)
    {
        foreach (var text in new[] { seriesName, string.IsNullOrEmpty(filePath) ? null : Path.GetFileNameWithoutExtension(filePath) })
        {
            if (text is not null && YearGroup.Match(text) is { Success: true } m && int.TryParse(m.Groups["year"].Value, out int year))
            {
                return year;
            }
        }

        return null;
    }

    private static readonly Regex AfterHash = new(@"#\s*(?<designation>[^#]+)$", Options);
    private static readonly Regex TrailingYear = new(@"\s*\b(19|20)\d{2}\b\s*$", Options);
    private static readonly Regex NumberLike = new(@"^[\d.,/½-]+[a-z]?$", Options);

    public static string? IssueDesignation(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        string name = Path.GetFileNameWithoutExtension(filePath).Replace('_', ' ');
        var m = AfterHash.Match(name);
        if (!m.Success)
        {
            return null;
        }

        string designation = Bracketed.Replace(m.Groups["designation"].Value, " ");
        designation = TrailingYear.Replace(Spaces.Replace(designation, " ").Trim(), string.Empty).Trim();
        return designation.Length < 2 || NumberLike.IsMatch(designation) ? null : designation;
    }

    private static readonly Regex TrailingIssueNumber = new(@"\s+(no\.?\s*)?\d+(\.\d+)?[a-z]?\s*$", Options);

    public static string? FileTitle(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        string name = Path.GetFileNameWithoutExtension(filePath).Replace('_', ' ');
        int hash = name.IndexOf('#');
        if (hash >= 0)
        {
            name = name[..hash];
        }

        name = Bracketed.Replace(name, " ");
        name = Spaces.Replace(name, " ").Trim(' ', '-', '–', ':');
        name = TrailingIssueNumber.Replace(name, string.Empty).Trim(' ', '-', '–', ':');
        return name.Length < 2 ? null : name;
    }

    public static bool SameTitle(string a, string b) =>
        Metadata.TitleNormalizer.NamesMatch(StripYearSuffix(CleanQuery(a)), StripYearSuffix(CleanQuery(b)));

    public static string SearchName(string seriesName, string? filePath)
    {
        string? fileTitle = FileTitle(filePath);
        if (fileTitle is null)
        {
            return seriesName;
        }

        string series = Metadata.TitleNormalizer.StripDown(StripYearSuffix(CleanQuery(seriesName)).ToLowerInvariant());
        string file = Metadata.TitleNormalizer.StripDown(StripYearSuffix(fileTitle).ToLowerInvariant());
        return series.Length > 0 && file.Length > series.Length && file.StartsWith(series, StringComparison.Ordinal) ? fileTitle : seriesName;
    }

    private static readonly Regex YearSuffix = new(@"\s*\(\s*(19|20)\d{2}\s*-?\s*\)\s*$", Options);

    private static string StripYearSuffix(string name) => YearSuffix.Replace(name, string.Empty).Trim();

    private static bool IsRegularWord(string format) =>
        format.Trim().ToLowerInvariant() is "series" or "ongoing" or "regular" or "comic" or "issue" or "limited series" or "mini-series" or "maxi-series";
}
