using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Naming;

public delegate string? TokenFieldResolver(Issue issue, string args, TemplateContext? context);

public sealed record SeriesAggregate(
    int? StartYear,
    int? StartMonth,
    int? EndYear,
    int? EndMonth,
    string? FirstIssueNumber,
    string? LastIssueNumber,
    Issue? LastBook = null,
    IReadOnlyList<Issue>? Books = null);

public sealed class TemplateContext
{
    private int? _counterValue;

    public SeriesAggregate? Aggregate { get; set; }

    public IReadOnlyList<Issue>? SeriesBooks { get; set; }

    public IReadOnlyDictionary<int, string>? MonthNames { get; init; }

    public IReadOnlyDictionary<string, string>? EmptyData { get; init; }

    public List<string> EmptyTokens { get; } = new();

    public IReadOnlyDictionary<string, string?>? Extra { get; init; }

    public bool PadDecimals { get; init; } = true;

    public string AdvanceCounter(int start, int increment, int pad)
    {
        _counterValue = _counterValue is null ? start : _counterValue.Value + increment;
        return pad > 0
            ? _counterValue.Value.ToString(CultureInfo.InvariantCulture).PadLeft(pad, '0')
            : _counterValue.Value.ToString(CultureInfo.InvariantCulture);
    }
}

public static class FieldResolvers
{
    public static readonly IReadOnlyDictionary<int, string> DefaultMonthNames = new Dictionary<int, string>
    {
        [1] = "January", [2] = "February", [3] = "March", [4] = "April", [5] = "May", [6] = "June",
        [7] = "July", [8] = "August", [9] = "September", [10] = "October", [11] = "November", [12] = "December",
        [13] = "Spring", [14] = "Summer", [15] = "Fall", [16] = "Winter",
    };

    private static readonly Regex FirstLetterRegex = new(
        @"^(?:(?:the|a|an|de|het|een|die|der|das|des|dem|der|ein|eines|einer|einen|la|le|l'|les|un|une|el|las|los|las|un|una|unos|unas|o|os|um|uma|uns|umas|en|et|il|lo|uno|gli)\s+)?(?<letter>.).+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static readonly IReadOnlyDictionary<string, TokenFieldResolver> ByName = Build();

    private static Dictionary<string, TokenFieldResolver> Build()
    {
        var map = new Dictionary<string, TokenFieldResolver>
        {
            ["series"] = (issue, _, _) => issue.Series?.Name,

            ["volumeyear"] = (_, _, context) => ExtraValue(context, "volumeyear"),
            ["filename"] = (_, _, context) => ExtraValue(context, "filename"),
            ["number"] = (issue, args, context) => PadNumeric(issue.EffectiveNumber(), args, context, b => b.EffectiveNumber()),
            ["count"] = (issue, args, context) => PadNumeric(issue.EffectiveCount()?.ToString(CultureInfo.InvariantCulture), args, context, b => b.EffectiveCount()?.ToString(CultureInfo.InvariantCulture)),
            ["year"] = (issue, args, context) => PadNumeric(issue.EffectiveYear()?.ToString(CultureInfo.InvariantCulture), args, context, b => b.EffectiveYear()?.ToString(CultureInfo.InvariantCulture)),

            ["month"] = (issue, _, context) => MonthName(issue.Month, context),
            ["month#"] = (issue, args, context) => PadNumeric(issue.Month?.ToString(CultureInfo.InvariantCulture), args, context, b => b.Month?.ToString(CultureInfo.InvariantCulture)),

            ["Day"] = (issue, args, context) => PadNumeric(issue.Day?.ToString(CultureInfo.InvariantCulture), args, context, b => b.Day?.ToString(CultureInfo.InvariantCulture)),
            ["volume"] = (issue, _, _) => issue.EffectiveVolume(),
            ["title"] = (issue, _, _) => issue.EffectiveTitle(),
            ["format"] = (issue, _, _) => issue.EffectiveFormat(),
            ["publisher"] = (issue, _, _) => issue.Publisher,
            ["imprint"] = (issue, _, _) => issue.Imprint,
            ["ageRating"] = (issue, _, _) => issue.AgeRating,
            ["language"] = (issue, _, _) => issue.LanguageISO,
            ["writer"] = (issue, _, _) => issue.Writer,
            ["penciller"] = (issue, _, _) => issue.Penciller,
            ["inker"] = (issue, _, _) => issue.Inker,
            ["colorist"] = (issue, _, _) => issue.Colorist,
            ["letterer"] = (issue, _, _) => issue.Letterer,
            ["coverartist"] = (issue, _, _) => issue.CoverArtist,
            ["editor"] = (issue, _, _) => issue.Editor,
            ["characters"] = (issue, _, _) => issue.Characters,
            ["teams"] = (issue, _, _) => issue.Teams,
            ["locations"] = (issue, _, _) => issue.Locations,
            ["storyarc"] = (issue, _, _) => issue.StoryArc,
            ["seriesgroup"] = (issue, _, _) => issue.SeriesGroup,
            ["maincharacter"] = (issue, _, _) => issue.MainCharacterOrTeam,
            ["scaninfo"] = (issue, _, _) => issue.ScanInformation,
            ["altSeries"] = (issue, _, _) => issue.AlternateSeries,
            ["altNumber"] = (issue, _, _) => issue.AlternateNumber,
            ["altCount"] = (issue, args, context) => PadNumeric(issue.AlternateCount?.ToString(CultureInfo.InvariantCulture), args, context, b => b.AlternateCount?.ToString(CultureInfo.InvariantCulture)),
            ["Rating"] = (issue, _, _) => issue.Rating?.ToString("0.##", CultureInfo.InvariantCulture),
            ["CommunityRating"] = (issue, _, _) => issue.CommunityRating?.ToString("0.##", CultureInfo.InvariantCulture),
            ["manga"] = (issue, args, _) => YesNo(issue.Series?.ContentType == ContentType.Manga, args),
            ["seriesComplete"] = (issue, args, _) => YesNo(issue.Series?.IsComplete ?? false, args),
            ["genre"] = (issue, args, _) => JoinTags(issue, IssueTagField.Genre, args),
            ["tags"] = (issue, args, _) => JoinTags(issue, IssueTagField.Tags, args),

            ["ReleasedDate"] = (issue, args, _) => FormatDate(issue.ReleasedTime, args),
            ["AddedDate"] = (issue, args, _) => FormatDate(issue.AddedTime, args),

            ["startyear"] = (_, _, context) => context?.Aggregate?.StartYear?.ToString(CultureInfo.InvariantCulture),
            ["startmonth"] = (_, _, context) => MonthName(context?.Aggregate?.StartMonth, context),
            ["startmonth#"] = (_, args, context) => PadNumeric(context?.Aggregate?.StartMonth?.ToString(CultureInfo.InvariantCulture), args),
            ["EndYear"] = (_, _, context) => context?.Aggregate?.EndYear?.ToString(CultureInfo.InvariantCulture),
            ["EndMonth"] = (_, _, context) => MonthName(context?.Aggregate?.EndMonth, context),
            ["EndMonth#"] = (_, args, context) => PadNumeric(context?.Aggregate?.EndMonth?.ToString(CultureInfo.InvariantCulture), args),
            ["firstissuenumber"] = (_, args, context) => PadNumeric(context?.Aggregate?.FirstIssueNumber, args),
            ["lastissuenumber"] = (_, args, context) => PadNumeric(context?.Aggregate?.LastIssueNumber, args),

            ["first"] = (issue, args, context) =>
            {
                string innerField = ExtractParenSegments(args).FirstOrDefault() ?? string.Empty;
                if (!TryFindFieldResolver(innerField, out TokenFieldResolver? innerResolver))
                {
                    throw new NotSupportedException($"<first(...)>'s inner field '{innerField}' is not a supported naming template token.");
                }

                string? innerValue = innerResolver(issue, string.Empty, context);
                if (string.IsNullOrEmpty(innerValue))
                {
                    return null;
                }

                Match match = FirstLetterRegex.Match(innerValue);
                return match.Success ? match.Groups["letter"].Value.ToUpperInvariant() : null;
            },

            ["read"] = (issue, args, _) =>
            {
                List<string> segments = ExtractParenSegments(args);
                if (segments.Count != 3)
                {
                    return null;
                }

                int? percentage = ReadPercentage(issue);
                if (percentage is null || !int.TryParse(segments[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int threshold))
                {
                    return null;
                }

                bool matches = segments[1] switch
                {
                    "=" => percentage == threshold,
                    ">" => percentage > threshold,
                    "<" => percentage < threshold,
                    _ => false,
                };

                return matches ? segments[0] : null;
            },

            ["counter"] = (issue, args, context) =>
            {
                List<string> segments = ExtractParenSegments(args);
                if (context is null || segments.Count != 3
                    || !int.TryParse(segments[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int start)
                    || !int.TryParse(segments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int increment)
                    || (segments[2].Length > 0 && !int.TryParse(segments[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int _)))
                {
                    return null;
                }

                int pad = segments[2].Length > 0 ? int.Parse(segments[2], CultureInfo.InvariantCulture) : 0;
                return context.AdvanceCounter(start, increment, pad);
            },
        };

        return map;
    }

    private static string? ExtraValue(TemplateContext? context, string name) =>
        context?.Extra is { } extra && extra.TryGetValue(name, out string? value) ? value : null;

    private static string? MonthName(int? month, TemplateContext? context)
    {
        if (month is not int m)
        {
            return null;
        }

        IReadOnlyDictionary<int, string> names = context?.MonthNames ?? DefaultMonthNames;
        return names.TryGetValue(m, out string? name) ? name : null;
    }

    private static string? FormatDate(DateTime? value, string args)
    {
        if (value is not DateTime dt)
        {
            return null;
        }

        string? format = ExtractParenSegments(args).FirstOrDefault();
        return string.IsNullOrEmpty(format) ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : dt.ToString(format, CultureInfo.InvariantCulture);
    }

    private static int? ReadPercentage(Issue issue)
    {
        if (issue.PageCount is not int pageCount || pageCount <= 0)
        {
            return null;
        }

        int lastPageRead = issue.LastPageRead ?? 0;
        return (int)Math.Round(lastPageRead * 100.0 / pageCount, MidpointRounding.AwayFromZero);
    }

    public static string? ResolveCustom(Issue issue, string key) =>
        issue.CustomValues.FirstOrDefault(c => string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase))?.Value;

    private static string? PadNumeric(string? value, string args, TemplateContext? context, Func<Issue, string?> lastBookValue)
    {
        if (string.IsNullOrEmpty(value) || !int.TryParse(args, NumberStyles.None, CultureInfo.InvariantCulture, out int width))
        {
            return value;
        }

        if (width == 0)
        {
            string? last = context?.Aggregate?.LastBook is { } lastBook ? lastBookValue(lastBook) : null;
            width = last?.Length ?? 0;
        }

        return PadDigits(value, width, context?.PadDecimals ?? true);
    }

    private static string? PadNumeric(string? value, string args) =>
        string.IsNullOrEmpty(value) || !int.TryParse(args, NumberStyles.None, CultureInfo.InvariantCulture, out int width) ? value : PadDigits(value, width);

    private static readonly Regex PlainNumberRegex = new(@"^(?<sign>-?)(?<whole>\d+)(?<fraction>\.\d+)?$", RegexOptions.Compiled);

    private static string PadDigits(string value, int width, bool padDecimals = true)
    {
        Match match = PlainNumberRegex.Match(value);
        if (!match.Success || width <= 0 || (!padDecimals && match.Groups["fraction"].Success))
        {
            return value;
        }

        return match.Groups["sign"].Value + match.Groups["whole"].Value.PadLeft(width, '0') + match.Groups["fraction"].Value;
    }

    private static string YesNo(bool value, string args)
    {
        List<string> segments = ExtractParenSegments(args);
        if (segments.Count == 0)
        {
            return value ? "Yes" : "No";
        }

        bool wantsNo = segments.Count > 1 && segments[1] == "!";
        return wantsNo != value ? segments[0] : string.Empty;
    }

    private static List<string> ExtractParenSegments(string args)
    {
        var segments = new List<string>();
        int depth = 0;
        int start = -1;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == '(')
            {
                if (depth == 0)
                {
                    start = i + 1;
                }

                depth++;
            }
            else if (args[i] == ')')
            {
                depth--;
                if (depth == 0 && start >= 0)
                {
                    segments.Add(args[start..i]);
                    start = -1;
                }
            }
        }

        return segments;
    }

    private static string JoinTags(Issue issue, IssueTagField field, string args)
    {
        List<string> segments = ExtractParenSegments(args);
        string separator = segments.Count > 0 ? segments[0] : ", ";
        return string.Join(separator, issue.Tags.Where(t => t.Field == field).Select(t => t.Value));
    }

    private static IEnumerable<string> SplitList(string? csv) =>
        (csv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static readonly IReadOnlyDictionary<string, Func<Issue, IEnumerable<string>>> MultiValueSources =
        new Dictionary<string, Func<Issue, IEnumerable<string>>>(StringComparer.Ordinal)
        {
            ["writer"] = i => SplitList(i.Writer),
            ["penciller"] = i => SplitList(i.Penciller),
            ["inker"] = i => SplitList(i.Inker),
            ["colorist"] = i => SplitList(i.Colorist),
            ["letterer"] = i => SplitList(i.Letterer),
            ["coverartist"] = i => SplitList(i.CoverArtist),
            ["editor"] = i => SplitList(i.Editor),
            ["characters"] = i => SplitList(i.Characters),
            ["teams"] = i => SplitList(i.Teams),
            ["locations"] = i => SplitList(i.Locations),
            ["storyarc"] = i => SplitList(i.StoryArc),
            ["seriesgroup"] = i => SplitList(i.SeriesGroup),
            ["genre"] = i => i.Tags.Where(t => t.Field == IssueTagField.Genre).Select(t => t.Value),
            ["tags"] = i => i.Tags.Where(t => t.Field == IssueTagField.Tags).Select(t => t.Value),
        };

    public static bool TryResolveMultiValue(string name, string args, Issue issue, TemplateContext? context, out string? result)
    {
        result = null;
        List<string> segments = ExtractParenSegments(args);
        if (segments.Count != 2 || !MultiValueSources.TryGetValue(name, out Func<Issue, IEnumerable<string>>? source))
        {
            return false;
        }

        string separator = segments[0];
        switch (segments[1])
        {
            case "issue":
                result = string.Join(separator, source(issue));
                return true;
            case "series":
                IEnumerable<Issue> books = context?.SeriesBooks is { Count: > 0 } seriesBooks ? seriesBooks : new[] { issue };
                result = string.Join(separator, books.SelectMany(source).Distinct(StringComparer.Ordinal));
                return true;
            default:
                throw new NotSupportedException($"<{name}(...)(...)>: the second argument must be 'issue' or 'series', not '{segments[1]}'.");
        }
    }

    private static readonly IReadOnlyDictionary<string, string> FieldAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Added Date"] = "AddedDate", ["Age Rating"] = "ageRating", ["Alternate Count"] = "altCount", ["Alternate Number"] = "altNumber",
        ["Alternate Series"] = "altSeries", ["Characters"] = "characters", ["Colorist"] = "colorist", ["Count"] = "count",
        ["Cover Artist"] = "coverartist", ["Day"] = "Day", ["Editor"] = "editor", ["End Year"] = "EndYear", ["End Month"] = "EndMonth",
        ["Format"] = "format", ["Genre"] = "genre", ["Imprint"] = "imprint", ["Inker"] = "inker", ["Language"] = "language",
        ["Letterer"] = "letterer", ["Locations"] = "locations", ["Main Character Or Team"] = "maincharacter", ["Manga"] = "manga",
        ["Month"] = "month", ["Number"] = "number", ["Penciller"] = "penciller", ["Publisher"] = "publisher", ["Rating"] = "Rating",
        ["Released Date"] = "ReleasedDate", ["Scan Information"] = "scaninfo", ["Series"] = "series", ["Series Complete"] = "seriesComplete",
        ["Series Group"] = "seriesgroup", ["Start Month"] = "startmonth", ["Start Year"] = "startyear", ["Story Arc"] = "storyarc",
        ["Tags"] = "tags", ["Teams"] = "teams", ["Title"] = "title", ["Volume"] = "volume", ["Writer"] = "writer", ["Year"] = "year",
        ["ShadowSeries"] = "series", ["ShadowNumber"] = "number", ["ShadowCount"] = "count", ["ShadowFormat"] = "format",
        ["ShadowTitle"] = "title", ["ShadowVolume"] = "volume", ["ShadowYear"] = "year", ["LanguageISO"] = "language",
        ["MainCharacterOrTeam"] = "maincharacter", ["StoryArc"] = "storyarc", ["SeriesGroup"] = "seriesgroup",
        ["ScanInformation"] = "scaninfo", ["AlternateSeries"] = "altSeries", ["AlternateNumber"] = "altNumber", ["AlternateCount"] = "altCount",
        ["CoverArtist"] = "coverartist", ["AgeRating"] = "ageRating",
    };

    private static bool TryFindFieldResolver(string name, [NotNullWhen(true)] out TokenFieldResolver? resolver)
    {
        if (ByName.TryGetValue(name, out resolver))
        {
            return true;
        }

        if (FieldAliases.TryGetValue(name, out string? alias) && ByName.TryGetValue(alias, out resolver))
        {
            return true;
        }

        foreach (KeyValuePair<string, TokenFieldResolver> entry in ByName)
        {
            if (string.Equals(entry.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                resolver = entry.Value;
                return true;
            }
        }

        resolver = null;
        return false;
    }
}
