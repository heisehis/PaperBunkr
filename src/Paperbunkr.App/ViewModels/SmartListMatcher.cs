using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

internal sealed class SmartListMatcher
{
    private readonly Dictionary<string, object> _snapshots = new();

    public void Invalidate() => _snapshots.Clear();

    public List<int> Ids(SmartListTargetKind kind, SmartListConditionGroup root)
    {
        var list = new SmartList { RootGroup = root, TargetKind = kind };
        var conditions = SmartListQueryBuilder.Flatten(root).ToList();
        return kind switch
        {
            SmartListTargetKind.Series => SeriesSmartListQueryBuilder.Evaluate(SeriesSnapshot(conditions), list).Select(s => s.Id).ToList(),
            SmartListTargetKind.Novel => NovelSmartListQueryBuilder.Evaluate(NovelSnapshot(), list).Select(b => b.Id).ToList(),
            _ => SmartListQueryBuilder.Evaluate(IssueSnapshot(conditions), list).Select(i => i.Id).ToList(),
        };
    }

    public List<int> IdsFor(SmartListTargetKind kind, SmartListCondition condition) =>
        Ids(kind, new SmartListConditionGroup { Mode = SmartListGroupMode.And, Conditions = [condition] });

    public int Total(SmartListTargetKind kind) => kind switch
    {
        SmartListTargetKind.Series => SeriesSnapshot([]).SeriesList.Count,
        SmartListTargetKind.Novel => NovelSnapshot().Books.Count,
        _ => IssueSnapshot([]).Issues.Count,
    };

    public SmartListQueryBuilder.LibrarySnapshot IssueSnapshot(IReadOnlyCollection<SmartListCondition> conditions)
    {
        string key = "issue:" + Signature(conditions);
        if (!_snapshots.TryGetValue(key, out var snapshot))
        {
            using var context = PaperbunkrDb.CreateContext();
            snapshot = SmartListQueryBuilder.LoadSnapshot(context, conditions);
            _snapshots[key] = snapshot;
        }

        return (SmartListQueryBuilder.LibrarySnapshot)snapshot;
    }

    private SeriesSmartListQueryBuilder.SeriesSnapshot SeriesSnapshot(IReadOnlyCollection<SmartListCondition> conditions)
    {
        string key = "series:" + Signature(conditions);
        if (!_snapshots.TryGetValue(key, out var snapshot))
        {
            using var context = PaperbunkrDb.CreateContext();
            snapshot = SeriesSmartListQueryBuilder.LoadSnapshot(context, conditions);
            _snapshots[key] = snapshot;
        }

        return (SeriesSmartListQueryBuilder.SeriesSnapshot)snapshot;
    }

    private NovelSmartListQueryBuilder.NovelSnapshot NovelSnapshot()
    {
        if (!_snapshots.TryGetValue("novel", out var snapshot))
        {
            using var context = PaperbunkrDb.CreateContext();
            snapshot = NovelSmartListQueryBuilder.LoadSnapshot(context);
            _snapshots["novel"] = snapshot;
        }

        return (NovelSmartListQueryBuilder.NovelSnapshot)snapshot;
    }

    private static string Signature(IEnumerable<SmartListCondition> conditions) =>
        string.Join(",", conditions.Select(c => (int)c.Field).Distinct().OrderBy(f => f));

    public IReadOnlyList<string> DistinctText(SmartListTargetKind kind, SmartListField field, int limit)
    {
        IEnumerable<string> values = kind switch
        {
            SmartListTargetKind.Series => SeriesSmartListCatalog.TextSelectors.TryGetValue(field, out var series)
                ? SeriesSnapshot([new SmartListCondition { Field = field }]).SeriesList.Select(series)
                : [],
            SmartListTargetKind.Novel => NovelSmartListCatalog.TextSelectors.TryGetValue(field, out var novel)
                ? NovelSnapshot().Books.Select(novel)
                : [],
            _ => SmartListCatalog.TextSelectors.TryGetValue(field, out var issue)
                ? IssueSnapshot([new SmartListCondition { Field = field }]).Issues.Select(issue)
                : [],
        };

        return values
            .Where(v => !string.IsNullOrWhiteSpace(v) && v.Length <= 60)
            .GroupBy(v => v, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(g => g.Key)
            .ToList();
    }

    public IReadOnlyList<string> DistinctNumbers(SmartListTargetKind kind, SmartListField field, int limit)
    {
        var condition = new SmartListCondition { Field = field };
        IEnumerable<float> values = kind switch
        {
            SmartListTargetKind.Series => SeriesSmartListCatalog.IsProgressField(field) && SeriesSnapshot([condition]) is { Progress: { } progress } snapshot
                ? progress.Values.Select(p => SeriesSmartListCatalog.ProgressValue(field, p, snapshot.NowUtc)).OfType<float>()
                : [],
            SmartListTargetKind.Novel => NovelSmartListCatalog.NumberSelectors.TryGetValue(field, out var novel)
                ? NovelSnapshot().Books.Select(novel)
                : [],
            _ => SmartListCatalog.NumberSelectors.TryGetValue(field, out var issue)
                ? IssueSnapshot([condition]).Issues.Select(issue)
                : [],
        };

        var distinct = values.Where(v => v >= 0).Distinct().OrderBy(v => v).ToList();
        if (distinct.Count > limit)
        {
            distinct = Enumerable.Range(0, limit).Select(i => distinct[i * (distinct.Count - 1) / (limit - 1)]).Distinct().ToList();
        }

        return distinct.Select(v => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).ToList();
    }

    public Dictionary<int, SmartResultCard> Cards(SmartListTargetKind kind, IReadOnlyCollection<int> ids)
    {
        using var context = PaperbunkrDb.CreateContext();
        return kind switch
        {
            SmartListTargetKind.Series => SeriesCards(context, ids),
            SmartListTargetKind.Novel => NovelCards(context, ids),
            _ => IssueCards(context, ids),
        };
    }

    public static string IssueLabel(Issue issue)
    {
        string name = issue.Series?.Name ?? "Unknown";
        string? number = issue.EffectiveNumber();
        return string.IsNullOrWhiteSpace(number) ? name : $"{name} #{number}";
    }

    private static Dictionary<int, SmartResultCard> IssueCards(PaperbunkrDbContext context, IReadOnlyCollection<int> ids)
    {
        var wanted = ids.ToList();
        var issues = context.Issues.AsNoTracking().Include(i => i.Series).Include(i => i.MetadataProposals).Where(i => wanted.Contains(i.Id)).AsSplitQuery().ToList();
        return issues.ToDictionary(i => i.Id, i =>
        {
            bool finished = i.HasBeenRead();
            double progress = i.ReadPercentage() / 100d;
            var parts = new List<string>();
            if (i.EffectiveYear() is int year)
            {
                parts.Add(year.ToString());
            }

            parts.Add(finished ? "read" : i.IsInProgress() ? $"{(int)Math.Round(progress * 100)}% read" : i.PageCount is > 0 ? $"{i.PageCount} pages" : "unread");
            return new SmartResultCard
            {
                Kind = SmartListTargetKind.Issue,
                Id = i.Id,
                SeriesId = i.SeriesId,
                Name = IssueLabel(i),
                SortName = i.Series?.Name ?? "Unknown",
                SortNumber = SeriesStatistics.ParseNumber(i.EffectiveNumber(), out float number) ? number : float.MaxValue,
                SortDate = i.AddedTime ?? DateTime.MinValue,
                SortValue = i.EffectiveYear() ?? int.MaxValue,
                SortRating = i.Rating ?? 0,
                Caption = string.Join(" · ", parts),
                CoverKey = CoverFingerprint.Stem(i.Id, i.FilePath, i.FileSize),
                CoverBrush = SeriesCardSample.CoverBrushFor(i.Series?.Name ?? "Unknown"),
                Progress = progress,
                IsFinished = finished,
            };
        });
    }

    private static Dictionary<int, SmartResultCard> SeriesCards(PaperbunkrDbContext context, IReadOnlyCollection<int> ids)
    {
        var wanted = ids.ToList();
        var series = context.Series.AsNoTracking().Include(s => s.Issues).Where(s => wanted.Contains(s.Id)).AsSplitQuery().ToList();
        return series.ToDictionary(s => s.Id, s =>
        {
            int total = s.Issues.Count;
            int read = s.Issues.Count(i => i.HasBeenRead());
            int left = total - read;
            var cover = s.Issues.FirstOrDefault(i => i.Id == s.CoverIssueId) ?? s.Issues.OrderByNumber().FirstOrDefault();
            return new SmartResultCard
            {
                Kind = SmartListTargetKind.Series,
                Id = s.Id,
                SeriesId = s.Id,
                Name = s.Name,
                SortName = s.Name,
                SortValue = left,
                SortDate = s.Issues.Max(i => i.OpenedTime) ?? DateTime.MinValue,
                Caption = total > 0 && left == 0 ? "Finished" : read > 0 && left <= 3 ? $"only {left} left" : $"{read} of {total} read",
                CoverKey = s.CustomCoverPath is { Length: > 0 } custom && System.IO.File.Exists(Paperbunkr.App.Services.Covers.CustomSeriesCoverPaths.GetPath(custom))
                    ? $"series:{s.Id}"
                    : cover is null ? null : CoverFingerprint.Stem(cover.Id, cover.FilePath, cover.FileSize),
                CoverBrush = SeriesCardSample.CoverBrushFor(s.Name),
                Badge = left,
                Progress = total == 0 ? 0 : (double)read / total,
                IsFinished = total > 0 && left == 0,
            };
        });
    }

    private static Dictionary<int, SmartResultCard> NovelCards(PaperbunkrDbContext context, IReadOnlyCollection<int> ids)
    {
        var wanted = ids.ToList();
        var books = context.Books.AsNoTracking().Include(b => b.BookSeries).Include(b => b.Tags).Where(b => wanted.Contains(b.Id)).AsSplitQuery().ToList();
        return books.ToDictionary(b => b.Id, b =>
        {
            var sample = BookCardSample.FromBook(b);
            return new SmartResultCard
            {
                Kind = SmartListTargetKind.Novel,
                Id = b.Id,
                Name = b.Title,
                SortName = b.Title,
                SortDate = b.AddedTime,
                Caption = b.Author ?? string.Empty,
                CoverImage = sample.CoverImage,
                CoverBrush = SeriesCardSample.CoverBrushFor(b.Title),
                Progress = sample.Finished ? 1 : sample.Progress,
                IsFinished = sample.Finished,
            };
        });
    }
}
