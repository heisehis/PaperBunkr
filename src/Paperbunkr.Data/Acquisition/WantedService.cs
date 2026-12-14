using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class WantedService
{
    public static WatchedSeries TrackVolume(PaperbunkrDbContext context, ComicVineVolume volume, int? seriesId, bool watchFutureReleases, ComicProvider provider = ComicProvider.ComicVine)
    {
        var watched = context.WatchedSeries.FirstOrDefault(w => w.Provider == provider && w.ExternalVolumeId == volume.Id);
        if (watched is null)
        {
            watched = new WatchedSeries { Provider = provider, ExternalVolumeId = volume.Id, AddedAt = DateTime.UtcNow };
            context.WatchedSeries.Add(watched);
        }

        watched.Name = volume.Name;
        watched.Publisher = volume.Publisher;
        watched.StartYear = volume.StartYear;
        watched.CoverImageUrl = volume.ImageUrl;
        watched.SeriesId ??= seriesId;
        watched.WatchFutureReleases |= watchFutureReleases;

        context.SaveChanges();
        return watched;
    }

    public static void SetWatchFutureReleases(PaperbunkrDbContext context, int watchedSeriesId, bool watch)
    {
        var watched = context.WatchedSeries.First(w => w.Id == watchedSeriesId);
        watched.WatchFutureReleases = watch;
        context.SaveChanges();
    }

    public static void RefreshCatalog(PaperbunkrDbContext context, WatchedSeries watched, IReadOnlyList<ComicVineIssue> issues)
    {
        var existing = context.CatalogIssues.Where(c => c.WatchedSeriesId == watched.Id).ToDictionary(c => c.ExternalIssueId);

        foreach (var issue in issues)
        {
            if (!existing.TryGetValue(issue.Id, out var row))
            {
                if (context.CatalogIssues.Any(c => c.Provider == watched.Provider && c.ExternalIssueId == issue.Id))
                {
                    continue;
                }

                row = new CatalogIssue { WatchedSeriesId = watched.Id, Provider = watched.Provider, ExternalIssueId = issue.Id };
                context.CatalogIssues.Add(row);
            }

            row.IssueNumber = issue.IssueNumber;
            row.Name = issue.Name;
            row.StoreDate = issue.StoreDate;
            row.CoverDate = issue.CoverDate;
            row.CoverImageUrl = issue.ImageUrl;
        }

        if (string.IsNullOrEmpty(watched.CoverImageUrl))
        {
            watched.CoverImageUrl = issues.Where(i => !string.IsNullOrEmpty(i.ImageUrl))
                .OrderBy(i => i.StoreDate ?? i.CoverDate ?? DateTime.MaxValue).Select(i => i.ImageUrl).FirstOrDefault();
        }

        watched.LastRefreshedAt = DateTime.UtcNow;
        watched.LastCatalogFetchAt = watched.LastRefreshedAt;
        context.SaveChanges();
    }

    public static IReadOnlyList<CatalogIssue> GetMissing(PaperbunkrDbContext context, WatchedSeries watched)
    {
        var owned = OwnedNumbers(context, watched);
        var taken = context.WantedIssues
            .Where(w => w.WatchedSeriesId == watched.Id)
            .Select(w => w.ExternalIssueId)
            .ToHashSet();

        var takenElsewhere = context.WantedIssues
            .Where(w => w.WatchedSeriesId == watched.Id && w.Provider != watched.Provider)
            .Select(w => w.IssueNumber)
            .ToList();

        return context.CatalogIssues
            .Where(c => c.WatchedSeriesId == watched.Id)
            .AsEnumerable()
            .Where(c => !taken.Contains(c.ExternalIssueId) && !owned.Any(n => IssueNumbers.Equal(n, c.IssueNumber)) && !takenElsewhere.Any(n => IssueNumbers.Equal(n, c.IssueNumber)))
            .OrderBy(c => c.StoreDate ?? c.CoverDate ?? DateTime.MaxValue)
            .ThenBy(c => c.IssueNumber, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static WantedIssue Request(PaperbunkrDbContext context, WatchedSeries watched, ComicVineIssue issue)
    {
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Provider == watched.Provider && w.ExternalIssueId == issue.Id);
        if (wanted is null)
        {
            wanted = new WantedIssue
            {
                WatchedSeriesId = watched.Id,
                Provider = watched.Provider,
                ExternalIssueId = issue.Id,
                CreatedAt = DateTime.UtcNow,
            };
            context.WantedIssues.Add(wanted);
        }
        else if (wanted.Status is WantedIssueStatus.Failed or WantedIssueStatus.Ignored)
        {
            wanted.Status = WantedIssueStatus.Wanted;
        }

        wanted.IssueNumber = issue.IssueNumber;
        wanted.Name = issue.Name;
        wanted.StoreDate = issue.StoreDate;
        wanted.CoverImageUrl = issue.ImageUrl;

        context.SaveChanges();
        return wanted;
    }

    public static WantedIssue Request(PaperbunkrDbContext context, WatchedSeries watched, CatalogIssue issue) =>
        Request(context, watched, new ComicVineIssue(issue.ExternalIssueId, issue.IssueNumber, issue.Name, issue.StoreDate, issue.CoverDate, issue.CoverImageUrl, watched.ExternalVolumeId));

    public static WantedIssue? RequestFromRelease(PaperbunkrDbContext context, WatchedSeries watched, PullListRelease release)
    {
        if (OwnedNumbers(context, watched).Any(n => IssueNumbers.Equal(n, release.IssueNumber)))
        {
            return null;
        }

        var sameNumber = context.WantedIssues.Where(w => w.WatchedSeriesId == watched.Id).AsEnumerable().Any(w => IssueNumbers.Equal(w.IssueNumber, release.IssueNumber));
        var sameId = context.WantedIssues.Any(w => w.Provider == release.Provider && w.ExternalIssueId == release.ExternalIssueId);
        if (sameNumber || sameId)
        {
            return null;
        }

        var wanted = new WantedIssue
        {
            WatchedSeriesId = watched.Id,
            Provider = release.Provider,
            ExternalIssueId = release.ExternalIssueId,
            IssueNumber = release.IssueNumber,
            StoreDate = release.StoreDate,
            CoverImageUrl = release.CoverImageUrl,
            CreatedAt = DateTime.UtcNow,
        };
        context.WantedIssues.Add(wanted);
        context.SaveChanges();
        return wanted;
    }

    public static int RequestAllMissing(PaperbunkrDbContext context, WatchedSeries watched)
    {
        var missing = GetMissing(context, watched);
        foreach (var issue in missing)
        {
            Request(context, watched, issue);
        }

        return missing.Count;
    }

    public static WantedIssue Ignore(PaperbunkrDbContext context, WatchedSeries watched, CatalogIssue issue)
    {
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Provider == watched.Provider && w.ExternalIssueId == issue.ExternalIssueId);
        if (wanted is null)
        {
            wanted = new WantedIssue
            {
                WatchedSeriesId = watched.Id,
                Provider = watched.Provider,
                ExternalIssueId = issue.ExternalIssueId,
                IssueNumber = issue.IssueNumber,
                Name = issue.Name,
                StoreDate = issue.StoreDate,
                CoverImageUrl = issue.CoverImageUrl,
                CreatedAt = DateTime.UtcNow,
            };
            context.WantedIssues.Add(wanted);
        }

        wanted.Status = WantedIssueStatus.Ignored;
        context.SaveChanges();
        return wanted;
    }

    public static int PromoteFollowedUpcoming(PaperbunkrDbContext context, DateTime today)
    {
        int requested = 0;
        var followed = context.WatchedSeries.Where(w => w.WatchFutureReleases && !w.IsPaused).ToList();

        foreach (var watched in followed)
        {
            foreach (var issue in GetMissing(context, watched).Where(c => c.StoreDate is DateTime d && d.Date >= today.Date && FollowRules.Allows(watched, c.IssueNumber)))
            {
                Request(context, watched, issue);
                requested++;
            }
        }

        return requested;
    }

    public static IReadOnlyList<WantedIssue> CloseOwned(PaperbunkrDbContext context) => CloseOwnedDetailed(context).InFlight;

    public sealed record OwnedCloseResult(IReadOnlyList<WantedIssue> Closed, IReadOnlyList<WantedIssue> InFlight);

    public static OwnedCloseResult CloseOwnedDetailed(PaperbunkrDbContext context)
    {
        var open = context.WantedIssues.Include(w => w.WatchedSeries)
            .Where(w => w.Status == WantedIssueStatus.Wanted || w.Status == WantedIssueStatus.Snatched
                || w.Status == WantedIssueStatus.Downloading || w.Status == WantedIssueStatus.Failed
                || w.Status == WantedIssueStatus.Ignored)
            .ToList();
        if (open.Count == 0)
        {
            return new OwnedCloseResult(Array.Empty<WantedIssue>(), Array.Empty<WantedIssue>());
        }

        var matcher = new LibraryMatcher(context);
        var seriesByWatched = new Dictionary<int, int?>();
        var closed = new List<WantedIssue>();
        var inFlight = new List<WantedIssue>();
        foreach (var wanted in open)
        {
            int? match = matcher.OwnedIssueByExternalId(wanted.Provider, wanted.ExternalIssueId);
            if (match is null && wanted.WatchedSeries is { } watched)
            {
                if (!seriesByWatched.TryGetValue(watched.Id, out int? localSeries))
                {
                    localSeries = matcher.ResolveSeries(watched.Provider, watched.ExternalVolumeId, watched.Name, watched.StartYear, watched.SeriesId);
                    seriesByWatched[watched.Id] = localSeries;
                    if (localSeries is int link && watched.SeriesId != link)
                    {
                        watched.SeriesId = link;
                    }
                }

                match = localSeries is int seriesId ? matcher.OwnedIssueInSeries(seriesId, wanted.IssueNumber) : null;
            }

            if (match is not int issueId)
            {
                continue;
            }

            bool wasInFlight = wanted.Status is WantedIssueStatus.Snatched or WantedIssueStatus.Downloading;
            wanted.Status = WantedIssueStatus.Imported;
            wanted.IssueId = issueId;
            wanted.ImportedAt ??= DateTime.UtcNow;
            wanted.DownloadProgress = null;
            wanted.FailureReason = null;
            context.ReleaseCandidates.RemoveRange(context.ReleaseCandidates.Where(c => c.WantedIssueId == wanted.Id));
            closed.Add(wanted);
            if (wasInFlight && wanted.TorrentHash is not null)
            {
                inFlight.Add(wanted);
            }
        }

        context.SaveChanges();
        return new OwnedCloseResult(closed, inFlight);
    }

    public static IQueryable<WantedIssue> Upcoming(PaperbunkrDbContext context, DateTime today) =>
        context.WantedIssues.Where(w => w.Status == WantedIssueStatus.Wanted && w.StoreDate != null && w.StoreDate > today.Date);

    public static IQueryable<WantedIssue> Due(PaperbunkrDbContext context, DateTime today) =>
        context.WantedIssues.Where(w => w.Status == WantedIssueStatus.Wanted && (w.StoreDate == null || w.StoreDate <= today.Date));

    private static List<string?> OwnedNumbers(PaperbunkrDbContext context, WatchedSeries watched)
    {
        if (watched.SeriesId is not int seriesId)
        {
            return new List<string?>();
        }

        return context.Issues
            .Where(i => i.SeriesId == seriesId && !i.IsPlaceholder && !i.FileIsMissing)
            .Select(i => i.Number)
            .ToList();
    }
}
