using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed record SeriesSourceLink(ComicProvider Provider, string ExternalId, string? SourceName = null, int? SourceYear = null);

public sealed record SeriesScrapeSummary(
    IReadOnlyList<SeriesSourceLink> Links,
    int IssueCount,
    int MatchedCount,
    DateTime? LastScrapedUtc,
    int NewIssuesOut)
{
    public bool IsLinked => Links.Count > 0;

    public static SeriesScrapeSummary Load(PaperbunkrDbContext context, int seriesId, ScrapeUndoStore? undoStore = null, DateTime? nowUtc = null)
    {
        var links = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == seriesId)
            .OrderBy(e => e.Provider)
            .Select(e => new SeriesSourceLink(e.Provider, e.ExternalId, null, null))
            .ToList();
        for (int index = 0; index < links.Count; index++)
        {
            var link = links[index];
            if (int.TryParse(link.ExternalId, out int id)
                && context.ReleaseSeries.AsNoTracking().FirstOrDefault(r => r.Provider == link.Provider && r.SeriesId == id) is { } known)
            {
                links[index] = link with { SourceName = known.Name, SourceYear = known.YearBegan };
            }
        }

        var issues = context.Issues.AsNoTracking().Where(i => i.SeriesId == seriesId)
            .Select(i => new { i.Id, i.Number, i.MetadataSource })
            .ToList();
        var issueIds = issues.Select(i => i.Id).ToHashSet();

        DateTime? lastScraped = undoStore?.List(nowUtc)
            .Where(b => b.Before.Keys.Any(issueIds.Contains))
            .Select(b => (DateTime?)b.CreatedUtc)
            .Max();

        var owned = issues.Select(i => Normalise(i.Number)).Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        DateTime today = (nowUtc ?? DateTime.UtcNow).Date;
        int newOut = 0;
        foreach (var link in links)
        {
            if (!int.TryParse(link.ExternalId, out int externalSeriesId))
            {
                continue;
            }

            newOut += context.PullListReleases.AsNoTracking()
                .Where(r => r.Provider == link.Provider && r.SeriesId == externalSeriesId && r.StoreDate <= today)
                .Select(r => r.IssueNumber)
                .AsEnumerable()
                .Select(Normalise)
                .Where(n => n.Length > 0 && !owned.Contains(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
        }

        return new SeriesScrapeSummary(links, issues.Count, issues.Count(i => i.MetadataSource is not null), lastScraped, newOut);
    }

    private static string Normalise(string? number)
    {
        string trimmed = (number ?? string.Empty).Trim().TrimStart('#');
        string withoutZeros = trimmed.TrimStart('0');
        return withoutZeros.Length == 0 && trimmed.Length > 0 ? "0" : withoutZeros;
    }
}
