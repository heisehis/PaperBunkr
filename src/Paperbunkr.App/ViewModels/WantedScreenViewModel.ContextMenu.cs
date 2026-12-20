using System.Collections.Generic;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;

namespace Paperbunkr.App.ViewModels;

public sealed partial class WantedScreenViewModel : IContextMenuProvider, IContextMenuHeadingProvider
{
    public IReadOnlyList<ContextMenuEntry>? BuildContextMenu(object? target) => target switch
    {
        ReleaseRowViewModel release => ReleaseMenu(release),
        QueueIssueViewModel issue => IssueMenu(issue),
        QueueGroupViewModel group => GroupMenu(group),
        WatchedSeriesRowViewModel series => SeriesMenu(series),
        _ => null,
    };

    public ContextMenuHeading? BuildContextMenuHeading(object? target) => target switch
    {
        ReleaseRowViewModel release => new ContextMenuHeading(release.Cover.Image, release.Title, string.IsNullOrEmpty(release.Subtitle) ? "Release" : release.Subtitle),
        QueueIssueViewModel issue => new ContextMenuHeading(issue.Cover.Image, issue.Title, issue.StageLabel),
        QueueGroupViewModel group => new ContextMenuHeading(group.Cover.Image, group.Name, group.Subtitle!),
        WatchedSeriesRowViewModel series => new ContextMenuHeading(series.Cover.Image, series.Name, series.IsTrackedOnly ? "Tracked only" : "Following"),
        _ => null,
    };

    private IReadOnlyList<ContextMenuEntry> SeriesMenu(WatchedSeriesRowViewModel row)
    {
        var entries = new List<ContextMenuEntry>
        {
            ContextMenuEntry.Item("Following", ToggleFollowCommand, row, Symbol.Heart, isChecked: row.WatchFutureReleases),
        };
        if (row.WatchFutureReleases)
        {
            entries.Add(ContextMenuEntry.Item(row.IsPaused ? "Resume" : "Pause", TogglePauseCommand, row, row.IsPaused ? Symbol.Play : Symbol.Pause));
            entries.Add(ContextMenuEntry.Item(row.StopAfterIssue is null ? "Stop after issue…" : $"Stop after issue… (#{row.StopAfterIssue})", EditStopAfterCommand, row, Symbol.Stop));
            entries.Add(ContextMenuEntry.Item("Pause when it ends", TogglePauseWhenEndedCommand, row, Symbol.Clock, isChecked: row.PauseWhenEnded));
        }

        entries.Add(ContextMenuEntry.Separator);
        if (row.CanOpen)
        {
            entries.Add(ContextMenuEntry.Item("Open series", OpenSeriesCommand, row, Symbol.Open));
        }

        entries.Add(ContextMenuEntry.Item("Stop tracking", UntrackSeriesCommand, row, Symbol.Delete, isDanger: true));
        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> ReleaseMenu(ReleaseRowViewModel row)
    {
        var entries = new List<ContextMenuEntry>();
        if (row.CanRequest)
        {
            entries.Add(ContextMenuEntry.Item("Request this issue", RequestReleaseCommand, row, Symbol.Add));
        }

        if (row.CanFollow)
        {
            entries.Add(ContextMenuEntry.Item("Follow this series", FollowReleaseSeriesCommand, row, Symbol.Heart));
        }

        if (row.CanHide)
        {
            entries.Add(ContextMenuEntry.Item("Hide from the list", HideReleaseCommand, row, Symbol.EyeOff));
        }

        if (row.IsHidden)
        {
            entries.Add(ContextMenuEntry.Item("Restore to the list", RestoreReleaseCommand, row, Symbol.Eye));
        }

        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> IssueMenu(QueueIssueViewModel issue)
    {
        var entries = new List<ContextMenuEntry>();
        if (issue.Stage == QueueStage.Wanted && issue.Candidates.Count > 0)
        {
            entries.Add(ContextMenuEntry.Item(issue.IsExpanded ? "Hide candidates" : $"Show {issue.CandidateText}", ToggleCandidatesCommand, issue, Symbol.ArrowDownload));
        }

        if (issue.IsFailed)
        {
            entries.Add(ContextMenuEntry.Item("Try again", RetryDownloadCommand, issue, Symbol.ArrowClockwise));
        }

        if (issue.CanEdit)
        {
            entries.Add(ContextMenuEntry.Item("I have this", IgnoreCommand, issue, Symbol.Checkmark));
            entries.Add(ContextMenuEntry.Item("Stop wanting this", RemoveCommand, issue, Symbol.Delete, isDanger: true));
        }

        if (issue.IsDownloading)
        {
            entries.Add(ContextMenuEntry.Item("Cancel download", CancelDownloadCommand, issue, Symbol.Dismiss, isDanger: true));
        }

        if (issue.IsArrived && issue.LibraryIssueId is not null)
        {
            entries.Add(ContextMenuEntry.Item("Read", ReadArrivedCommand, issue, Symbol.BookOpen));
        }

        if (issue.IsIgnored)
        {
            entries.Add(ContextMenuEntry.Item("Want this again", WantAgainCommand, issue, Symbol.ArrowUndo));
            entries.Add(ContextMenuEntry.Item("Stop wanting this", RemoveCommand, issue, Symbol.Delete, isDanger: true));
        }

        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> GroupMenu(QueueGroupViewModel group)
    {
        var entries = new List<ContextMenuEntry> { ContextMenuEntry.Item(group.IsExpanded ? "Collapse" : "Expand", ToggleGroupCommand, group) };
        if (group.CanBulk)
        {
            entries.Add(ContextMenuEntry.Item("I have all of these", IgnoreGroupCommand, group, Symbol.Checkmark));
            entries.Add(ContextMenuEntry.Item("Stop wanting all of these", RemoveGroupCommand, group, Symbol.Delete, isDanger: true));
        }

        return entries;
    }
}
