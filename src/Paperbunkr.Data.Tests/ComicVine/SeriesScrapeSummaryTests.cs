using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests.ComicVine;

public sealed class SeriesScrapeSummaryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("pb-series-summary-").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private PaperbunkrDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={Path.Combine(_root, "summary.db")}").Options;
        var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    [Fact]
    public void A_linked_series_reports_its_source_matched_issues_last_scrape_and_new_releases()
    {
        var now = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
        int seriesId;
        int[] issueIds;
        using (var context = NewContext())
        {
            var series = new Series { Name = "Batman" };
            var issues = new[]
            {
                new Issue { Series = series, Number = "1", FilePath = "a.cbz", MetadataSource = ComicProvider.Metron },
                new Issue { Series = series, Number = "002", FilePath = "b.cbz", MetadataSource = ComicProvider.Metron },
                new Issue { Series = series, Number = "3", FilePath = "c.cbz" },
            };
            context.Issues.AddRange(issues);
            context.SaveChanges();
            seriesId = series.Id;
            issueIds = issues.Select(i => i.Id).ToArray();
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Series, EntityId = seriesId, Provider = ComicProvider.Metron, ExternalId = "17270" });
            context.ReleaseSeries.Add(new ReleaseSeriesInfo { Provider = ComicProvider.Metron, SeriesId = 17270, Name = "Batman", YearBegan = 2027, FetchedAt = now });
            context.PullListReleases.AddRange(
                new PullListRelease { Provider = ComicProvider.Metron, ExternalIssueId = 1, SeriesId = 17270, SeriesName = "Batman", IssueNumber = "2", StoreDate = now.AddDays(-20), FetchedAt = now },
                new PullListRelease { Provider = ComicProvider.Metron, ExternalIssueId = 2, SeriesId = 17270, SeriesName = "Batman", IssueNumber = "4", StoreDate = now.AddDays(-2), FetchedAt = now },
                new PullListRelease { Provider = ComicProvider.Metron, ExternalIssueId = 3, SeriesId = 17270, SeriesName = "Batman", IssueNumber = "5", StoreDate = now.AddDays(12), FetchedAt = now },
                new PullListRelease { Provider = ComicProvider.Metron, ExternalIssueId = 4, SeriesId = 99, SeriesName = "Other", IssueNumber = "9", StoreDate = now.AddDays(-2), FetchedAt = now });
            context.SaveChanges();
        }

        var undo = new ScrapeUndoStore(Path.Combine(_root, "undo"));
        using (var context = NewContext())
        {
            var older = ScrapeUndoStore.Capture(context, issueIds, "older");
            older.CreatedUtc = now.AddDays(-9);
            undo.Save(older, issueIds);
            var newer = ScrapeUndoStore.Capture(context, issueIds, "newer");
            newer.CreatedUtc = now.AddDays(-2);
            undo.Save(newer, new[] { issueIds[0] });
        }

        using var read = NewContext();
        var summary = SeriesScrapeSummary.Load(read, seriesId, undo, now);

        Assert.True(summary.IsLinked);
        var link = Assert.Single(summary.Links);
        Assert.Equal((ComicProvider.Metron, "17270", "Batman", 2027), (link.Provider, link.ExternalId, link.SourceName, link.SourceYear));
        Assert.Equal(3, summary.IssueCount);
        Assert.Equal(2, summary.MatchedCount);
        Assert.Equal(now.AddDays(-2), summary.LastScrapedUtc);
        Assert.Equal(1, summary.NewIssuesOut);
    }

    [Fact]
    public void An_unlinked_series_has_no_link_and_reads_nothing_it_does_not_have()
    {
        int seriesId;
        using (var context = NewContext())
        {
            var series = new Series { Name = "Spawn" };
            context.Issues.Add(new Issue { Series = series, Number = "1", FilePath = "s.cbz" });
            context.SaveChanges();
            seriesId = series.Id;
        }

        using var read = NewContext();
        var summary = SeriesScrapeSummary.Load(read, seriesId);

        Assert.False(summary.IsLinked);
        Assert.Equal((1, 0, (DateTime?)null, 0), (summary.IssueCount, summary.MatchedCount, summary.LastScrapedUtc, summary.NewIssuesOut));
    }
}
