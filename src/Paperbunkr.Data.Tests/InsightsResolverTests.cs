using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class InsightsResolverTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;
    private static readonly DateTime Now = new(2026, 9, 5, 12, 0, 0, DateTimeKind.Utc);

    public InsightsResolverTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_insights_test_{Guid.NewGuid():N}.db");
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

    private PaperbunkrDbContext NewContext() => new(_dbOptions);

    internal static Series SeedSeries(PaperbunkrDbContext ctx, string name, ReadingStatus status = ReadingStatus.Unknown, string? publisher = null)
    {
        var s = new Series { Name = name, ReadingStatus = status, Publisher = publisher };
        ctx.Series.Add(s);
        ctx.SaveChanges();
        return s;
    }

    internal static Issue SeedIssue(PaperbunkrDbContext ctx, int seriesId, string? number = null, int? lastPageRead = null,
        int pageCount = 100, DateTime? addedTime = null, DateTime? openedTime = null, float? rating = null, string? genre = null)
    {
        var i = new Issue
        {
            SeriesId = seriesId,
            Number = number,
            LastPageRead = lastPageRead,
            PageCount = pageCount,
            AddedTime = addedTime,
            OpenedTime = openedTime,
            OpenCount = openedTime is null ? 0 : 1,
            Rating = rating,
        };
        if (genre is not null)
        {
            i.Tags.Add(new IssueTag { Field = IssueTagField.Genre, Value = genre, Category = "Genre" });
        }

        ctx.Issues.Add(i);
        ctx.SaveChanges();
        return i;
    }

    internal static void SeedEvent(PaperbunkrDbContext ctx, ReadingItemType type, int itemId, ReadingEventKind kind, DateTime whenUtc, int? pages = null, int? seriesId = null)
    {
        ctx.ReadingEvents.Add(new ReadingEvent
        {
            ItemType = type,
            ItemId = itemId,
            Kind = kind,
            TimestampUtc = whenUtc,
            PagesRead = pages,
            SeriesId = seriesId,
        });
        ctx.SaveChanges();
    }

    [Fact]
    public void EmptyLibrary_ProducesZeroedSnapshot_WithoutThrowing()
    {
        using var ctx = NewContext();
        var snap = InsightsResolver.Build(ctx, Now);

        Assert.Empty(snap.Continue);
        Assert.Empty(snap.AlmostDone);
        Assert.Empty(snap.DiveIn);
        Assert.Empty(snap.Gaps);
    }

    [Fact]
    public void Continue_ListsEveryInProgressSeries_TagsTheStaleOnes_ExcludesDropped()
    {
        using var ctx = NewContext();
        var live = SeedSeries(ctx, "Live");
        var stale = SeedSeries(ctx, "Stale");
        var dropped = SeedSeries(ctx, "Dropped", ReadingStatus.Dropped);

        var i1 = SeedIssue(ctx, live.Id, lastPageRead: 50);
        var i2 = SeedIssue(ctx, stale.Id, lastPageRead: 50);
        var i3 = SeedIssue(ctx, dropped.Id, lastPageRead: 50);

        SeedEvent(ctx, ReadingItemType.Comic, i1.Id, ReadingEventKind.Opened, Now.AddDays(-2));
        SeedEvent(ctx, ReadingItemType.Comic, i2.Id, ReadingEventKind.Opened, Now.AddDays(-40));
        SeedEvent(ctx, ReadingItemType.Comic, i3.Id, ReadingEventKind.Opened, Now.AddDays(-40));

        var cont = InsightsResolver.Build(ctx, Now).Continue;

        Assert.Equal(2, cont.Count);
        Assert.Equal(new[] { live.Id, stale.Id }, cont.Select(c => c.SeriesId));
        Assert.DoesNotContain("dropped off", cont.Single(c => c.SeriesId == live.Id).Subtitle);
        Assert.Contains("dropped off", cont.Single(c => c.SeriesId == stale.Id).Subtitle);
        Assert.Equal(i1.Id, cont.Single(c => c.SeriesId == live.Id).ResumeIssueId);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void AlmostDone_TriggersForOneToThreeRemainingInAStartedSeries(int unreadCount, bool expected)
    {
        using var ctx = NewContext();
        var s = SeedSeries(ctx, "Run");
        SeedIssue(ctx, s.Id, number: "1", lastPageRead: 100);
        for (int n = 0; n < unreadCount; n++)
        {
            SeedIssue(ctx, s.Id, number: (n + 2).ToString(), lastPageRead: null);
        }

        var snap = InsightsResolver.Build(ctx, Now);
        Assert.Equal(expected, snap.AlmostDone.Any(a => a.SeriesId == s.Id));
    }

    [Fact]
    public void Gaps_FlagNearCompleteRunsWithAFewHoles_IgnoreNonNumericNumbers()
    {
        using var ctx = NewContext();
        var s = SeedSeries(ctx, "Gappy");
        foreach (var n in new[] { "1", "2", "4", "5", "6", "7", "Annual 1" })
        {
            SeedIssue(ctx, s.Id, number: n);
        }

        var snap = InsightsResolver.Build(ctx, Now);
        var gap = Assert.Single(snap.Gaps);
        Assert.Equal(new[] { 3 }, gap.MissingNumbers);
    }

    [Fact]
    public void Gaps_IgnoreScatteredOwnershipAcrossAWideRange()
    {
        using var ctx = NewContext();
        var s = SeedSeries(ctx, "Bulk import");
        foreach (var n in new[] { "1", "2", "3", "598", "599", "600" })
        {
            SeedIssue(ctx, s.Id, number: n);
        }

        Assert.Empty(InsightsResolver.Build(ctx, Now).Gaps);
    }

    [Fact]
    public void Gaps_IgnoreRunsMissingMoreThanTen()
    {
        using var ctx = NewContext();
        var s = SeedSeries(ctx, "Holey");
        for (int n = 1; n <= 4; n++) SeedIssue(ctx, s.Id, number: n.ToString());
        for (int n = 16; n <= 40; n++) SeedIssue(ctx, s.Id, number: n.ToString());

        Assert.Empty(InsightsResolver.Build(ctx, Now).Gaps);
    }

    [Fact]
    public void DiveIn_SurfacesNeverOpenedOwnedRunsStartingAtOne_BiggestFirst()
    {
        using var ctx = NewContext();
        var big = SeedSeries(ctx, "Big run");
        for (int n = 1; n <= 12; n++) SeedIssue(ctx, big.Id, number: n.ToString());

        var small = SeedSeries(ctx, "Small run");
        for (int n = 1; n <= 6; n++) SeedIssue(ctx, small.Id, number: n.ToString());

        var started = SeedSeries(ctx, "Started");
        for (int n = 1; n <= 12; n++) SeedIssue(ctx, started.Id, number: n.ToString(), pageCount: 10, lastPageRead: n == 1 ? 10 : (int?)null, openedTime: n == 1 ? Now.AddDays(-1) : (DateTime?)null);

        var noStart = SeedSeries(ctx, "No #1");
        for (int n = 5; n <= 20; n++) SeedIssue(ctx, noStart.Id, number: n.ToString());

        var diveIn = InsightsResolver.Build(ctx, Now).DiveIn;

        Assert.Equal(new[] { big.Id, small.Id }, diveIn.Select(d => d.SeriesId));
        Assert.Null(diveIn[0].ResumeIssueId);
        Assert.Contains("12 issues", diveIn[0].Subtitle);
    }

    [Fact]
    public void DiveIn_IgnoresScatteredOwnershipEvenWhenItStartsAtOne()
    {
        using var ctx = NewContext();
        var s = SeedSeries(ctx, "Scattered");
        foreach (var n in new[] { "1", "2", "40", "41", "80", "81" })
        {
            SeedIssue(ctx, s.Id, number: n);
        }

        Assert.Empty(InsightsResolver.Build(ctx, Now).DiveIn);
    }
}
