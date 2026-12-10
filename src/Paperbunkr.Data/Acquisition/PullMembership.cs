using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed class PullMembership
{
    private readonly HashSet<int> _followedSeries;
    private readonly HashSet<(ComicProvider Provider, int IssueId)> _requested;

    private PullMembership(HashSet<int> followedSeries, HashSet<(ComicProvider, int)> requested)
    {
        _followedSeries = followedSeries;
        _requested = requested;
    }

    public static PullMembership Load(PaperbunkrDbContext context, ComicProvider listProvider)
    {
        var followed = new HashSet<int>();
        foreach (var watched in context.WatchedSeries.AsNoTracking().Where(w => w.WatchFutureReleases && !w.IsPaused).ToList())
        {
            if (PullListService.ListSeriesIdFor(context, watched, listProvider) is int listId)
            {
                followed.Add(listId);
            }
        }

        var requested = context.WantedIssues.AsNoTracking()
            .Where(w => w.Status != WantedIssueStatus.Ignored && w.Status != WantedIssueStatus.Failed)
            .Select(w => new { w.Provider, w.ExternalIssueId })
            .AsEnumerable()
            .Select(w => (w.Provider, w.ExternalIssueId))
            .ToHashSet();

        return new PullMembership(followed, requested);
    }

    public bool IsFollowed(PullListRelease release) => _followedSeries.Contains(release.SeriesId);

    public bool IsRequested(PullListRelease release) => _requested.Contains((release.Provider, release.ExternalIssueId));

    public bool IsOnPull(PullListRelease release) => IsFollowed(release) || IsRequested(release);
}
