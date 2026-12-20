using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class PullListService
{
    public const int DaysBack = 7;
    public const int DaysAhead = 28;

    public const int MaxSeriesLookupsPerRefresh = 150;

    public const int MaxComicVineSeriesLookupsPerRefresh = 40;

    public static readonly TimeSpan RefreshAge = TimeSpan.FromHours(12);

    public static readonly TimeSpan CacheTrustAge = TimeSpan.FromDays(1);

    public static bool CacheCovers(DateTime? refreshedAtUtc, DateTime nowUtc, DateTime today, DateTime from, DateTime to) =>
        refreshedAtUtc is DateTime at
        && nowUtc - at < CacheTrustAge
        && from.Date >= today.Date.AddDays(-DaysBack)
        && to.Date <= today.Date.AddDays(DaysAhead);

    public static bool IsDue(PaperbunkrDbContext context, DateTime nowUtc, bool manual)
    {
        var last = context.GetOrCreateAcquisitionSettings().PullListRefreshedAt;
        return last is null || nowUtc - last.Value >= (manual ? TimeSpan.FromHours(1) : RefreshAge);
    }

    public static async Task<int> RefreshAsync(PaperbunkrDbContext context, IPullListSource source, DateTime today, CancellationToken cancellationToken,
        int? maxSeriesLookups = null)
    {
        var provider = source.Kind;
        int lookupCap = maxSeriesLookups ?? (provider == ComicProvider.ComicVine ? MaxComicVineSeriesLookupsPerRefresh : MaxSeriesLookupsPerRefresh);
        var entries = await source.GetReleasesAsync(today.Date.AddDays(-DaysBack), today.Date.AddDays(DaysAhead), cancellationToken).ConfigureAwait(false);
        Store(context, provider, entries, DateTime.UtcNow);
        context.GetOrCreateAcquisitionSettings().PullListRefreshedAt = DateTime.UtcNow;
        context.SaveChanges();

        await LookUpSeriesAsync(context, source, entries, lookupCap, cancellationToken).ConfigureAwait(false);
        return entries.Count;
    }

    public static readonly DateTime SeriesTypesIntroducedUtc = new(2026, 12, 2, 14, 0, 0, DateTimeKind.Utc);

    public const int MaxConsecutiveLookupFailures = 3;

    public sealed record WeeklyRunResult(bool HasSource, ComicProvider Provider, int Releases, IReadOnlyList<WantedIssue> NewWants)
    {
        public IReadOnlyList<WantedIssue> Acquired { get; init; } = Array.Empty<WantedIssue>();

        public string? SecondaryError { get; init; }
    }

    public static async Task<WeeklyRunResult> RunWeeklyAsync(PaperbunkrDbContext context, IPullListSource? source, DateTime today, CancellationToken cancellationToken,
        IPullListSource? secondary = null)
    {
        if (source is null)
        {
            return new WeeklyRunResult(false, ComicProvider.Metron, 0, Array.Empty<WantedIssue>());
        }

        int releases = await RefreshAsync(context, source, today, cancellationToken).ConfigureAwait(false);
        var (extra, secondaryError) = await RefreshSecondaryAsync(context, source, secondary, today.Date.AddDays(-DaysBack), today.Date.AddDays(DaysAhead), null, cancellationToken).ConfigureAwait(false);
        releases += extra;
        var acquired = WantedService.CloseOwnedDetailed(context).Closed;
        FollowRules.Apply(context);
        var wants = PromoteFollowedReleasesDetailed(context, today);
        FollowRules.Apply(context);
        await ReleasePriceFetcher.FetchAsync(context, source, today.Date.AddDays(-DaysBack), today.Date.AddDays(DaysAhead), cancellationToken).ConfigureAwait(false);
        return new WeeklyRunResult(true, source.Kind, releases, wants) { Acquired = acquired, SecondaryError = secondaryError };
    }

    public const int MaxSeriesLookupsPerWeekFetch = 40;

    public const int MaxPriceLookupsPerWeekFetch = 8;

    public static async Task<int> FetchRangeAsync(PaperbunkrDbContext context, IPullListSource source, DateTime from, DateTime to, CancellationToken cancellationToken,
        int maxSeriesLookups = MaxSeriesLookupsPerWeekFetch, IPullListSource? secondary = null)
    {
        var entries = await source.GetReleasesAsync(from.Date, to.Date, cancellationToken).ConfigureAwait(false);
        Store(context, source.Kind, entries, DateTime.UtcNow, from, to);
        await LookUpSeriesAsync(context, source, entries, maxSeriesLookups, cancellationToken).ConfigureAwait(false);
        var (extra, _) = await RefreshSecondaryAsync(context, source, secondary, from, to, (from, to), cancellationToken).ConfigureAwait(false);
        await ReleasePriceFetcher.FetchAsync(context, source, from, to, cancellationToken, MaxPriceLookupsPerWeekFetch).ConfigureAwait(false);
        return entries.Count + extra;
    }

    private static async Task<(int Count, string? Error)> RefreshSecondaryAsync(PaperbunkrDbContext context, IPullListSource primary, IPullListSource? secondary,
        DateTime from, DateTime to, (DateTime From, DateTime To)? scope, CancellationToken cancellationToken)
    {
        if (secondary is null)
        {
            if (primary.Kind != ComicProvider.VerseDB)
            {
                context.PullListReleases.RemoveRange(context.PullListReleases.Where(r => r.Provider == ComicProvider.VerseDB));
                context.SaveChanges();
            }

            ReleaseSourceStatus.Report(null);
            return (0, null);
        }

        try
        {
            var entries = await secondary.GetReleasesAsync(from.Date, to.Date, cancellationToken).ConfigureAwait(false);
            Store(context, secondary.Kind, entries, DateTime.UtcNow, scope?.From, scope?.To);
            await LookUpSeriesAsync(context, secondary, entries, 0, cancellationToken).ConfigureAwait(false);
            int listed = secondary is VerseDbReleaseSource verseDb ? verseDb.Listed : entries.Count;
            ReleaseSourceStatus.Report(listed == entries.Count
                ? $"VerseDB: {entries.Count} releases"
                : $"VerseDB: {entries.Count} of {listed} listed issues usable");
            return (entries.Count, null);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            ReleaseSourceStatus.Report($"VerseDB failed: {ex.Message}");
            return (0, ex.Message);
        }
    }

    private static async Task LookUpSeriesAsync(PaperbunkrDbContext context, IPullListSource source, IReadOnlyList<PullListEntry> entries, int lookupCap, CancellationToken cancellationToken)
    {
        var provider = source.Kind;
        StoreEmbeddedSeries(context, provider, entries);
        var followedNames = context.WatchedSeries.Where(w => w.WatchFutureReleases && !w.IsPaused).Select(w => w.Name).ToList();
        var cached = context.ReleaseSeries.Where(m => m.Provider == provider).ToDictionary(m => m.SeriesId);
        var now = DateTime.UtcNow;
        var known = cached.Values.Where(m => !(provider == ComicProvider.Metron && m.SeriesType is null && m.Status is null && m.FetchedAt < SeriesTypesIntroducedUtc)
                && now - m.FetchedAt <
                (string.IsNullOrWhiteSpace(m.Publisher) || (provider == ComicProvider.Metron && (m.ComicVineId is null || m.SeriesType is null))
                    ? TimeSpan.FromDays(1) : TimeSpan.FromDays(30)))
            .Select(m => m.SeriesId).ToHashSet();
        var unknown = entries
            .Where(e => e.Series is null)
            .GroupBy(e => e.SeriesId)
            .Where(g => !known.Contains(g.Key))
            .Select(g => (Id: g.Key, Name: g.First().SeriesName))
            .OrderBy(s => cached.ContainsKey(s.Id) ? 1 : 0)
            .ThenBy(s => cached.TryGetValue(s.Id, out var row) ? row.FetchedAt : DateTime.MinValue)
            .ThenByDescending(s => followedNames.Any(n => SeriesNames.Same(n, s.Name)))
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Take(lookupCap)
            .ToList();

        int failuresInARow = 0;
        foreach (var (id, name) in unknown)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PullListSeriesInfo? info;
            try
            {
                info = await source.GetSeriesInfoAsync(id, cancellationToken).ConfigureAwait(false);
                failuresInARow = 0;
            }
            catch (ComicVineException ex) when (ex.ApiStatusCode is 107 or 100)
            {
                break;
            }
            catch (Exception ex) when (ex is ComicVineException or HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                if (++failuresInARow >= MaxConsecutiveLookupFailures)
                {
                    break;
                }

                continue;
            }

            if (!cached.TryGetValue(id, out var row))
            {
                row = new ReleaseSeriesInfo { Provider = provider, SeriesId = id, Name = name };
                context.ReleaseSeries.Add(row);
            }
            row.Name = info?.Name ?? row.Name;
            row.Publisher = info?.Publisher ?? row.Publisher;
            row.YearBegan = info?.YearBegan ?? row.YearBegan;
            row.ComicVineId = info?.ComicVineId ?? row.ComicVineId;
            row.SeriesType = info?.SeriesType ?? row.SeriesType;
            row.Status = info?.Status ?? row.Status;
            row.FetchedAt = now;
            context.SaveChanges();
        }
    }

    private static void StoreEmbeddedSeries(PaperbunkrDbContext context, ComicProvider provider, IReadOnlyList<PullListEntry> entries)
    {
        var embedded = entries.Where(e => e.Series is not null).GroupBy(e => e.SeriesId).Select(g => g.First().Series!).ToList();
        if (embedded.Count == 0)
        {
            return;
        }

        var cached = context.ReleaseSeries.Where(m => m.Provider == provider).ToDictionary(m => m.SeriesId);
        foreach (var info in embedded)
        {
            if (!cached.TryGetValue(info.SeriesId, out var row))
            {
                row = new ReleaseSeriesInfo { Provider = provider, SeriesId = info.SeriesId };
                context.ReleaseSeries.Add(row);
            }

            row.Name = info.Name;
            row.Publisher = info.Publisher ?? row.Publisher;
            row.YearBegan = info.YearBegan ?? row.YearBegan;
            row.SeriesType = info.SeriesType ?? row.SeriesType;
            row.Status = info.Status ?? row.Status;
            row.FetchedAt = DateTime.UtcNow;
        }

        context.SaveChanges();
    }

    public static void Store(PaperbunkrDbContext context, ComicProvider provider, IReadOnlyList<PullListEntry> entries, DateTime nowUtc,
        DateTime? scopeFrom = null, DateTime? scopeTo = null)
    {
        var existing = context.PullListReleases.ToDictionary(r => (r.Provider, r.ExternalIssueId));
        foreach (var entry in entries)
        {
            if (!existing.TryGetValue((provider, entry.IssueId), out var row))
            {
                row = new PullListRelease { Provider = provider, ExternalIssueId = entry.IssueId };
                context.PullListReleases.Add(row);
                existing[(provider, entry.IssueId)] = row;
            }

            row.SeriesId = entry.SeriesId;
            row.SeriesName = entry.SeriesName;
            row.IssueNumber = entry.IssueNumber;
            row.StoreDate = entry.StoreDate;
            row.CoverDate = entry.CoverDate;
            row.FocDate = entry.FocDate;
            row.CoverImageUrl = entry.ImageUrl;
            row.FetchedAt = nowUtc;
        }

        var fetched = entries.Select(e => e.IssueId).ToHashSet();

        bool InScope(PullListRelease r) => scopeFrom is null || scopeTo is null || (r.StoreDate >= scopeFrom.Value.Date && r.StoreDate <= scopeTo.Value.Date);
        foreach (var stale in existing.Values.Where(r => r.Provider == provider
                     ? !fetched.Contains(r.ExternalIssueId) && InScope(r)
                     : provider != ComicProvider.VerseDB && r.Provider != ComicProvider.VerseDB).ToList())
        {
            context.PullListReleases.Remove(stale);
        }

        context.SaveChanges();
    }

    public static ComicProvider ListProvider(PaperbunkrDbContext context) =>
        context.PullListReleases.Where(r => r.Provider != ComicProvider.VerseDB).Select(r => (ComicProvider?)r.Provider).FirstOrDefault()
        ?? (context.PullListReleases.Any() ? ComicProvider.VerseDB : ComicProvider.Metron);

    public static IReadOnlyDictionary<int, string> CachedCovers(PaperbunkrDbContext context, IEnumerable<int> seriesIds)
    {
        var ids = seriesIds.Distinct().ToList();
        return context.PullListReleases
            .Where(r => r.Provider == ComicProvider.Metron && ids.Contains(r.SeriesId) && r.CoverImageUrl != null)
            .OrderByDescending(r => r.StoreDate)
            .AsEnumerable()
            .GroupBy(r => r.SeriesId)
            .ToDictionary(g => g.Key, g => g.First().CoverImageUrl!);
    }

    public static int? ListSeriesIdFor(PaperbunkrDbContext context, WatchedSeries watched, ComicProvider listProvider)
    {
        if (watched.Provider == listProvider)
        {
            return watched.ExternalVolumeId;
        }

        if (listProvider == ComicProvider.Metron && watched.Provider == ComicProvider.ComicVine)
        {
            return context.ReleaseSeries.Where(m => m.Provider == ComicProvider.Metron && m.ComicVineId == watched.ExternalVolumeId).Select(m => (int?)m.SeriesId).FirstOrDefault();
        }

        return null;
    }

    public static ComicProvider ProviderFor(PullListRelease release, ComicProvider listProvider) =>
        release.Provider == ComicProvider.VerseDB ? ComicProvider.VerseDB : listProvider;

    public static int PromoteFollowedReleases(PaperbunkrDbContext context, DateTime today) => PromoteFollowedReleasesDetailed(context, today).Count;

    public static IReadOnlyList<WantedIssue> PromoteFollowedReleasesDetailed(PaperbunkrDbContext context, DateTime today)
    {
        var created = new List<WantedIssue>();
        var followed = context.WatchedSeries.Where(w => w.WatchFutureReleases && !w.IsPaused).ToList();
        var upcoming = context.PullListReleases.Where(r => r.StoreDate >= today.Date && !r.IsHidden).ToList();
        var listProvider = ListProvider(context);

        foreach (var merged in ReleaseMerge.Collapse(upcoming))
        {
            var match = new[] { merged.Release, merged.Twin }
                .Where(r => r is not null)
                .SelectMany(r => followed
                    .Where(w => ListSeriesIdFor(context, w, ProviderFor(r!, listProvider)) == r!.SeriesId && FollowRules.Allows(w, r.IssueNumber))
                    .Select(w => (Watched: w, Release: r!)))
                .FirstOrDefault();
            if (match.Watched is null)
            {
                continue;
            }

            if (merged.Twin is { } twin && context.WantedIssues.Any(w =>
                    (w.Provider == merged.Release.Provider && w.ExternalIssueId == merged.Release.ExternalIssueId)
                    || (w.Provider == twin.Provider && w.ExternalIssueId == twin.ExternalIssueId)))
            {
                continue;
            }

            if (WantedService.RequestFromRelease(context, match.Watched, match.Release) is { } wanted)
            {
                wanted.WatchedSeries = match.Watched;
                created.Add(wanted);
            }
        }

        return created;
    }
}
