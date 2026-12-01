using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Sharing.Protocol;

namespace Paperbunkr.Data.Sharing;

public sealed record RelinkResult(int SeriesMatched, int IssuesMatched, int IssuesOrphaned, int SeriesOrphaned);

public static class RemoteRelinkReconciler
{
    public static RelinkResult Reconcile(
        PaperbunkrDbContext context,
        int sourceId,
        IReadOnlyList<CatalogSeriesDto> catalogSeries,
        IReadOnlyList<CatalogIssueDto> catalogIssues)
    {
        if (!context.IncludeRemote)
        {
            throw new InvalidOperationException("RemoteRelinkReconciler needs a context created with IncludeRemote = true.");
        }

        using var transaction = context.Database.BeginTransaction();

        List<Series> existingSeries = context.Series.Where(s => s.RemoteSourceId == sourceId).ToList();
        List<Issue> existingIssues = context.Issues.Where(i => i.RemoteSourceId == sourceId).ToList();

        foreach (Series s in existingSeries) s.RemoteSeriesId = null;
        foreach (Issue i in existingIssues) i.RemoteIssueId = null;
        context.SaveChanges();

        var newSeriesByKey = catalogSeries.GroupBy(s => SeriesKey(s.Name)).ToDictionary(g => g.Key, g => g.ToList());
        var oldSeriesByKey = existingSeries.GroupBy(s => SeriesKey(s.Name)).ToDictionary(g => g.Key, g => g.ToList());
        var issuesByLocalSeries = existingIssues.GroupBy(i => i.SeriesId).ToDictionary(g => g.Key, g => g.ToList());
        var catalogIssuesBySeries = catalogIssues.GroupBy(i => i.SeriesId).ToDictionary(g => g.Key, g => g.ToList());

        int seriesMatched = 0, issuesMatched = 0;
        foreach ((string key, List<CatalogSeriesDto> fresh) in newSeriesByKey)
        {
            if (fresh.Count != 1 || !oldSeriesByKey.TryGetValue(key, out List<Series>? old) || old.Count != 1)
            {
                continue;
            }

            Series series = old[0];
            CatalogSeriesDto dto = fresh[0];
            series.RemoteSeriesId = dto.Id;
            seriesMatched++;

            issuesByLocalSeries.TryGetValue(series.Id, out List<Issue>? oldIssues);
            catalogIssuesBySeries.TryGetValue(dto.Id, out List<CatalogIssueDto>? newIssues);
            issuesMatched += MatchIssues(oldIssues ?? new List<Issue>(), newIssues ?? new List<CatalogIssueDto>());
        }

        context.SaveChanges();

        int issuesOrphaned = existingIssues.Count(i => i.RemoteIssueId is null);
        int seriesOrphaned = existingSeries.Count(s => s.RemoteSeriesId is null);
        transaction.Commit();
        return new RelinkResult(seriesMatched, issuesMatched, issuesOrphaned, seriesOrphaned);
    }

    private static int MatchIssues(List<Issue> oldIssues, List<CatalogIssueDto> newIssues)
    {
        int matched = 0;
        var oldByNumber = oldIssues.GroupBy(i => NumberKey(i.Number, i.Title)).ToDictionary(g => g.Key, g => g.ToList());
        var newByNumber = newIssues.GroupBy(i => NumberKey(i.Number, i.Title)).ToDictionary(g => g.Key, g => g.ToList());

        foreach ((string key, List<CatalogIssueDto> fresh) in newByNumber)
        {
            if (!oldByNumber.TryGetValue(key, out List<Issue>? old))
            {
                continue;
            }

            if (fresh.Count == 1 && old.Count == 1)
            {
                old[0].RemoteIssueId = fresh[0].Id;
                matched++;
                continue;
            }

            var oldByTie = old.GroupBy(i => TieKey(i.Volume, i.Year)).ToDictionary(g => g.Key, g => g.ToList());
            var newByTie = fresh.GroupBy(i => TieKey(i.Volume, i.Year)).ToDictionary(g => g.Key, g => g.ToList());
            foreach ((string tie, List<CatalogIssueDto> freshTied) in newByTie)
            {
                if (freshTied.Count == 1 && oldByTie.TryGetValue(tie, out List<Issue>? oldTied) && oldTied.Count == 1)
                {
                    oldTied[0].RemoteIssueId = freshTied[0].Id;
                    matched++;
                }
            }
        }

        return matched;
    }

    private static string SeriesKey(string name) => TitleNormalizer.StripDown(name ?? string.Empty).ToLowerInvariant();

    private static string NumberKey(string? number, string? title) =>
        (!string.IsNullOrWhiteSpace(number) ? number : title ?? string.Empty).Trim().ToLowerInvariant();

    private static string TieKey(string? volume, int? year) => $"{volume?.Trim().ToLowerInvariant()}|{year}";
}
