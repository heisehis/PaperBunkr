using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public static class WantedNotices
{
    private static readonly HashSet<string> RaisedKeys = new(StringComparer.Ordinal);
    private static readonly object Gate = new();

    public static Action<ActivityAlert>? Sink { get; set; }

    public static string WeekKey(DateTime utc) =>
        $"wanted-new-releases-{ISOWeek.GetYear(utc)}-W{ISOWeek.GetWeekOfYear(utc).ToString("00", CultureInfo.InvariantCulture)}";

    public static ActivityAlert NewReleases(int count, IReadOnlyList<string> labels, DateTime nowUtc) => new()
    {
        Severity = ActivityAlertSeverity.Info,
        Title = count == 1 ? "1 new release from a series you follow" : $"{count} new releases from series you follow",
        Detail = string.Join(", ", labels) + (count > labels.Count ? $" and {count - labels.Count} more" : string.Empty),
        DedupeKey = WeekKey(nowUtc),
        ActionLabel = "Open Wanted",
        ActionLink = new ActivityLink(ActivityLinkKind.WantedScreen),
    };

    public static ActivityAlert UnfollowedOnMetron(IReadOnlyList<string> names, DateTime nowUtc) => new()
    {
        Severity = ActivityAlertSeverity.Info,
        Title = names.Count == 1 ? $"Unfollowed {names[0]}" : $"Unfollowed {names.Count} series",
        Detail = (names.Count == 1 ? "It was" : string.Join(", ", names.Take(4)) + (names.Count > 4 ? $" and {names.Count - 4} more were" : " were"))
            + " removed from your Metron pull list. Issues already wanted stay in the queue.",
        DedupeKey = $"metron-unfollowed-{nowUtc.Ticks}",
        ActionLabel = "Open Wanted",
        ActionLink = new ActivityLink(ActivityLinkKind.WantedScreen),
    };

    public static bool TryRaiseOncePerWeek(Action<ActivityAlert> raise, ActivityAlert alert)
    {
        lock (Gate)
        {
            if (!RaisedKeys.Add(alert.DedupeKey))
            {
                return false;
            }
        }

        raise(alert);
        return true;
    }

    public static void Raise(ActivityAlert alert) => Sink?.Invoke(alert);

    public static event Action? WantedChanged;

    public static ActivityAlert Acquired(IReadOnlyList<string> labels, int count, DateTime nowUtc) => new()
    {
        Severity = ActivityAlertSeverity.Info,
        Title = count == 1 ? "1 wanted issue is now in your library" : $"{count} wanted issues are now in your library",
        Detail = string.Join(", ", labels) + (count > labels.Count ? $" and {count - labels.Count} more" : string.Empty),
        DedupeKey = $"wanted-acquired-{nowUtc.Ticks}",
        ActionLabel = "Open Wanted",
        ActionLink = new ActivityLink(ActivityLinkKind.WantedScreen),
    };

    public static void RaiseAcquired(IReadOnlyList<Paperbunkr.Data.Entities.WantedIssue> closed, Action<ActivityAlert>? raise = null, bool refreshScreens = true)
    {
        if (closed.Count == 0)
        {
            return;
        }

        var labels = closed.Take(4).Select(w => $"{w.WatchedSeries?.Name} #{w.IssueNumber}").ToList();
        var alert = Acquired(labels, closed.Count, DateTime.UtcNow);
        if (raise is not null)
        {
            raise(alert);
        }
        else
        {
            Raise(alert);
        }

        if (refreshScreens)
        {
            WantedChanged?.Invoke();
        }
    }

    internal static void ResetForTests()
    {
        lock (Gate)
        {
            RaisedKeys.Clear();
        }
    }
}
