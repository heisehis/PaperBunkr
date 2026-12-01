using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tracking;

public static class TrackerSyncResolver
{
    public static bool RemoteWins(int? localProgress, ReadingStatus localStatus, TrackerRemoteEntry remote)
    {
        int local = localProgress ?? -1;
        int remoteProgress = remote.ChapterProgress ?? -1;

        if (remoteProgress != local)
        {
            return remoteProgress > local;
        }

        return StatusRank(remote.Status) > StatusRank(localStatus);
    }

    public static IReadOnlyList<Issue> ApplyRemote(Series series, TrackerRemoteEntry remote)
    {
        series.ReadingStatus = remote.Status;

        if (remote.ChapterProgress is not int progress)
        {
            return System.Array.Empty<Issue>();
        }

        var newlyRead = new List<Issue>();
        foreach (var issue in series.Issues.Where(i => !i.HasBeenRead()))
        {
            if (issue.NumberSortKey() is not float number || number > progress)
            {
                continue;
            }

            IssueReadStateResolver.MarkAsRead(issue);
            if (issue.HasBeenRead())
            {
                newlyRead.Add(issue);
            }
        }

        return newlyRead;
    }

    private static int StatusRank(ReadingStatus status) => status switch
    {
        ReadingStatus.Completed => 3,
        ReadingStatus.Reading => 2,
        ReadingStatus.ReReading => 2,
        ReadingStatus.Planned => 1,
        ReadingStatus.Paused => 1,
        ReadingStatus.Dropped => 1,
        _ => 0,
    };
}
