using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class TodaysPicksResolverTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 12);

    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;

    public TodaysPicksResolverTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_todays_picks_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private static int Seed(PaperbunkrDbContext context, string name, int issues, int read = 0, DateTime? added = null, DateTime? opened = null)
    {
        var series = new Series { Name = name };
        context.Series.Add(series);
        context.SaveChanges();
        for (int i = 1; i <= issues; i++)
        {
            bool isRead = i <= read;
            context.Issues.Add(new Issue
            {
                SeriesId = series.Id,
                Number = i.ToString(),
                FilePath = $@"C:\comics\{name}\{i}.cbz",
                PageCount = 20,
                LastPageRead = isRead ? 20 : null,
                OpenedTime = isRead ? opened ?? Now.AddDays(-2) : null,
                AddedTime = added ?? Now.AddDays(-90),
            });
        }

        context.SaveChanges();
        return series.Id;
    }

    [Fact]
    public void NextUp_LeadsWithAlmostDoneRuns_ThenArrivals_ThenWildcards_OnePickPerSeries()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        int almost = Seed(context, "Almost Done", issues: 4, read: 3);
        int fresh = Seed(context, "Fresh Arrival", issues: 2, added: Now.AddHours(-5));
        for (int i = 0; i < 6; i++)
        {
            Seed(context, $"Unread {i}", issues: 3);
        }

        var result = TodaysPicksResolver.Build(context, Now, Today, new HashSet<int>());

        Assert.Equal(PickGroup.NextUp, result.Picks[0].Group);
        Assert.Equal(almost, result.Picks[0].SeriesId);
        Assert.Contains("Last issue", result.Picks[0].Reason);
        var justIn = Assert.Single(result.Picks, p => p.Group == PickGroup.JustIn);
        Assert.Equal(fresh, justIn.SeriesId);
        Assert.StartsWith("New series, arrived today", justIn.Reason);
        Assert.Equal(result.Picks.Count, result.Picks.Select(p => p.SeriesId).Distinct().Count());
        Assert.InRange(result.Picks.Count, 2, TodaysPicksResolver.DefaultCount);
        Assert.Equal(result.Picks.OrderBy(p => (int)p.Group).Select(p => p.IssueId), result.Picks.Select(p => p.IssueId));
    }

    [Fact]
    public void SkippedSeries_AreLeftOut_AndTheDayIsStable()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        int almost = Seed(context, "Almost Done", issues: 4, read: 3);
        for (int i = 0; i < 8; i++)
        {
            Seed(context, $"Unread {i}", issues: 2);
        }

        var first = TodaysPicksResolver.Build(context, Now, Today, new HashSet<int>());
        var again = TodaysPicksResolver.Build(context, Now.AddHours(3), Today, new HashSet<int>());
        Assert.Equal(first.Picks.Select(p => p.IssueId), again.Picks.Select(p => p.IssueId));

        var skipped = first.Picks.Select(p => p.SeriesId).Take(2).ToHashSet();
        var after = TodaysPicksResolver.Build(context, Now, Today, skipped);

        Assert.DoesNotContain(after.Picks, p => skipped.Contains(p.SeriesId));
        Assert.DoesNotContain(after.Spares, p => skipped.Contains(p.SeriesId));
        Assert.Contains(almost, first.Picks.Select(p => p.SeriesId));
    }

    [Fact]
    public void Reshuffle_DrawsADifferentWildcardSet()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        for (int i = 0; i < 20; i++)
        {
            Seed(context, $"Unread {i}", issues: 1);
        }

        var a = TodaysPicksResolver.Build(context, Now, Today, new HashSet<int>());
        var b = TodaysPicksResolver.Build(context, Now, Today, new HashSet<int>(), reshuffle: 1);

        Assert.NotEqual(a.Picks.Select(p => p.IssueId), b.Picks.Select(p => p.IssueId));
    }

    [Fact]
    public void AfterThis_ListsTheNextUnreadIssues_AndSaysWhenTheRunEnds()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        Seed(context, "Long Run", issues: 6, read: 2);
        Seed(context, "Short Run", issues: 3, read: 2);

        var result = TodaysPicksResolver.Build(context, Now, Today, new HashSet<int>());

        var longRun = result.Picks.Single(p => p.After.Count == 2);
        Assert.Equal(new[] { "#4", "#5" }, longRun.After.Select(a => a.Label));
        Assert.Equal("After this", longRun.AfterLabel);
        Assert.Equal("3 more unread", longRun.AfterNote);
    }

    [Fact]
    public void Empty_Library_GivesNoPicks()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);

        var result = TodaysPicksResolver.Build(context, Now, Today, new HashSet<int>());

        Assert.Empty(result.Picks);
        Assert.Empty(result.Spares);
    }
}
