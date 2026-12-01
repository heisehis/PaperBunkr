using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists.CeImport;

public enum CeMatcherKind
{
    String,

    Number,

    Date,

    CustomValue,

    Duplicate,
}

public static class CeMatcherMap
{
    public sealed record Entry(CeMatcherKind Kind, SmartListField Field);

    public const string GroupType = "ComicBookGroupMatcher";
    public const string PluginType = "ComicBookPluginMatcher";

    private static readonly Dictionary<string, Entry> Entries = new(StringComparer.Ordinal)
    {
        ["ComicBookPublisherMatcher"] = new(CeMatcherKind.String, SmartListField.Publisher),
        ["ComicBookFormatMatcher"] = new(CeMatcherKind.String, SmartListField.Format),
        ["ComicBookTitleMatcher"] = new(CeMatcherKind.String, SmartListField.Title),
        ["ComicBookSeriesMatcher"] = new(CeMatcherKind.String, SmartListField.SeriesName),
        ["ComicBookTagsMatcher"] = new(CeMatcherKind.String, SmartListField.Tags),
        ["ComicBookNotesMatcher"] = new(CeMatcherKind.String, SmartListField.Notes),
        ["ComicBookSummaryMatcher"] = new(CeMatcherKind.String, SmartListField.Summary),
        ["ComicBookMainCharacterOrTeamMatcher"] = new(CeMatcherKind.String, SmartListField.MainCharacterOrTeam),
        ["ComicBookLanguageMatcher"] = new(CeMatcherKind.String, SmartListField.LanguageISO),
        ["ComicBookScanInformationMatcher"] = new(CeMatcherKind.String, SmartListField.ScanInformation),
        ["ComicBookFileMatcher"] = new(CeMatcherKind.String, SmartListField.File),
        ["ComicBookFullPathMatcher"] = new(CeMatcherKind.String, SmartListField.FullPath),
        ["ComicBookDirectoryMatcher"] = new(CeMatcherKind.String, SmartListField.Directory),
        ["ComicBookFileFormatMatcher"] = new(CeMatcherKind.String, SmartListField.FileFormat),

        ["ComicBookCountMatcher"] = new(CeMatcherKind.Number, SmartListField.Count),
        ["ComicBookPageCountMatcher"] = new(CeMatcherKind.Number, SmartListField.PageCount),

        ["ComicBookNumberMatcher"] = new(CeMatcherKind.Number, SmartListField.NumberValue),

        ["SmartListSeriesMaxNumbertMatcher"] = new(CeMatcherKind.Number, SmartListField.SeriesLastNumber),
        ["SmartListSeriesMaxYearMatcher"] = new(CeMatcherKind.Number, SmartListField.SeriesMaxYear),
        ["SmartListSeriesMaxCountMatcher"] = new(CeMatcherKind.Number, SmartListField.SeriesMaxCount),
        ["SmartListSeriesMaxGapSizeMatcher"] = new(CeMatcherKind.Number, SmartListField.SeriesMaxGapSize),

        ["ComicBookPublishedMatcher"] = new(CeMatcherKind.Date, SmartListField.Published),
        ["SmartListSeriesLastAddedTimeMatcher"] = new(CeMatcherKind.Date, SmartListField.SeriesLastAddedTime),
        ["SmartListSeriesLastOpenedTimeMatcher"] = new(CeMatcherKind.Date, SmartListField.SeriesLastOpenedTime),
        ["SmartListSeriesLastPublishedTimeMatcher"] = new(CeMatcherKind.Date, SmartListField.SeriesLastPublishedTime),
        ["SmartListSeriesLastReleasedTimeMatcher"] = new(CeMatcherKind.Date, SmartListField.SeriesLastReleasedTime),

        ["ComicBookCustomValuesMatcher"] = new(CeMatcherKind.CustomValue, SmartListField.CustomValue),
        ["ComicBookDuplicateMatcher"] = new(CeMatcherKind.Duplicate, SmartListField.Duplicate),
    };

    public static bool TryGet(string type, out Entry entry) => Entries.TryGetValue(type, out entry!);

    public static SmartListOperator? OperatorFor(CeMatcherKind kind, int index) => kind switch
    {
        CeMatcherKind.String or CeMatcherKind.CustomValue => index switch
        {
            0 => SmartListOperator.Is,
            1 => SmartListOperator.Contains,
            2 => SmartListOperator.ContainsAny,
            3 => SmartListOperator.ContainsAll,
            4 => SmartListOperator.StartsWith,
            5 => SmartListOperator.EndsWith,
            6 => SmartListOperator.ListContains,
            7 => SmartListOperator.RegularExpression,
            _ => null,
        },
        CeMatcherKind.Number => index switch
        {
            0 => SmartListOperator.Is,
            1 => SmartListOperator.GreaterThan,
            2 => SmartListOperator.LessThan,
            3 => SmartListOperator.InRange,
            _ => null,
        },
        CeMatcherKind.Date => index switch
        {
            0 => SmartListOperator.Is,
            1 => SmartListOperator.IsAfter,
            2 => SmartListOperator.IsBefore,
            3 => SmartListOperator.WithinLastDays,
            4 => SmartListOperator.DateInRange,
            _ => null,
        },

        CeMatcherKind.Duplicate => index == 0 ? SmartListOperator.Is : null,
        _ => null,
    };

    public static bool IsKnownUnsupportedSeriesDateMatcher(string type) => false;
}
