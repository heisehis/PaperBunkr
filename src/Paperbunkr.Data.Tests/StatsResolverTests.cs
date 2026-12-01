using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class StatsResolverTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;
    private static readonly DateTime Now = new(2026, 9, 5, 12, 0, 0, DateTimeKind.Utc);

    public StatsResolverTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_stats_test_{Guid.NewGuid():N}.db");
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

    [Fact]
    public void EmptyLibrary_ProducesZeroedSnapshot_WithoutThrowing()
    {
        using var ctx = NewContext();
        var snap = StatsResolver.Build(ctx, InsightsRange.Days90, Now);

        Assert.Equal(0, snap.Lifetime.ItemsRead);
        Assert.Equal(0, snap.ReadingDayStreak.Current);
        Assert.Equal(0, snap.FinishStreak.Current);
        Assert.Empty(snap.Breakdown.ByReadingStatus);
        Assert.Empty(snap.Breakdown.ByMediaType);
        Assert.Null(snap.Highlights.HighestRated);
        Assert.Null(snap.Highlights.LongestJourney);
        Assert.Equal(0, snap.Highlights.PlanToReadCount);
        Assert.Empty(snap.Heatmap);
        Assert.Empty(snap.LibraryGrowth.Points);
        Assert.Empty(snap.TopAuthors);
        Assert.Empty(snap.TopArtists);
    }

    [Fact]
    public void Lifetime_CountsDistinctFinishedItems_RereadsDoNotInflate()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var i = InsightsResolverTests.SeedIssue(ctx, s.Id, pageCount: 20);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, i.Id, ReadingEventKind.Finished, Now.AddDays(-10));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, i.Id, ReadingEventKind.Finished, Now.AddDays(-1));

        var snap = StatsResolver.Build(ctx, InsightsRange.Days90, Now);
        Assert.Equal(1, snap.Lifetime.ItemsRead);
        Assert.Equal(20, snap.Lifetime.PagesRead);
    }

    [Fact]
    public void Lifetime_KeepsCountingWhenTheItemRowIsGone()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, itemId: 9999, ReadingEventKind.Finished, Now.AddDays(-3));

        var snap = StatsResolver.Build(ctx, InsightsRange.Days90, Now);
        Assert.Equal(1, snap.Lifetime.ItemsRead);
    }

    [Fact]
    public void ReadingDayStreak_CountsConsecutiveLocalDays_FinishStreakIsFinishOnly()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-1));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-2));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now.AddDays(-1));

        var snap = StatsResolver.Build(ctx, InsightsRange.Days90, Now);
        Assert.Equal(3, snap.ReadingDayStreak.Current);
        Assert.Equal(2, snap.FinishStreak.Current);
    }

    [Fact]
    public void Pace_WeeklyBucketsForNinetyDays_MonthlyForTwelveMonths()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now.AddDays(-3), pages: 40);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-40), pages: 10);

        var weekly = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Pace;
        Assert.Equal(13, weekly.Count);
        Assert.Equal(2, weekly.Sum(b => b.Finished));
        Assert.Equal(50, weekly.Sum(b => b.Pages));

        var monthly = StatsResolver.Build(ctx, InsightsRange.Months12, Now).Pace;
        Assert.Equal(12, monthly.Count);
    }

    [Fact]
    public void FinishedInRange_ExcludesEventsOutsideTheWindow()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now.AddDays(-10), pages: 30);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-200), pages: 30);

        var snap = StatsResolver.Build(ctx, InsightsRange.Days90, Now);
        Assert.Equal(1, snap.FinishedInRange.Items);
        Assert.Equal(30, snap.FinishedInRange.Pages);
    }

    [Fact]
    public void Ratings_BucketsRoundedStarsAndExcludesUnrated()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        InsightsResolverTests.SeedIssue(ctx, s.Id, rating: 4.4f);
        InsightsResolverTests.SeedIssue(ctx, s.Id, rating: 4.5f);
        InsightsResolverTests.SeedIssue(ctx, s.Id, rating: null);

        var ratings = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Ratings;
        Assert.Equal(5, ratings.Count);
        Assert.Equal(1, ratings.Single(r => r.Stars == 4).Count);
        Assert.Equal(1, ratings.Single(r => r.Stars == 5).Count);
    }

    [Fact]
    public void Breakdown_CountsSeriesByRealReadingStatusAndContentType_IncludingUnknown()
    {
        using var ctx = NewContext();
        var reading = InsightsResolverTests.SeedSeries(ctx, "A", ReadingStatus.Reading);
        InsightsResolverTests.SeedIssue(ctx, reading.Id);
        var unknown = InsightsResolverTests.SeedSeries(ctx, "B");
        InsightsResolverTests.SeedIssue(ctx, unknown.Id);

        var breakdown = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Breakdown;

        Assert.Equal(1, breakdown.ByReadingStatus.Single(s => s.Label == nameof(ReadingStatus.Reading)).Count);
        Assert.Equal(1, breakdown.ByReadingStatus.Single(s => s.Label == nameof(ReadingStatus.Unknown)).Count);
    }

    [Fact]
    public void LongestJourney_ExcludesBackfilledPairs_IncludesRealOnes()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var backfilled = InsightsResolverTests.SeedIssue(ctx, s.Id);
        var real = InsightsResolverTests.SeedIssue(ctx, s.Id);

        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, backfilled.Id, ReadingEventKind.Opened, Now.AddDays(-100));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, backfilled.Id, ReadingEventKind.Finished, Now.AddDays(-100));

        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, real.Id, ReadingEventKind.Opened, Now.AddDays(-10));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, real.Id, ReadingEventKind.Finished, Now.AddDays(-5));

        var highlights = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Highlights;

        Assert.NotNull(highlights.LongestJourney);
        Assert.Equal(5, double.Parse(highlights.LongestJourney!.Detail.Split(' ')[0]));
    }

    [Fact]
    public void MostReread_CountsFinishedEventsPerItem_NoBackfillExclusion()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var i = InsightsResolverTests.SeedIssue(ctx, s.Id);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, i.Id, ReadingEventKind.Finished, Now.AddDays(-30));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, i.Id, ReadingEventKind.Finished, Now.AddDays(-1));

        var highlights = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Highlights;

        Assert.NotNull(highlights.MostReread);
        Assert.Contains(s.Name, highlights.MostReread!.Titles);
    }

    [Fact]
    public void Highlights_TiesListAllTitles()
    {
        using var ctx = NewContext();
        var a = InsightsResolverTests.SeedSeries(ctx, "A");
        var b = InsightsResolverTests.SeedSeries(ctx, "B");
        InsightsResolverTests.SeedIssue(ctx, a.Id, rating: 5f);
        InsightsResolverTests.SeedIssue(ctx, b.Id, rating: 5f);

        var highest = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Highlights.HighestRated;

        Assert.NotNull(highest);
        Assert.Equal(2, highest!.Titles.Count);
    }

    [Fact]
    public void PlanToRead_And_ZeroProgress_ExcludeEachOther()
    {
        using var ctx = NewContext();
        var planned = InsightsResolverTests.SeedSeries(ctx, "Planned", ReadingStatus.Planned);
        InsightsResolverTests.SeedIssue(ctx, planned.Id);

        var untouched = InsightsResolverTests.SeedSeries(ctx, "Untouched", ReadingStatus.Unknown);
        InsightsResolverTests.SeedIssue(ctx, untouched.Id);

        var opened = InsightsResolverTests.SeedSeries(ctx, "Opened", ReadingStatus.Unknown);
        var openedIssue = InsightsResolverTests.SeedIssue(ctx, opened.Id, openedTime: Now.AddDays(-1));

        var highlights = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Highlights;

        Assert.Equal(1, highlights.PlanToReadCount);
        Assert.Equal(1, highlights.ZeroProgressCount);
    }

    [Fact]
    public void LibraryGrowth_BucketsByAddedTime()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S", ReadingStatus.Reading);
        InsightsResolverTests.SeedIssue(ctx, s.Id, addedTime: Now.AddDays(-100));
        InsightsResolverTests.SeedIssue(ctx, s.Id, addedTime: Now.AddDays(-10));

        var growth = StatsResolver.Build(ctx, InsightsRange.Days90, Now).LibraryGrowth;

        Assert.Equal(2, growth.Points.Count);
        Assert.All(growth.Points, p => Assert.Equal(nameof(ReadingStatus.Reading), p.ReadingStatus));
    }

    [Fact]
    public void Heatmap_CountsEventsPerLocalDay()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now);
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Opened, Now.AddDays(-1));

        var heatmap = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Heatmap;

        Assert.Equal(2, heatmap.Count);
        Assert.Equal(2, heatmap[DateOnly.FromDateTime(Now.ToLocalTime().Date)]);
    }

    [Fact]
    public void PublicationYear_BucketsIssuesWithAYear_IgnoresNull()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var i1 = InsightsResolverTests.SeedIssue(ctx, s.Id);
        i1.Year = 2020;
        var i2 = InsightsResolverTests.SeedIssue(ctx, s.Id);
        i2.Year = 2020;
        InsightsResolverTests.SeedIssue(ctx, s.Id);
        ctx.SaveChanges();

        var years = StatsResolver.Build(ctx, InsightsRange.Days90, Now).PublicationYear;

        Assert.Equal(2, Assert.Single(years).Count);
        Assert.Equal(2020, years[0].Year);
    }

    [Fact]
    public void ContentRating_GroupsRawStrings_UnknownForBlank()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var i1 = InsightsResolverTests.SeedIssue(ctx, s.Id);
        i1.AgeRating = "Teen";
        InsightsResolverTests.SeedIssue(ctx, s.Id);
        ctx.SaveChanges();

        var byRating = StatsResolver.Build(ctx, InsightsRange.Days90, Now).ContentRating;

        Assert.Equal(1, byRating.Single(r => r.Label == "Teen").Count);
        Assert.Equal(1, byRating.Single(r => r.Label == "Unknown").Count);
    }

    [Fact]
    public void TopAuthors_SplitsCommaSeparatedWriterField()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var i = InsightsResolverTests.SeedIssue(ctx, s.Id);
        i.Writer = "Alan Moore, Neil Gaiman";
        ctx.SaveChanges();

        var authors = StatsResolver.Build(ctx, InsightsRange.Days90, Now).TopAuthors;

        Assert.Equal(2, authors.Count);
        Assert.Contains(authors, a => a.Label == "Alan Moore");
        Assert.Contains(authors, a => a.Label == "Neil Gaiman");
    }

    [Fact]
    public void TopArtists_DedupesOnePersonAcrossMultipleRoles_OnTheSameIssue()
    {
        using var ctx = NewContext();
        var s = InsightsResolverTests.SeedSeries(ctx, "S");
        var i = InsightsResolverTests.SeedIssue(ctx, s.Id);
        i.Penciller = "Jim Lee";
        i.Inker = "Jim Lee";
        ctx.SaveChanges();

        var artists = StatsResolver.Build(ctx, InsightsRange.Days90, Now).TopArtists;

        Assert.Equal(1, Assert.Single(artists).Count);
    }

    [Fact]
    public void AvgDaysToComplete_NowActuallyRespondsToRange_RegressionForTheBugFoundThisSession()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-200));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now.AddDays(-195));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Opened, Now.AddDays(-10));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-8));

        double days90Avg = StatsResolver.Build(ctx, InsightsRange.Days90, Now).ReadingActivity.AvgDaysToComplete;
        double months12Avg = StatsResolver.Build(ctx, InsightsRange.Months12, Now).ReadingActivity.AvgDaysToComplete;

        Assert.Equal(2, days90Avg);
        Assert.Equal(3.5, months12Avg);
        Assert.NotEqual(days90Avg, months12Avg);
    }

    [Fact]
    public void Trend_FinishedAndPace_SamePercentChange_BothPositiveWhenActivityIncreases()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-180));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-100));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 3, ReadingEventKind.Finished, Now.AddDays(-95));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 4, ReadingEventKind.Finished, Now.AddDays(-10));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 5, ReadingEventKind.Finished, Now.AddDays(-9));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 6, ReadingEventKind.Finished, Now.AddDays(-8));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 7, ReadingEventKind.Finished, Now.AddDays(-7));

        var trend = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Trend;

        Assert.NotNull(trend);
        Assert.NotNull(trend!.FinishedItems);
        Assert.NotNull(trend.AvgIssuesPerDay);
        Assert.False(trend.FinishedItems!.ShowNew);
        Assert.Equal(100, trend.FinishedItems.PercentChange!.Value, precision: 3);
        Assert.Equal(trend.FinishedItems.PercentChange!.Value, trend.AvgIssuesPerDay!.PercentChange!.Value, precision: 6);
        Assert.True(trend.FinishedItems.IsGoodDirection);
        Assert.True(trend.AvgIssuesPerDay.IsGoodDirection);
    }

    [Fact]
    public void Trend_ShowsNew_WhenPriorWindowHadNoFinishedEvents()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-180));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-10));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 3, ReadingEventKind.Finished, Now.AddDays(-5));

        var finishedTrend = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Trend!.FinishedItems;

        Assert.NotNull(finishedTrend);
        Assert.True(finishedTrend!.ShowNew);
        Assert.Null(finishedTrend.PercentChange);
        Assert.True(finishedTrend.IsGoodDirection);
    }

    [Fact]
    public void Trend_TileIsNull_WhenBothWindowsHaveNoActivity()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-180));

        var trend = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Trend;

        Assert.NotNull(trend);
        Assert.Null(trend!.FinishedItems);
        Assert.Null(trend.AvgIssuesPerDay);
        Assert.Null(trend.AvgDaysToComplete);
    }

    [Fact]
    public void Trend_IsNull_WhenHistoryDoesNotReachBackFarEnoughForAFullPriorWindow()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now.AddDays(-5));

        var trend = StatsResolver.Build(ctx, InsightsRange.Days30, Now).Trend;

        Assert.Null(trend);
    }

    [Fact]
    public void Trend_IsNull_ForAllTime_RegardlessOfHistoryDepth()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Finished, Now.AddDays(-1000));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-10));

        var trend = StatsResolver.Build(ctx, InsightsRange.AllTime, Now).Trend;

        Assert.Null(trend);
    }

    [Fact]
    public void Trend_AvgDaysToComplete_FasterIsGood_EvenThoughPercentChangeIsNegative()
    {
        using var ctx = NewContext();
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 1, ReadingEventKind.Opened, Now.AddDays(-180));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Opened, Now.AddDays(-150));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 2, ReadingEventKind.Finished, Now.AddDays(-140));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 3, ReadingEventKind.Opened, Now.AddDays(-15));
        InsightsResolverTests.SeedEvent(ctx, ReadingItemType.Comic, 3, ReadingEventKind.Finished, Now.AddDays(-13));

        var avgDaysTrend = StatsResolver.Build(ctx, InsightsRange.Days90, Now).Trend!.AvgDaysToComplete;

        Assert.NotNull(avgDaysTrend);
        Assert.Equal(-80, avgDaysTrend!.PercentChange!.Value, precision: 3);
        Assert.True(avgDaysTrend.IsGoodDirection);
    }

    private static void SeedSnapshot(PaperbunkrDbContext ctx, DateOnly date, int total, int backlog)
    {
        ctx.LibrarySnapshots.Add(new LibrarySnapshot { SnapshotDate = date, TotalOwnedComics = total, BacklogComics = backlog });
        ctx.SaveChanges();
    }

    [Fact]
    public void BurnDownByScope_BooksAndAll_UseOnlyDaysThatRecordedBooks()
    {
        using var ctx = NewContext();
        SeedSnapshot(ctx, new DateOnly(2026, 9, 3), 100, 50);
        ctx.LibrarySnapshots.Add(new LibrarySnapshot { SnapshotDate = new DateOnly(2026, 9, 4), TotalOwnedComics = 100, BacklogComics = 45, TotalOwnedBooks = 10, BacklogBooks = 6 });
        ctx.LibrarySnapshots.Add(new LibrarySnapshot { SnapshotDate = new DateOnly(2026, 9, 5), TotalOwnedComics = 100, BacklogComics = 40, TotalOwnedBooks = 10, BacklogBooks = 5 });
        ctx.SaveChanges();

        var byScope = StatsResolver.Build(ctx, InsightsRange.Days90, Now).BurnDownByScope!;

        Assert.Equal(new[] { 50, 45, 40 }, byScope[BacklogScope.Comics].Points.Select(p => p.BacklogCount));
        Assert.Equal(new[] { 6, 5 }, byScope[BacklogScope.Books].Points.Select(p => p.BacklogCount));
        Assert.Equal(new[] { 51, 45 }, byScope[BacklogScope.All].Points.Select(p => p.BacklogCount));
    }

    [Fact]
    public void BurnDown_BelowSevenDays_HasEnoughHistoryIsFalse_NoProjection()
    {
        using var ctx = NewContext();
        SeedSnapshot(ctx, new DateOnly(2026, 9, 3), 100, 50);
        SeedSnapshot(ctx, new DateOnly(2026, 9, 4), 100, 45);
        SeedSnapshot(ctx, new DateOnly(2026, 9, 5), 100, 40);

        var burnDown = StatsResolver.Build(ctx, InsightsRange.Days90, Now).BurnDown;

        Assert.False(burnDown.HasEnoughHistory);
        Assert.False(burnDown.IsCleared);
        Assert.Null(burnDown.ProjectedClearDate);
        Assert.Null(burnDown.ProjectedPoints);
    }

    [Fact]
    public void BurnDown_IsCleared_IgnoresTheSevenDayMinimum()
    {
        using var ctx = NewContext();
        SeedSnapshot(ctx, new DateOnly(2026, 9, 4), 100, 5);
        SeedSnapshot(ctx, new DateOnly(2026, 9, 5), 100, 0);

        var burnDown = StatsResolver.Build(ctx, InsightsRange.Days90, Now).BurnDown;

        Assert.True(burnDown.IsCleared);
        Assert.True(burnDown.HasEnoughHistory);
        Assert.Null(burnDown.ProjectedClearDate);
    }

    [Fact]
    public void BurnDown_TrendingDown_ProjectsAClearDateFromTheLatestPoint()
    {
        using var ctx = NewContext();
        var start = new DateOnly(2026, 8, 29);
        int[] backlog = { 100, 90, 80, 70, 60, 50, 40, 30 };
        for (int i = 0; i < backlog.Length; i++)
        {
            SeedSnapshot(ctx, start.AddDays(i), total: 200, backlog[i]);
        }

        var burnDown = StatsResolver.Build(ctx, InsightsRange.Days90, Now).BurnDown;

        Assert.True(burnDown.HasEnoughHistory);
        Assert.False(burnDown.IsCleared);
        Assert.NotNull(burnDown.ProjectedClearDate);
        Assert.Equal(new DateOnly(2026, 9, 8), burnDown.ProjectedClearDate);
        Assert.NotNull(burnDown.ProjectedPoints);
        Assert.Equal(2, burnDown.ProjectedPoints!.Count);
        Assert.Equal(0, burnDown.ProjectedPoints[1].BacklogCount);
    }

    [Fact]
    public void BurnDown_FlatOrGrowing_NoProjection()
    {
        using var ctx = NewContext();
        var start = new DateOnly(2026, 8, 29);
        for (int i = 0; i < 8; i++)
        {
            SeedSnapshot(ctx, start.AddDays(i), total: 200, backlog: 50);
        }

        var burnDown = StatsResolver.Build(ctx, InsightsRange.Days90, Now).BurnDown;

        Assert.True(burnDown.HasEnoughHistory);
        Assert.False(burnDown.IsCleared);
        Assert.Null(burnDown.ProjectedClearDate);
        Assert.Null(burnDown.ProjectedPoints);
    }

    [Fact]
    public void BurnDown_Points_WindowByRange_ButProjection_AlwaysUsesTheLast30Rows()
    {
        using var ctx = NewContext();
        var start = new DateOnly(2026, 7, 27);
        for (int i = 0; i < 40; i++)
        {
            SeedSnapshot(ctx, start.AddDays(i), total: 500, backlog: 400 - 10 * i);
        }

        var days30 = StatsResolver.Build(ctx, InsightsRange.Days30, Now).BurnDown;
        var months12 = StatsResolver.Build(ctx, InsightsRange.Months12, Now).BurnDown;

        Assert.True(days30.Points.Count < months12.Points.Count);
        Assert.Equal(months12.ProjectedClearDate, days30.ProjectedClearDate);
        Assert.Equal(new DateOnly(2026, 9, 5), days30.ProjectedClearDate);
    }
}
