using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class ReadingDaysResolverTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly PaperbunkrDbContext _context;

    public ReadingDaysResolverTests()
    {
        _connection.Open();
        _context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private void Add(int item, ReadingEventKind kind, DateTime utc, int? pages = null, string? title = null)
    {
        _context.ReadingEvents.Add(new ReadingEvent
        {
            ItemType = ReadingItemType.Comic, ItemId = item, Kind = kind, TimestampUtc = utc, PagesRead = pages, SeriesTitle = title,
        });
        _context.SaveChanges();
    }

    [Fact]
    public void Build_ReturnsEveryDayOfTheSpan_WithPagesItemsAndFinished()
    {
        Add(1, ReadingEventKind.Opened, Now.AddHours(-3), 10);
        Add(1, ReadingEventKind.Finished, Now.AddHours(-2), 24);
        Add(2, ReadingEventKind.Opened, Now.AddHours(-1), 5);
        Add(3, ReadingEventKind.Opened, Now.AddDays(-2), 7);

        var days = ReadingDaysResolver.Build(_context, Now, TimeZoneInfo.Utc, span: 5);

        Assert.Equal(5, days.Count);
        Assert.Equal(new ReadingDay(new DateOnly(2026, 12, 11), 29, 2, 1), days[^1]);
        Assert.Equal(0, days[^2].Items);
        Assert.Equal(7, days[^3].Pages);
    }

    [Fact]
    public void Build_LeavesImportedHistoryOut_ButDetailShowsItAsImported()
    {
        var stamp = Now.AddDays(-1);
        Add(1, ReadingEventKind.Opened, stamp, title: "Saga");
        Add(1, ReadingEventKind.Finished, stamp, 24, "Saga");

        var days = ReadingDaysResolver.Build(_context, Now, TimeZoneInfo.Utc, span: 3);
        var detail = ReadingDaysResolver.Detail(_context, new DateOnly(2026, 12, 10), TimeZoneInfo.Utc);

        Assert.All(days, d => Assert.Equal(0, d.Items));
        var item = Assert.Single(detail);
        Assert.True(item.IsImported);
        Assert.Equal("Saga", item.Title);
    }

    [Fact]
    public void Detail_GroupsByItem_InReadingOrder()
    {
        Add(2, ReadingEventKind.Opened, Now.AddHours(-1), 5, "Second");
        Add(1, ReadingEventKind.Opened, Now.AddHours(-3), 10, "First");
        Add(1, ReadingEventKind.Finished, Now.AddHours(-2), 24, "First");

        var detail = ReadingDaysResolver.Detail(_context, new DateOnly(2026, 12, 11), TimeZoneInfo.Utc);

        Assert.Equal(new[] { "First", "Second" }, detail.Select(d => d.Title));
        Assert.Equal(24, detail[0].Pages);
        Assert.True(detail[0].Finished);
        Assert.False(detail[1].Finished);
    }
}
