using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed record UnresolvedRequest(string Series, string Number, string Reason);

public sealed record ArcRequestResult(int Requested, int AlreadyTracked, IReadOnlyList<UnresolvedRequest> Unresolved);

public static class ArcRequestService
{
    private static readonly TimeSpan StaleCatalog = TimeSpan.FromHours(6);

    public static async Task<ArcRequestResult> RequestMissingAsync(PaperbunkrDbContext context, int readingListId, IComicVineClient? comicVine, CancellationToken cancellationToken,
        Func<ComicProvider, IComicVineClient?>? clientFor = null)
    {
        var list = context.ReadingLists
            .Include(l => l.Items).ThenInclude(i => i.Issue).ThenInclude(i => i!.Series)
            .First(l => l.Id == readingListId);

        if (string.IsNullOrEmpty(list.Source) || string.IsNullOrEmpty(list.ArcId))
        {
            throw new InvalidOperationException("Bulk \"Request missing\" is only available on lists built from a story arc. Request individual items instead.");
        }

        var placeholders = list.Items.Select(i => i.Issue).OfType<Issue>().Where(i => i.IsPlaceholder).ToList();
        return await RequestPlaceholdersAsync(context, placeholders, comicVine, cancellationToken, clientFor).ConfigureAwait(false);
    }

    public static async Task<ArcRequestResult> RequestPlaceholdersAsync(PaperbunkrDbContext context, IReadOnlyList<Issue> placeholders, IComicVineClient? comicVine, CancellationToken cancellationToken,
        Func<ComicProvider, IComicVineClient?>? clientFor = null)
    {
        int requested = 0, already = 0;
        var unresolved = new List<UnresolvedRequest>();

        IComicVineClient? ClientFor(ComicProvider provider) => clientFor?.Invoke(provider) ?? (provider == ComicProvider.ComicVine ? comicVine : null);

        foreach (var group in placeholders.Where(p => p.IsPlaceholder).GroupBy(p => p.SeriesId))
        {
            var series = group.First().Series ?? context.Series.First(s => s.Id == group.Key);
            var items = group.ToList();

            WatchedSeries? watched;
            try
            {
                watched = await ResolveWatchedSeriesAsync(context, series, items, ClientFor, unresolved, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException ex) when (ex.ApiStatusCode is not (100 or 107))
            {
                unresolved.AddRange(items.Select(i => new UnresolvedRequest(series.Name, i.Number ?? "?", ex.Message)));
                continue;
            }

            if (watched is null)
            {
                continue;
            }

            var client = ClientFor(watched.Provider)!;
            var catalog = await EnsureCatalogAsync(context, watched, client, cancellationToken).ConfigureAwait(false);
            bool refreshedForMissing = false;

            foreach (var item in items)
            {
                var entry = catalog.FirstOrDefault(c => IssueNumbers.Equal(c.IssueNumber, item.Number));

                if (entry is null && !refreshedForMissing && IsStale(watched))
                {
                    refreshedForMissing = true;
                    catalog = await RefreshAsync(context, watched, client, cancellationToken).ConfigureAwait(false);
                    entry = catalog.FirstOrDefault(c => IssueNumbers.Equal(c.IssueNumber, item.Number));
                }

                if (entry is null)
                {
                    unresolved.Add(new UnresolvedRequest(series.Name, item.Number ?? "?", $"Issue not found in the {ComicProviderFactory.DisplayName(watched.Provider)} volume \"{watched.Name}\" ({watched.StartYear})."));
                    continue;
                }

                var existing = context.WantedIssues.FirstOrDefault(w => w.Provider == watched.Provider && w.ExternalIssueId == entry.ExternalIssueId);
                if (existing is not null && existing.Status is not (WantedIssueStatus.Failed or WantedIssueStatus.Ignored))
                {
                    already++;
                    continue;
                }

                WantedService.Request(context, watched, entry);
                requested++;
            }
        }

        return new ArcRequestResult(requested, already, unresolved);
    }

    private static async Task<WatchedSeries?> ResolveWatchedSeriesAsync(PaperbunkrDbContext context, Series series, IReadOnlyList<Issue> items,
        Func<ComicProvider, IComicVineClient?> clientFor, List<UnresolvedRequest> unresolved, CancellationToken cancellationToken)
    {
        var existing = context.WatchedSeries.Where(w => w.SeriesId == series.Id).OrderBy(w => w.Provider).FirstOrDefault();
        if (existing is not null)
        {
            if (clientFor(existing.Provider) is null)
            {
                unresolved.AddRange(items.Select(i => new UnresolvedRequest(series.Name, i.Number ?? "?", ComicProviderFactory.MissingCredentialsMessage(existing.Provider))));
                return null;
            }

            return existing;
        }

        var comicVine = clientFor(ComicProvider.ComicVine);
        if (comicVine is null)
        {
            unresolved.AddRange(items.Select(i => new UnresolvedRequest(series.Name, i.Number ?? "?", "This series isn't tracked yet, and matching it needs your ComicVine API key (Preferences → Connections).")));
            return null;
        }

        var volumes = await comicVine.SearchVolumesAsync(series.Name, cancellationToken).ConfigureAwait(false);
        int? year = items.Select(i => i.Year).Where(y => y is > 0).Min();

        var chosen = ChooseVolume(volumes, series.Name, year, out var reason);
        if (chosen is null)
        {
            unresolved.AddRange(items.Select(i => new UnresolvedRequest(series.Name, i.Number ?? "?", reason)));
            return null;
        }

        return WantedService.TrackVolume(context, chosen, series.Id, watchFutureReleases: false, ComicProvider.ComicVine);
    }

    internal static ComicVineVolume? ChooseVolume(IReadOnlyList<ComicVineVolume> volumes, string seriesName, int? year, out string reason)
    {
        var exact = volumes.Where(v => SeriesNames.Same(v.Name, seriesName)).ToList();
        if (exact.Count == 0)
        {
            reason = $"No ComicVine volume named \"{seriesName}\".";
            return null;
        }

        if (exact.Count == 1)
        {
            reason = string.Empty;
            return exact[0];
        }

        if (year is int y)
        {
            var started = exact.Where(v => v.StartYear is int s && s <= y).ToList();
            if (started.Count > 0)
            {
                reason = string.Empty;
                return started.OrderByDescending(v => v.StartYear).ThenByDescending(v => v.CountOfIssues).First();
            }
        }
        else
        {
            var biggest = exact.OrderByDescending(v => v.CountOfIssues).ToList();
            if (biggest[0].CountOfIssues > biggest[1].CountOfIssues)
            {
                reason = string.Empty;
                return biggest[0];
            }
        }

        reason = $"\"{seriesName}\" matches {exact.Count} ComicVine volumes and the year doesn't decide between them - track the right one from its series page.";
        return null;
    }

    private static async Task<List<CatalogIssue>> EnsureCatalogAsync(PaperbunkrDbContext context, WatchedSeries watched, IComicVineClient comicVine, CancellationToken cancellationToken)
    {
        if (watched.LastRefreshedAt is null)
        {
            return await RefreshAsync(context, watched, comicVine, cancellationToken).ConfigureAwait(false);
        }

        return context.CatalogIssues.Where(c => c.WatchedSeriesId == watched.Id).ToList();
    }

    private static async Task<List<CatalogIssue>> RefreshAsync(PaperbunkrDbContext context, WatchedSeries watched, IComicVineClient comicVine, CancellationToken cancellationToken)
    {
        var issues = await comicVine.GetVolumeIssuesAsync(watched.ExternalVolumeId, cancellationToken).ConfigureAwait(false);
        WantedService.RefreshCatalog(context, watched, issues);
        return context.CatalogIssues.Where(c => c.WatchedSeriesId == watched.Id).ToList();
    }

    private static bool IsStale(WatchedSeries watched) =>
        watched.LastRefreshedAt is null || DateTime.UtcNow - watched.LastRefreshedAt.Value > StaleCatalog;
}
