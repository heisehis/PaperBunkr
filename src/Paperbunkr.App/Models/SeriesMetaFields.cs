using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public readonly record struct SeriesMetaFields(string? Publisher, string? Year, string? Format, string? AgeRating, string? LanguageIso)
{
    public static readonly SeriesMetaFields Empty = new(null, null, null, null, null);

    public int? YearValue => int.TryParse(Year, out int y) ? y : null;

    public static SeriesMetaFields FromSeries(Series series)
    {
        var issues = series.Issues;
        return new SeriesMetaFields(
            Publisher: Blank(series.Publisher) is { } p ? p : MostCommon(issues.Select(i => i.Publisher)),
            Year: issues.Select(i => i.ReleasedTime?.Year).Where(y => y is > 0).DefaultIfEmpty(null).Min() is int y0
                ? y0.ToString()
                : null,
            Format: MostCommon(issues.Select(i => i.Format)),
            AgeRating: MostCommon(issues.Select(i => i.AgeRating)),
            LanguageIso: SingleDistinct(issues.Select(i => i.LanguageISO)));
    }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static string? MostCommon(IEnumerable<string?> values) => values
        .Select(Blank)
        .Where(v => v is not null)
        .GroupBy(v => v!, System.StringComparer.OrdinalIgnoreCase)
        .OrderByDescending(g => g.Count())
        .Select(g => g.First())
        .FirstOrDefault();

    private static string? SingleDistinct(IEnumerable<string?> values)
    {
        var distinct = values.Select(Blank).Where(v => v is not null)
            .Distinct(System.StringComparer.OrdinalIgnoreCase).ToList();
        return distinct.Count == 1 ? distinct[0] : null;
    }
}
