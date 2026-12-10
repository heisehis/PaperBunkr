using System.Collections.Generic;
using Paperbunkr.App.ContextMenus;

namespace Paperbunkr.App.ViewModels;

public sealed partial class WantedScreenViewModel : IContextMenuProvider
{
    public IReadOnlyList<ContextMenuEntry>? BuildContextMenu(object? target) => target switch
    {
        ReleaseRowViewModel release => ReleaseMenu(release),
        QueueIssueViewModel issue => IssueMenu(issue),
        QueueGroupViewModel group => GroupMenu(group),
        WatchedSeriesRowViewModel series => SeriesMenu(series),
        _ => null,
    };

    private IReadOnlyList<ContextMenuEntry> SeriesMenu(WatchedSeriesRowViewModel row)
    {
        var entries = new List<ContextMenuEntry>
        {
            ContextMenuEntry.Item("Following", ToggleFollowCommand, row, isChecked: row.WatchFutureReleases),
        };
        if (row.WatchFutureReleases)
        {
            entries.Add(ContextMenuEntry.Item(row.IsPaused ? "Resume" : "Pause", TogglePauseCommand, row));
            entries.Add(ContextMenuEntry.Item(row.StopAfterIssue is null ? "Stop after issue…" : $"Stop after issue… (#{row.StopAfterIssue})", StopAfterCommand, row));
            entries.Add(ContextMenuEntry.Item("Pause when it ends", TogglePauseWhenEndedCommand, row, isChecked: row.PauseWhenEnded));
        }

        entries.Add(ContextMenuEntry.Separator);
        if (row.CanOpen)
        {
            entries.Add(ContextMenuEntry.Item("Open series", OpenSeriesCommand, row));
        }

        entries.Add(ContextMenuEntry.Item("Stop tracking", UntrackSeriesCommand, row, isDanger: true));
        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> ReleaseMenu(ReleaseRowViewModel row)
    {
        var entries = new List<ContextMenuEntry>();
        if (row.CanRequest)
        {
            entries.Add(ContextMenuEntry.Item("Request this issue", RequestReleaseCommand, row));
        }

        if (row.CanFollow)
        {
            entries.Add(ContextMenuEntry.Item("Follow this series", FollowReleaseSeriesCommand, row));
        }

        if (row.CanHide)
        {
            entries.Add(ContextMenuEntry.Item("Hide from the list", HideReleaseCommand, row));
        }

        if (row.IsHidden)
        {
            entries.Add(ContextMenuEntry.Item("Restore to the list", RestoreReleaseCommand, row));
        }

        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> IssueMenu(QueueIssueViewModel issue)
    {
        var entries = new List<ContextMenuEntry>();
        if (issue.Stage == QueueStage.Wanted && issue.Candidates.Count > 0)
        {
            entries.Add(ContextMenuEntry.Item(issue.IsExpanded ? "Hide candidates" : $"Show {issue.CandidateText}", ToggleCandidatesCommand, issue));
        }

        if (issue.IsFailed)
        {
            entries.Add(ContextMenuEntry.Item("Try again", RetryDownloadCommand, issue));
        }

        if (issue.CanEdit)
        {
            entries.Add(ContextMenuEntry.Item("I have this", IgnoreCommand, issue));
            entries.Add(ContextMenuEntry.Item("Stop wanting this", RemoveCommand, issue, isDanger: true));
        }

        if (issue.IsDownloading)
        {
            entries.Add(ContextMenuEntry.Item("Cancel download", CancelDownloadCommand, issue, isDanger: true));
        }

        if (issue.IsArrived && issue.LibraryIssueId is not null)
        {
            entries.Add(ContextMenuEntry.Item("Read", ReadArrivedCommand, issue));
        }

        if (issue.IsIgnored)
        {
            entries.Add(ContextMenuEntry.Item("Want this again", WantAgainCommand, issue));
            entries.Add(ContextMenuEntry.Item("Stop wanting this", RemoveCommand, issue, isDanger: true));
        }

        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> GroupMenu(QueueGroupViewModel group)
    {
        var entries = new List<ContextMenuEntry> { ContextMenuEntry.Item(group.IsExpanded ? "Collapse" : "Expand", ToggleGroupCommand, group) };
        if (group.CanBulk)
        {
            entries.Add(ContextMenuEntry.Item("I have all of these", IgnoreGroupCommand, group));
            entries.Add(ContextMenuEntry.Item("Stop wanting all of these", RemoveGroupCommand, group, isDanger: true));
        }

        return entries;
    }
}
