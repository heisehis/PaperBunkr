using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class RecentArrivalsResolverTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

    private static Issue MakeIssue(int seriesId, string seriesName, string number, DateTime added) => new()
    {
        Id = seriesId * 100 + int.Parse(number),
        SeriesId = seriesId,
        Series = new Series { Id = seriesId, Name = seriesName },
        Number = number,
        AddedTime = added,
    };

    [Fact]
    public void Groups_ByLocalDayAndSeries_NewestDayFirst_WithRanges()
    {
        var issues = new List<Issue>
        {
            MakeIssue(1, "Orbit", "1", Now.AddHours(-2)),
            MakeIssue(1, "Orbit", "2", Now.AddHours(-1)),
            MakeIssue(1, "Orbit", "3", Now.AddHours(-3)),
            MakeIssue(2, "Neon", "6", Now.AddDays(-1)),
            MakeIssue(3, "Old", "9", Now.AddDays(-5)),
        };

        var result = RecentArrivalsResolver.Compose(issues, Array.Empty<Book>(), Now, TimeZoneInfo.Utc);

        Assert.Equal(new[] { "Today", "Yesterday", "Mon 7 Dec" }, result.Days.Select(d => d.Label));
        var today = Assert.Single(result.Days[0].Entries);
        Assert.Equal(3, today.ItemCount);
        Assert.Equal("#1 to #3", today.RangeLabel);
        Assert.True(today.IsNew);
        Assert.False(result.Days[2].Entries[0].IsNew);
        Assert.Equal(5, result.IssueCount);
        Assert.Equal(0, result.BookCount);
    }

    [Fact]
    public void Books_AppearAsTheirOwnEntries_WithTheBookGlyphFlag()
    {
        var books = new List<Book>
        {
            new() { Id = 7, Title = "Dune", Author = "Frank Herbert", AddedTime = Now.AddHours(-4) },
        };

        var result = RecentArrivalsResolver.Compose(Array.Empty<Issue>(), books, Now, TimeZoneInfo.Utc);

        var entry = Assert.Single(Assert.Single(result.Days).Entries);
        Assert.True(entry.IsBook);
        Assert.Equal(7, entry.BookId);
        Assert.Equal("Frank Herbert", entry.RangeLabel);
        Assert.Equal(1, result.BookCount);
    }

    [Fact]
    public void Entries_AreCapped_AndAnEmptyLibraryHasNoDays()
    {
        var issues = Enumerable.Range(1, 40).Select(i => MakeIssue(i, $"S{i}", "1", Now.AddHours(-i))).ToList();

        var capped = RecentArrivalsResolver.Compose(issues, Array.Empty<Book>(), Now, TimeZoneInfo.Utc);

        Assert.Equal(RecentArrivalsResolver.MaxEntries, capped.Days.Sum(d => d.Entries.Count));
        Assert.True(RecentArrivalsResolver.Compose(Array.Empty<Issue>(), Array.Empty<Book>(), Now, TimeZoneInfo.Utc).IsEmpty);
    }

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(1, "Yesterday")]
    [InlineData(5, "Mon 7 Dec")]
    public void DayLabel_NamesTodayAndYesterday(int daysAgo, string expected)
    {
        var today = new DateOnly(2026, 12, 12);

        Assert.Equal(expected, RecentArrivalsResolver.DayLabel(today.AddDays(-daysAgo), today));
    }
}
