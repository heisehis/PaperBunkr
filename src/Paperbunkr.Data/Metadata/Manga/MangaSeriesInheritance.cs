using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.Manga;

public sealed class MangaSeriesInheritance
{
    private MangaSeriesInheritance(int seriesId, MangaFieldValues values, bool syncEnabled)
    {
        SeriesId = seriesId;
        Values = values;
        SyncEnabled = syncEnabled;
    }

    public int SeriesId { get; }

    public MangaFieldValues Values { get; }

    public bool SyncEnabled { get; }

    public static MangaSeriesInheritance? Load(PaperbunkrDbContext context, int seriesId)
    {
        var series = context.Series.AsNoTracking()
            .Include(s => s.Credits)
            .Include(s => s.SeriesTags)
            .AsSplitQuery()
            .FirstOrDefault(s => s.Id == seriesId);
        if (series is null || series.CanonicalReviewVersion == 0 || series.RemoteSourceId is not null || !MangaInheritedFields.IsMangaFamily(series.ContentType))
        {
            return null;
        }

        return new MangaSeriesInheritance(seriesId, MangaInheritedFields.ReadFromSeries(series), series.EmbeddedSyncEnabled);
    }

    public IReadOnlyList<string> Apply(Issue issue, ISet<string>? overriddenKeys = null)
    {
        var changed = new List<string>();
        foreach (var field in MangaInheritedFields.All)
        {
            if (overriddenKeys is not null && overriddenKeys.Contains(field.Key))
            {
                continue;
            }

            string seriesValue = MangaInheritedFields.ComparableSeriesValue(Values, field);
            if (seriesValue.Length == 0 || seriesValue == MangaInheritedFields.ComparableIssueValue(issue, field))
            {
                continue;
            }

            MangaInheritedFields.WriteToIssue(issue, field, Values);
            changed.Add(field.Key);
        }

        if (changed.Count > 0 && SyncEnabled)
        {
            issue.EmbeddedDirty = true;
        }

        return changed;
    }

    public static Dictionary<int, HashSet<string>> LoadOverrides(PaperbunkrDbContext context, IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToList();
        return context.IssueFieldOverrides.AsNoTracking()
            .Where(o => ids.Contains(o.IssueId))
            .AsEnumerable()
            .GroupBy(o => o.IssueId)
            .ToDictionary(g => g.Key, g => g.Select(o => o.FieldKey).ToHashSet(StringComparer.Ordinal));
    }
}
