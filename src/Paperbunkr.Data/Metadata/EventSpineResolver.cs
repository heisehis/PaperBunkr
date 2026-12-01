using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class EventSpineResolver
{
    public const int ForceRelay = 0;

    public static int? Resolve(string? eventName, int? savedSpineSeriesId, IReadOnlyList<(int SeriesId, string SeriesName)> rowsInReadingOrder,
        IReadOnlyList<(int Source, int Target, RelationType Type)>? userRelations = null)
    {
        if (savedSpineSeriesId == ForceRelay)
        {
            return null;
        }

        if (savedSpineSeriesId is int saved && rowsInReadingOrder.Any(r => r.SeriesId == saved))
        {
            return saved;
        }

        return FindRelationMatch(rowsInReadingOrder, userRelations) ?? FindNameMatch(eventName, rowsInReadingOrder);
    }

    public static int? FindRelationMatch(IReadOnlyList<(int SeriesId, string SeriesName)> rowsInReadingOrder,
        IReadOnlyList<(int Source, int Target, RelationType Type)>? userRelations)
    {
        if (userRelations is null || userRelations.Count == 0) return null;
        var members = rowsInReadingOrder.Select(r => r.SeriesId).ToHashSet();
        var counts = new Dictionary<int, int>();
        foreach (var (source, target, type) in userRelations.Distinct())
        {
            if (source == target || !members.Contains(source) || !members.Contains(target)) continue;
            int? candidate = type == RelationType.TieIn ? target : type == RelationType.MainEventSeries ? source : null;
            if (candidate is int id) counts[id] = counts.GetValueOrDefault(id) + 1;
        }
        return rowsInReadingOrder.Select((row, index) => (row, index)).GroupBy(x => x.row.SeriesId)
            .Where(g => counts.ContainsKey(g.Key))
            .OrderByDescending(g => counts[g.Key]).ThenByDescending(g => g.Count()).ThenBy(g => g.Min(x => x.index))
            .Select(g => (int?)g.Key).FirstOrDefault();
    }

    public static int? FindNameMatch(string? eventName, IReadOnlyList<(int SeriesId, string SeriesName)> rowsInReadingOrder)
    {
        if (string.IsNullOrWhiteSpace(eventName))
        {
            return null;
        }

        string name = StripYear(eventName);
        return rowsInReadingOrder
            .Select((row, index) => (row, index))
            .GroupBy(x => x.row.SeriesId)
            .Where(g => TitleNormalizer.NamesMatch(name, StripYear(g.First().row.SeriesName), ignoreVolume: true))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Min(x => x.index))
            .Select(g => (int?)g.Key)
            .FirstOrDefault();
    }

    public static string StripYear(string name) => YearSuffix.Replace(name, string.Empty).Trim();

    private static readonly Regex YearSuffix = new(@"\s*\((?:19|20)\d{2}\)\s*$", RegexOptions.Compiled);
}
