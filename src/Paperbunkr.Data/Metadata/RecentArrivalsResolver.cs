using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ArrivalEntry(
    int? SeriesId,
    int? BookId,
    string Title,
    int ItemCount,
    int? FirstIssueId,
    string RangeLabel,
    bool IsNew,
    DateTime AddedUtc)
{
    public bool IsBook => BookId is not null;
}

public sealed record ArrivalDay(DateOnly Date, string Label, IReadOnlyList<ArrivalEntry> Entries);

public sealed record ArrivalsResult(IReadOnlyList<ArrivalDay> Days, int IssueCount, int BookCount)
{
    public bool IsEmpty => Days.Count == 0;
}

public sealed record WeekCounts(int NewSinceMonday, int ReleasesThisWeek);

public static class RecentArrivalsResolver
{
    public const int Days = 14;
    public const int NewBadgeHours = 48;
    public const int MaxEntries = 24;

    public static ArrivalsResult Build(PaperbunkrDbContext context, DateTime nowUtc, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var cutoff = nowUtc.AddDays(-Days);
        var issues = context.Issues.AsNoTracking().Include(i => i.Series)
            .Where(i => i.AddedTime != null && i.AddedTime >= cutoff && !i.IsPlaceholder)
            .ToList();
        var books = context.Books.AsNoTracking()
            .Where(b => b.AddedTime >= cutoff && b.LastOpenedTime == null && b.Status == BookReadingStatus.Unread)
            .ToList();
        return Compose(issues, books, nowUtc, zone);
    }

    public static ArrivalsResult Compose(IReadOnlyList<Issue> issues, IReadOnlyList<Book> books, DateTime nowUtc, TimeZoneInfo zone)
    {
        DateOnly Local(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));

        var entries = new List<(DateOnly Day, ArrivalEntry Entry)>();
        foreach (var group in issues.Where(i => i.AddedTime is not null).GroupBy(i => (Day: Local(i.AddedTime!.Value), i.SeriesId)))
        {
            var ordered = group.OrderBy(i => i.NumberSortKey() ?? float.MaxValue).ThenBy(i => i.Id).ToList();
            var first = ordered[0];
            var latest = group.Max(i => i.AddedTime!.Value);
            string range = ordered.Count == 1
                ? Number(first)
                : $"{Number(first)} to {Number(ordered[^1])}";
            entries.Add((group.Key.Day, new ArrivalEntry(group.Key.SeriesId, null, first.Series?.Name ?? string.Empty, ordered.Count, first.Id, range,
                (nowUtc - latest).TotalHours <= NewBadgeHours, latest)));
        }

        foreach (var book in books)
        {
            entries.Add((Local(book.AddedTime), new ArrivalEntry(null, book.Id, book.Title, 1, null, string.IsNullOrWhiteSpace(book.Author) ? "Book" : book.Author!,
                (nowUtc - book.AddedTime).TotalHours <= NewBadgeHours, book.AddedTime)));
        }

        var today = Local(nowUtc);
        var days = entries
            .OrderByDescending(e => e.Entry.AddedUtc)
            .Take(MaxEntries)
            .GroupBy(e => e.Day)
            .OrderByDescending(g => g.Key)
            .Select(g => new ArrivalDay(g.Key, DayLabel(g.Key, today), g.Select(e => e.Entry).ToList()))
            .ToList();
        return new ArrivalsResult(days, issues.Count, books.Count);
    }

    public static string DayLabel(DateOnly day, DateOnly today)
    {
        int diff = today.DayNumber - day.DayNumber;
        return diff switch
        {
            <= 0 => "Today",
            1 => "Yesterday",
            _ => day.ToString("ddd d MMM", CultureInfo.InvariantCulture),
        };
    }

    private static string Number(Issue issue) =>
        issue.EffectiveNumber() is { Length: > 0 } number ? $"#{number}" : "#?";

    public static WeekCounts Counts(PaperbunkrDbContext context, DateTime nowUtc, DateTime localToday)
    {
        var weekStartLocal = WeeklyDigest.WeekStart(localToday);
        var weekStartUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(weekStartLocal, DateTimeKind.Unspecified), TimeZoneInfo.Local);
        int issues = context.Issues.AsNoTracking().Count(i => i.AddedTime != null && i.AddedTime >= weekStartUtc && !i.IsPlaceholder);
        int books = context.Books.AsNoTracking().Count(b => b.AddedTime >= weekStartUtc);
        int releases = 0;
        try
        {
            releases = WeeklyDigest.Build(context, localToday, nowUtc).PullList.Count;
        }
        catch (Exception)
        {
            releases = 0;
        }

        return new WeekCounts(issues + books, releases);
    }
}
