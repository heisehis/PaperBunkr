using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ReadingPace(double? ComicSecondsPerPage, double? NovelSecondsPerPage)
{
    public static readonly ReadingPace Unknown = new(null, null);

    public double? For(ReadingItemType type) => type == ReadingItemType.Comic ? ComicSecondsPerPage : NovelSecondsPerPage;

    public TimeSpan? TimeFor(ReadingItemType type, int pagesLeft) =>
        pagesLeft > 0 && For(type) is double secondsPerPage ? TimeSpan.FromSeconds(pagesLeft * secondsPerPage) : null;

    public TimeSpan? TimeLeftInIssue(Issue issue) =>
        issue.PageCount is > 0 && !issue.HasBeenRead()
            ? TimeFor(ReadingItemType.Comic, ReadingPaceResolver.PagesLeft(issue))
            : null;

    public TimeSpan? TimeToFinishSeries(IEnumerable<Issue> issues)
    {
        var unread = issues.Where(i => !i.IsPlaceholder && !i.HasBeenRead()).ToList();
        if (unread.Count < ReadingPaceResolver.MinUnreadIssuesForSeriesEstimate)
        {
            return null;
        }

        return TimeFor(ReadingItemType.Comic, unread.Sum(ReadingPaceResolver.PagesLeft));
    }
}

public static class ReadingPaceResolver
{
    public const int SampleSessions = 30;

    public const int MinPagesPerSession = 3;

    public const int MinSecondsPerSession = 30;

    public const int MinSessions = 5;

    public const int MinUnreadIssuesForSeriesEstimate = 3;

    public static ReadingPace Load(PaperbunkrDbContext context)
    {
        var samples = context.ReadingEvents.AsNoTracking()
            .Where(e => e.ActiveSeconds != null && e.PagesRead != null)
            .OrderByDescending(e => e.TimestampUtc)
            .Take(SampleSessions * 8)
            .ToList();

        return new ReadingPace(
            MedianSecondsPerPage(samples, ReadingItemType.Comic),
            MedianSecondsPerPage(samples, ReadingItemType.Novel));
    }

    public static double? MedianSecondsPerPage(IEnumerable<ReadingEvent> events, ReadingItemType type)
    {
        var rates = events
            .Where(e => e.ItemType == type && e.PagesRead >= MinPagesPerSession && e.ActiveSeconds >= MinSecondsPerSession)
            .OrderByDescending(e => e.TimestampUtc)
            .Take(SampleSessions)
            .Select(e => (double)e.ActiveSeconds!.Value / e.PagesRead!.Value)
            .OrderBy(r => r)
            .ToList();

        if (rates.Count < MinSessions)
        {
            return null;
        }

        int mid = rates.Count / 2;
        return rates.Count % 2 == 1 ? rates[mid] : (rates[mid - 1] + rates[mid]) / 2;
    }

    public static int PagesLeft(Issue issue) =>
        issue.PageCount is int pages and > 0 ? Math.Max(0, pages - Math.Max(0, issue.LastPageRead ?? 0)) : 0;
}

public static class TimeLeftFormatter
{
    public static string Approximate(TimeSpan span)
    {
        if (span.TotalMinutes < 5)
        {
            return "<5 min";
        }

        int minutes = (int)Math.Round(span.TotalMinutes / 5, MidpointRounding.AwayFromZero) * 5;
        if (minutes < 60)
        {
            return $"~{minutes} min";
        }

        int hours = minutes / 60;
        int rest = minutes % 60;
        return rest == 0 ? $"~{hours} h" : $"~{hours} h {rest} min";
    }

    public static string? Left(TimeSpan? span) => span is { } s ? $"{Approximate(s)} left" : null;

    public static string? ToFinishSeries(TimeSpan? span) => span is { } s ? $"{Approximate(s)} to finish the series" : null;
}
