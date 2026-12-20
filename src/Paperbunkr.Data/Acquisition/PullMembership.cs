using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed class PullMembership
{
    private readonly HashSet<(ComicProvider Provider, int SeriesId)> _followedSeries;
    private readonly HashSet<(ComicProvider Provider, int IssueId)> _requested;

    private PullMembership(HashSet<(ComicProvider, int)> followedSeries, HashSet<(ComicProvider, int)> requested)
    {
        _followedSeries = followedSeries;
        _requested = requested;
    }

    public static PullMembership Load(PaperbunkrDbContext context, ComicProvider listProvider)
    {
        var followed = new HashSet<(ComicProvider, int)>();
        foreach (var watched in context.WatchedSeries.AsNoTracking().Where(w => w.WatchFutureReleases && !w.IsPaused).ToList())
        {
            foreach (var provider in new[] { listProvider, ComicProvider.VerseDB }.Distinct())
            {
                if (PullListService.ListSeriesIdFor(context, watched, provider) is int listId)
                {
                    followed.Add((provider, listId));
                }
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

    public bool IsFollowed(PullListRelease release) => _followedSeries.Contains((release.Provider, release.SeriesId));

    public bool IsRequested(PullListRelease release) => _requested.Contains((release.Provider, release.ExternalIssueId));

    public bool IsOnPull(PullListRelease release) => IsFollowed(release) || IsRequested(release);
}
