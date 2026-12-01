using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ReadingListForecastResult(DateTime FinishByUtc, int MissingUnread);

public static class ReadingListForecast
{
    public const int WindowDays = 90;

    public const int MinimumFinished = 5;

    public static ReadingListForecastResult? Compute(IReadOnlyCollection<DateTime> finishedComicUtc, int unreadCount, int missingUnreadCount, DateTime nowUtc)
    {
        if (unreadCount <= 0)
        {
            return null;
        }

        var windowStart = nowUtc.AddDays(-WindowDays);
        int finished = finishedComicUtc.Count(t => t > windowStart && t <= nowUtc);
        if (finished < MinimumFinished)
        {
            return null;
        }

        double perDay = finished / (double)WindowDays;
        return new ReadingListForecastResult(nowUtc.AddDays(unreadCount / perDay), missingUnreadCount);
    }

    public static IReadOnlyList<DateTime> LoadFinishedComicTimestamps(PaperbunkrDbContext context, DateTime nowUtc)
    {
        var windowStart = nowUtc.AddDays(-WindowDays);
        return context.ReadingEvents
            .Where(e => e.Kind == ReadingEventKind.Finished && e.ItemType == ReadingItemType.Comic && e.TimestampUtc > windowStart)
            .Select(e => e.TimestampUtc)
            .ToList();
    }

    public static string FormatFinishBy(DateTime finishByUtc, DateTime nowUtc)
    {
        double days = (finishByUtc - nowUtc).TotalDays;
        if (days <= 31)
        {
            int d = Math.Max(1, (int)Math.Ceiling(days));
            if (d < 14)
            {
                return d == 1 ? "~tomorrow" : $"~in {d} days";
            }

            return $"~in {(int)Math.Round(d / 7.0)} weeks";
        }

        return "~" + finishByUtc.ToLocalTime().ToString("MMM yyyy", System.Globalization.CultureInfo.CurrentCulture);
    }
}
