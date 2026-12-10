using System.Globalization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class FollowRules
{
    public static bool Allows(WatchedSeries watched, string? issueNumber)
    {
        if (string.IsNullOrWhiteSpace(watched.StopAfterIssue) || NumberOf(watched.StopAfterIssue) is not double limit)
        {
            return true;
        }

        return NumberOf(issueNumber) is not double n || n <= limit;
    }

    public static IReadOnlyList<WatchedSeries> Apply(PaperbunkrDbContext context)
    {
        var paused = new List<WatchedSeries>();
        var followed = context.WatchedSeries.Where(w => w.WatchFutureReleases && !w.IsPaused).ToList();
        foreach (var watched in followed)
        {
            if (ReachedStop(context, watched))
            {
                Pause(watched, WatchedSeriesPauseReason.StoppedAfter);
                paused.Add(watched);
            }
            else if (watched.PauseWhenEnded && HasEnded(context, watched))
            {
                Pause(watched, WatchedSeriesPauseReason.SeriesEnded);
                paused.Add(watched);
            }
        }

        if (paused.Count > 0)
        {
            context.SaveChanges();
        }

        return paused;
    }

    public static void SetPaused(PaperbunkrDbContext context, int watchedSeriesId, bool paused)
    {
        if (context.WatchedSeries.FirstOrDefault(w => w.Id == watchedSeriesId) is not { } watched)
        {
            return;
        }

        if (paused)
        {
            Pause(watched, WatchedSeriesPauseReason.Manual);
        }
        else
        {
            if (watched.PausedReason == WatchedSeriesPauseReason.StoppedAfter)
            {
                watched.StopAfterIssue = null;
            }
            else if (watched.PausedReason == WatchedSeriesPauseReason.SeriesEnded)
            {
                watched.PauseWhenEnded = false;
            }

            watched.IsPaused = false;
            watched.PausedReason = WatchedSeriesPauseReason.None;
        }

        context.SaveChanges();
    }

    public static void SetStopAfter(PaperbunkrDbContext context, int watchedSeriesId, string? issueNumber)
    {
        if (context.WatchedSeries.FirstOrDefault(w => w.Id == watchedSeriesId) is not { } watched)
        {
            return;
        }

        watched.StopAfterIssue = string.IsNullOrWhiteSpace(issueNumber) ? null : issueNumber.Trim().TrimStart('#');
        if (watched.StopAfterIssue is null && watched.PausedReason == WatchedSeriesPauseReason.StoppedAfter)
        {
            watched.IsPaused = false;
            watched.PausedReason = WatchedSeriesPauseReason.None;
        }

        context.SaveChanges();
    }

    public static void SetPauseWhenEnded(PaperbunkrDbContext context, int watchedSeriesId, bool value)
    {
        if (context.WatchedSeries.FirstOrDefault(w => w.Id == watchedSeriesId) is not { } watched)
        {
            return;
        }

        watched.PauseWhenEnded = value;
        if (!value && watched.PausedReason == WatchedSeriesPauseReason.SeriesEnded)
        {
            watched.IsPaused = false;
            watched.PausedReason = WatchedSeriesPauseReason.None;
        }

        context.SaveChanges();
    }

    public static bool HasEnded(PaperbunkrDbContext context, WatchedSeries watched)
    {
        if (watched.SeriesId is int localId
            && context.Series.Where(s => s.Id == localId).Select(s => (SeriesStatus?)s.Status).FirstOrDefault() is SeriesStatus status
            && status != SeriesStatus.Unknown)
        {
            return status is SeriesStatus.Completed or SeriesStatus.Cancelled;
        }

        string? remote = context.ReleaseSeries
            .Where(m => m.Provider == watched.Provider && m.SeriesId == watched.ExternalVolumeId)
            .Select(m => m.Status).FirstOrDefault();
        return IsEndedStatus(remote);
    }

    public static bool IsEndedStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return false;
        }

        string s = status.ToLowerInvariant();
        return s.Contains("complet") || s.Contains("cancel") || s.Contains("ended") || s.Contains("finished");
    }

    private static bool ReachedStop(PaperbunkrDbContext context, WatchedSeries watched)
    {
        if (string.IsNullOrWhiteSpace(watched.StopAfterIssue))
        {
            return false;
        }

        string stop = watched.StopAfterIssue;
        bool wanted = context.WantedIssues.Where(w => w.WatchedSeriesId == watched.Id).Select(w => w.IssueNumber).AsEnumerable().Any(n => IssueNumbers.Equal(n, stop));
        if (wanted)
        {
            return true;
        }

        return watched.SeriesId is int localId
            && context.Issues.Where(i => i.SeriesId == localId && !i.IsPlaceholder).Select(i => i.Number).AsEnumerable().Any(n => IssueNumbers.Equal(n, stop));
    }

    private static void Pause(WatchedSeries watched, WatchedSeriesPauseReason reason)
    {
        watched.IsPaused = true;
        watched.PausedReason = reason;
    }

    private static double? NumberOf(string? number) =>
        double.TryParse(number?.Trim().TrimStart('#'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : null;
}
