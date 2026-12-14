using Microsoft.EntityFrameworkCore;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Daemon.Indexers;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Daemon.Services;

public sealed class AcquisitionCycle(
    Func<PaperbunkrDbContext> createContext,
    Func<string, string, IIndexerClient> createIndexer,
    Func<string, IComicVineClient> createComicVine,
    IEventPublisher events,
    Func<DateTime>? now = null,
    GrabService? grabService = null,
    Func<MetronAuth, IComicVineClient>? createMetron = null,
    Func<MetronAuth, IPullListSource>? createPullListSource = null,
    Func<string, IPullListSource>? createComicVinePullList = null)
{
    public const string NotConfiguredAlert = "acquisition-not-configured";
    public const string IndexerAlert = "acquisition-indexer";
    public const string ComicVineAlert = "acquisition-comicvine";
    public const string MetronAlert = "acquisition-metron";

    internal const int MaxVolumeRefreshesPerCycle = 15;
    internal const int MaxSearchesPerCycle = 25;
    internal const int MaxCandidatesPerIssue = 10;
    internal static readonly TimeSpan CatalogRefreshAge = TimeSpan.FromHours(12);

    internal static readonly TimeSpan FullCatalogFetchAge = TimeSpan.FromDays(7);

    internal static readonly TimeSpan SweepMargin = TimeSpan.FromMinutes(5);

    private readonly Func<DateTime> _now = now ?? (() => DateTime.UtcNow);

    public int ConsecutiveIndexerFailures { get; private set; }

    public async Task RunAsync(bool manual, CancellationToken cancellationToken)
    {
        using var context = createContext();
        var settings = context.GetOrCreateAcquisitionSettings();

        if (!settings.Enabled)
        {
            if (manual)
            {
                events.Publish(new DaemonAlertEvent(NotConfiguredAlert, DaemonAlertSeverity.Info, "Comic acquisition is turned off", "Turn it on in Preferences → Acquisition."));
            }

            return;
        }

        var prowlarrKey = CredentialStore.Get(context, "Prowlarr", CredentialKind.ApiKey);
        if (string.IsNullOrWhiteSpace(settings.ProwlarrUrl) || string.IsNullOrWhiteSpace(prowlarrKey))
        {
            events.Publish(new DaemonAlertEvent(NotConfiguredAlert, DaemonAlertSeverity.Warning, "Acquisition needs a Prowlarr address and API key", "Add them in Preferences → Acquisition."));
            return;
        }

        events.Publish(new DaemonAlertClearedEvent(NotConfiguredAlert));
        events.Publish(new CycleStartedEvent(manual));

        try
        {
            await RunCoreAsync(context, settings, createIndexer(settings.ProwlarrUrl, prowlarrKey), manual, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (IndexerException ex)
        {
            ConsecutiveIndexerFailures++;
            events.Publish(new DaemonAlertEvent(IndexerAlert, DaemonAlertSeverity.Warning, "Prowlarr couldn't be reached", ex.Message));
            events.Publish(new CycleFailedEvent(ex.Message));
        }
        catch (Exception ex)
        {
            events.Publish(new CycleFailedEvent($"Acquisition failed: {ex.Message}"));
        }
    }

    private async Task RunCoreAsync(PaperbunkrDbContext context, AcquisitionSettings settings, IIndexerClient indexer, bool manual, CancellationToken cancellationToken)
    {
        var today = _now().Date;

        foreach (var closed in WantedService.CloseOwned(context))
        {
            if (grabService is not null)
            {
                await grabService.DiscardIfIncompleteAsync(closed.TorrentHash!, cancellationToken).ConfigureAwait(false);
            }
        }

        await RefreshFollowedVolumesAsync(context, cancellationToken).ConfigureAwait(false);
        await RefreshPullListAsync(context, manual, cancellationToken).ConfigureAwait(false);
        FollowRules.Apply(context);
        WantedService.PromoteFollowedUpcoming(context, today);
        var newReleases = PullListService.PromoteFollowedReleasesDetailed(context, today);
        if (newReleases.Count > 0)
        {
            events.Publish(new NewReleasesEvent(newReleases.Count, newReleases.Take(4).Select(w => $"{w.WatchedSeries?.Name} #{w.IssueNumber}").ToList()));
        }

        var searcher = new ReleaseSearcher(indexer, new ScoringOptions
        {
            MinSizeMb = settings.MinSizeMb,
            MaxSizeMb = settings.MaxSizeMb,
            PreferredGroups = ScoringOptions.SplitList(settings.PreferredReleaseGroups),
            IgnoredWords = ScoringOptions.SplitList(settings.IgnoredWords),
            PreferCbz = settings.PreferCbz,
        }, BlocklistService.Load(context));

        var recheckBefore = manual ? _now().AddMinutes(1) : _now() - TimeSpan.FromMinutes(Math.Max(15, settings.PollIntervalMinutes));
        var due = WantedService.Due(context, today)
            .Include(w => w.WatchedSeries)
            .Where(w => w.LastSearchedAt == null || w.LastSearchedAt < recheckBefore)
            .OrderBy(w => w.LastSearchedAt ?? DateTime.MinValue)
            .ThenBy(w => w.CreatedAt)
            .Take(MaxSearchesPerCycle)
            .ToList();

        int searched = 0, found = 0;
        foreach (var wanted in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            events.Publish(new CycleProgressEvent(searched, due.Count, $"{wanted.WatchedSeries?.Name} #{wanted.IssueNumber}"));

            var query = new IndexerQuery(wanted.WatchedSeries?.Name ?? string.Empty, wanted.IssueNumber, wanted.StoreDate?.Year);
            var results = await searcher.SearchAsync(query, cancellationToken).ConfigureAwait(false);

            var stored = StoreCandidates(context, wanted, results);
            searched++;

            if (settings.AutoGrab && grabService is not null && await TryAutoGrabAsync(stored, settings.AutoGrabMinScore, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            found += stored.Count;
            if (stored.Count > 0)
            {
                events.Publish(new CandidatesFoundEvent(wanted.Id, $"{wanted.WatchedSeries?.Name} #{wanted.IssueNumber}", stored.Count));
            }
        }

        ConsecutiveIndexerFailures = 0;
        events.Publish(new DaemonAlertClearedEvent(IndexerAlert));
        events.Publish(new CycleCompletedEvent(
            searched == 0 ? "Nothing to search for." : $"Searched {searched} issue{(searched == 1 ? "" : "s")}, found {found} candidate{(found == 1 ? "" : "s")}.",
            searched, found));
    }

    private async Task RefreshFollowedVolumesAsync(PaperbunkrDbContext context, CancellationToken cancellationToken)
    {
        var staleBefore = _now() - CatalogRefreshAge;
        var stale = context.WatchedSeries
            .Where(w => w.WatchFutureReleases && !w.IsPaused && (w.LastRefreshedAt == null || w.LastRefreshedAt < staleBefore))
            .OrderBy(w => w.LastRefreshedAt ?? DateTime.MinValue)
            .Take(MaxVolumeRefreshesPerCycle)
            .ToList();

        if (stale.Count == 0)
        {
            return;
        }

        var clients = new Dictionary<ComicProvider, IComicVineClient?>();
        var stopped = new HashSet<ComicProvider>();
        var touched = new HashSet<ComicProvider>();

        var unchanged = await FindUnchangedAsync(context, stale, clients, cancellationToken).ConfigureAwait(false);
        if (unchanged.Count > 0)
        {
            var now = _now();
            foreach (var watched in stale.Where(w => unchanged.Contains(w.Id)))
            {
                watched.LastRefreshedAt = now;
            }

            context.SaveChanges();
        }

        foreach (var watched in stale)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (unchanged.Contains(watched.Id))
            {
                continue;
            }

            var provider = watched.Provider;
            if (stopped.Contains(provider))
            {
                continue;
            }

            if (!clients.TryGetValue(provider, out var client))
            {
                client = clients[provider] = ClientFor(context, provider);
            }

            if (client is null)
            {
                continue;
            }

            touched.Add(provider);
            var name = ComicProviderFactory.DisplayName(provider);
            var alert = provider == ComicProvider.Metron ? MetronAlert : ComicVineAlert;
            try
            {
                var issues = await client.GetVolumeIssuesAsync(watched.ExternalVolumeId, cancellationToken).ConfigureAwait(false);
                WantedService.RefreshCatalog(context, watched, issues);
            }
            catch (ComicVineException ex) when (ex.ApiStatusCode == 100)
            {
                events.Publish(new DaemonAlertEvent(alert, DaemonAlertSeverity.Warning, provider == ComicProvider.Metron ? "Metron rejected your API token or login" : "ComicVine rejected your API key", "Update it in Preferences → Connections."));
                stopped.Add(provider);
            }
            catch (ComicVineException ex)
            {
                events.Publish(new DaemonAlertEvent(alert, DaemonAlertSeverity.Info, $"{name} updates are paused", ex.Message));
                stopped.Add(provider);
            }
        }

        foreach (var provider in touched.Where(p => !stopped.Contains(p)))
        {
            events.Publish(new DaemonAlertClearedEvent(provider == ComicProvider.Metron ? MetronAlert : ComicVineAlert));
        }
    }

    private async Task<HashSet<int>> FindUnchangedAsync(PaperbunkrDbContext context, List<WatchedSeries> due, Dictionary<ComicProvider, IComicVineClient?> clients, CancellationToken cancellationToken)
    {
        var unchanged = new HashSet<int>();
        var fetchedSince = _now() - FullCatalogFetchAge;

        foreach (var group in due.GroupBy(w => w.Provider))
        {
            var candidates = group
                .Where(w => w.LastRefreshedAt is not null && w.LastCatalogFetchAt is not null && w.LastCatalogFetchAt >= fetchedSince)
                .ToList();
            if (candidates.Count < 2)
            {
                continue;
            }

            if (!clients.TryGetValue(group.Key, out var client))
            {
                client = clients[group.Key] = ClientFor(context, group.Key);
            }

            if (client is not ISeriesChangeSource source)
            {
                continue;
            }

            IReadOnlyDictionary<int, DateTime>? changed;
            try
            {
                changed = await source.GetSeriesModifiedSinceAsync(candidates.Min(w => w.LastRefreshedAt!.Value) - SweepMargin, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException)
            {
                continue;
            }

            if (changed is null)
            {
                continue;
            }

            foreach (var watched in candidates)
            {
                if (!changed.TryGetValue(watched.ExternalVolumeId, out var modified) || modified <= watched.LastRefreshedAt!.Value - SweepMargin)
                {
                    unchanged.Add(watched.Id);
                }
            }
        }

        return unchanged;
    }

    private async Task RefreshPullListAsync(PaperbunkrDbContext context, bool manual, CancellationToken cancellationToken)
    {
        if (!PullListService.IsDue(context, _now(), manual))
        {
            return;
        }

        var metron = MetronAuth.Load(context);
        var apiKey = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey);

        IPullListSource source;
        if (metron is not null)
        {
            source = (createPullListSource ?? (a => new MetronClient(a, ComicVineRequestPriority.Low)))(metron);
        }
        else if (!string.IsNullOrWhiteSpace(apiKey))
        {
            source = (createComicVinePullList ?? (k => new ComicVineClient(k, ComicVineRequestPriority.Low)))(apiKey);
        }
        else
        {
            return;
        }

        var provider = source.Kind;
        var name = ComicProviderFactory.DisplayName(provider);
        var alert = provider == ComicProvider.Metron ? MetronAlert : ComicVineAlert;
        try
        {
            await PullListService.RefreshAsync(context, source, _now().Date, cancellationToken).ConfigureAwait(false);
            events.Publish(new DaemonAlertClearedEvent(alert));
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 100)
        {
            events.Publish(new DaemonAlertEvent(alert, DaemonAlertSeverity.Warning, provider == ComicProvider.Metron ? "Metron rejected your API token or login" : "ComicVine rejected your API key", "Update it in Preferences → Connections."));
        }
        catch (ComicVineException ex)
        {
            events.Publish(new DaemonAlertEvent(alert, DaemonAlertSeverity.Info, $"The weekly pull list ({name}) is paused", ex.Message));
        }
    }

    private IComicVineClient? ClientFor(PaperbunkrDbContext context, ComicProvider provider)
    {
        if (provider == ComicProvider.Metron)
        {
            var metron = MetronAuth.Load(context);
            return metron is null ? null : (createMetron ?? (a => new MetronClient(a, ComicVineRequestPriority.Low)))(metron);
        }

        var apiKey = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey);
        return string.IsNullOrWhiteSpace(apiKey) ? null : createComicVine(apiKey);
    }

    private async Task<bool> TryAutoGrabAsync(IReadOnlyList<ReleaseCandidate> candidates, int minScore, CancellationToken cancellationToken)
    {
        var best = candidates.Where(c => !c.IsPack && c.Score >= minScore).OrderByDescending(c => c.Score).FirstOrDefault();
        if (best is null)
        {
            return false;
        }

        var result = await grabService!.GrabAsync(best.Id, automatic: true, cancellationToken).ConfigureAwait(false);
        return result.Success;
    }

    private List<ReleaseCandidate> StoreCandidates(PaperbunkrDbContext context, WantedIssue wanted, IReadOnlyList<ScoredRelease> results)
    {
        var old = context.ReleaseCandidates.Where(c => c.WantedIssueId == wanted.Id).ToList();
        context.ReleaseCandidates.RemoveRange(old);

        var stored = new List<ReleaseCandidate>();
        foreach (var scored in results.Take(MaxCandidatesPerIssue))
        {
            var candidate = new ReleaseCandidate
            {
                WantedIssueId = wanted.Id,
                Title = scored.Release.Title,
                DownloadUrl = scored.Release.DownloadUrl,
                Guid = scored.Release.Guid,
                SizeBytes = scored.Release.SizeBytes,
                Seeders = scored.Release.Seeders,
                Indexer = scored.Release.Indexer,
                Score = scored.Score,
                IsPack = scored.IsPack,
                FoundAt = _now(),
            };
            context.ReleaseCandidates.Add(candidate);
            stored.Add(candidate);
        }

        wanted.LastSearchedAt = _now();
        context.SaveChanges();
        return stored;
    }
}
