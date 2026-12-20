using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Scraper;

public sealed class ScrapeCoordinator(
    NativePluginModalHostViewModel modalHost,
    Func<PaperbunkrDbContext> createContext,
    IActivityService activity,
    Action<int> enqueueWriteBack,
    Func<ComicProvider, ComicVineRequestPriority, IScrapeComicVine?>? createComicVine = null,
    Func<int, string?>? getCoverPath = null)
{
    private readonly Func<ComicProvider, ComicVineRequestPriority, IScrapeComicVine?> _createComicVine = createComicVine ?? CreateDefaultComicVine(createContext);
    private readonly Func<int, string?> _getCoverPath = getCoverPath ?? (issueId => ResolveScrapeCoverPath(issueId, createContext));

    public static Func<ComicProvider, ComicVineRequestPriority, IScrapeComicVine?> CreateDefaultComicVine(Func<PaperbunkrDbContext> createContext) => (provider, priority) =>
    {
        using var context = createContext();
        if (provider == ComicProvider.VerseDB)
        {
            var verseDb = VerseDbClient.FromContext(context);
            return verseDb is null ? null : new VerseDbScrapeAdapter(verseDb);
        }

        var client = ComicProviderFactory.Create(context, provider, priority);
        return client is null ? null : new ScrapeComicVineAdapter(client, client, Paperbunkr.Data.ComicVine.Caching.ProviderCache.Shared, searchVolumesFirst: true);
    };

    internal static ComicProvider StartingProvider(IReadOnlyList<Issue> books, ComicProvider fallback)
    {
        var counts = books.Where(b => b.MetadataSource is not null).GroupBy(b => b.MetadataSource!.Value).Select(g => (Provider: g.Key, Count: g.Count())).ToList();
        if (counts.Count == 0)
        {
            return fallback;
        }

        int best = counts.Max(c => c.Count);
        var leaders = counts.Where(c => c.Count == best).Select(c => c.Provider).ToList();
        return leaders.Contains(fallback) ? fallback : leaders[0];
    }

    public const string NoKeyMessage = "Add your ComicVine API key under Preferences → Connections first.";

    public async Task<string> ScrapeIssuesAsync(IReadOnlyList<int> issueIds, bool isInteractive = true, CancellationToken cancellationToken = default, IActivityJobHandle? existingJob = null,
        string jobKind = "Selection", ScrapeJobRecord? resuming = null)
    {
        var (books, settings, identityBefore) = await Task.Run(() =>
        {
            using var context = createContext();
            var loaded = context.Issues.Include(i => i.Series).Where(i => issueIds.Contains(i.Id)).ToList();
            return (loaded, ScrapeSettings.Load(context), ReadingListHealingCoordinator.Capture(context, loaded.Select(i => i.Id), includeSeriesIssues: true));
        }, cancellationToken);

        string? RecheckChangedIdentities()
        {
            using var context = createContext();
            var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
            var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
            if (changed.Count == 0)
            {
                return null;
            }

            return ReadingListHealingCoordinator.Summary(ReadingListHealingCoordinator.Recheck(createContext, changed));
        }

        var provider = StartingProvider(books, settings.DefaultProvider);
        if (!isInteractive && provider == ComicProvider.VerseDB)
        {
            provider = settings.DefaultProvider;
        }
        var priority = isInteractive ? ComicVineRequestPriority.High : ComicVineRequestPriority.Low;
        var comicVine = _createComicVine(provider, priority);
        if (comicVine is null)
        {
            return provider == ComicProvider.ComicVine ? NoKeyMessage : ComicProviderFactory.MissingCredentialsMessage(provider);
        }

        if (books.Count == 0)
        {
            return "Nothing to scrape.";
        }

        var orchestrator = new ScrapeOrchestrator(comicVine, new ComicVineMatchMemory(createContext, provider), settings, provider,
            switchTo => _createComicVine(switchTo, priority) is { } source ? (source, new ComicVineMatchMemory(createContext, switchTo)) : null,
            getCoverPath: _getCoverPath)
        {
            SecondaryDetails = CreateSecondaryDetails(settings, priority),
            ProviderBridge = CreateProviderBridge(provider, priority),
        };
        string? jobTitle = existingJob is null && books.Count == 1
            ? $"Scraping {await ScrapeOrchestrator.ResolveBookLabelAsync(books[0], createContext, cancellationToken).ConfigureAwait(true)}"
            : null;
        using var owned = existingJob is null
            ? activity.StartJob(ActivityJobKind.Scrape, jobTitle ?? $"Scraping {books.Count} comics",
                cancellable: true, trigger: isInteractive ? ActivityTrigger.Manual : ActivityTrigger.Scheduled,
                startQueued: HeavyJobLane.Shared.WouldWait)
            : null;
        var job = existingJob ?? owned!;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, job.CancellationToken);

        using var pauseWatch = new Timer(_ =>
        {
            if (ComicVineHttp.Handler.PausedUntil is { } until)
            {
                job.Report($"ComicVine asked Paperbunkr to slow down - continuing at {until.ToLocalTime():t}.");
            }
        }, null, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5));

        var jobStore = ScrapeJobStore.Shared;
        ScrapeJobRecord? record = resuming;
        if (record is null && jobStore is not null && books.Count >= ScrapeJobStore.MinimumBooks)
        {
            record = new ScrapeJobRecord { Kind = jobKind, Interactive = isInteractive, Total = books.Count, Pending = books.Select(b => b.Id).ToList() };
            jobStore.Save(record);
        }

        var bookOrder = books.Select(b => b.Id).ToList();
        var runStarted = DateTime.UtcNow;
        var summaryChoice = ScrapeSummaryChoice.Done;
        int doneBefore = resuming?.Done ?? 0;
        bool preview = isInteractive && settings.PreviewChanges && books.Count > 1;

        ScrapeUndoBatch? undo = null;
        if (ScrapeUndoStore.Shared is not null)
        {
            using var undoContext = createContext();
            undo = ScrapeUndoStore.Capture(undoContext, bookOrder, books.Count == 1 ? jobTitle ?? "1 comic" : $"{books.Count} comics");
        }
        void NoteProgress(ScrapePhase phase, int index)
        {
            if (record is null || jobStore is null || phase == ScrapePhase.Reviewing)
            {
                return;
            }

            int finished = Math.Clamp(index - 1, 0, bookOrder.Count);
            record.Pending = bookOrder.Skip(finished).ToList();
            record.Done = Math.Min(doneBefore + finished, record.Total);
            if (finished % 5 == 0)
            {
                jobStore.Save(record);
            }
        }

        ScrapeBatchResult result;
        try
        {
            using var laneSlot = HeavyJobLane.Activate(await HeavyJobLane.Shared.EnterAsync(isInteractive, linked.Token));
            owned?.Begin();

            if (!isInteractive)
            {
                result = await Task.Run(() => orchestrator.ScrapeAsync(books, isInteractive: false, interactiveReview: null, createContext, linked.Token,
                    onProgress: (phase, total, index, issue, bookLabel) =>
                    {
                        NoteProgress(phase, index);
                        job.Report(index, total, bookLabel);
                    }), linked.Token).ConfigureAwait(false);
            }
            else
            {
                orchestrator.DryRun = preview;
                var coverSelectionMemory = new Dictionary<string, string>(StringComparer.Ordinal);
                var header = new ScrapeBatchHeaderViewModel(books.Count, linked.Cancel, orchestrator.Pause, orchestrator.Resume);
                orchestrator.OutcomeRecorded = header.RecordOutcome;
                orchestrator.BookDeferred = _ => header.RecordDeferred();
                var timing = new ScrapeTiming();
                using (var batch = modalHost.BeginBatch(new ScrapeBatchHeaderView { DataContext = header }))
                {
                    result = await Task.Run(() => orchestrator.ScrapeWithMatchAsync(
                        books,
                        isInteractive: true,
                        (label, query, candidates, search, ct) => timing.WithUserAsync(() => ShowMatchReviewAsync(orchestrator, settings, label, query, candidates, search, coverSelectionMemory)),
                        createContext,
                        linked.Token,
                        onProgress: (phase, total, index, issue, bookLabel) =>
                        {
                            timing.BookStarted(bookLabel);
                            NoteProgress(phase, index);
                            header.ReportProgress(phase, total, index, bookLabel, ThumbnailBytes(issue));
                            job.Report(index, total, bookLabel);
                        },
                        interactiveIssueReview: (label, volume, issues, autoMatched, ct) => timing.WithUserAsync(() => ShowIssueReviewAsync(orchestrator, settings, label, issues, autoMatched, coverSelectionMemory))), linked.Token).ConfigureAwait(false);
                }

                DiagnosticsService.LogMilestone(timing.Summary());

            }

            ScrapeOrchestrator? fallback;
            (result, fallback) = await FallBackToComicVineAsync(result, books, orchestrator.Provider, settings, preview, priority, linked.Token).ConfigureAwait(false);

            if (preview)
            {
                result = await ApplyPreviewedAsync(result, orchestrator, fallback, linked.Token).ConfigureAwait(false);
            }

            if (isInteractive)
            {
                summaryChoice = await ShowBatchSummaryAsync(result, DateTime.UtcNow - runStarted, canUndo: undo is not null).ConfigureAwait(false);
            }
        }
        catch (ComicVineException ex) when (ScrapeOrchestrator.IsCredentialFailure(ex))
        {
            if (record is not null)
            {
                jobStore!.Save(record);
            }

            string? healing = RecheckChangedIdentities();
            string refused = $"{ex.Message} The scrape stopped; nothing more was changed." + (healing is null ? string.Empty : $" {healing}");
            owned?.Fail(refused, new ActivityLink(ActivityLinkKind.Preferences, "Connections"));
            return refused;
        }
        catch (OperationCanceledException)
        {
            if (record is not null)
            {
                jobStore!.Save(record);
            }

            if (undo is not null)
            {
                ScrapeUndoStore.Shared!.Save(undo, bookOrder);
            }

            string? healing = RecheckChangedIdentities();
            string cancelled = (record is null ? "Scrape cancelled." : $"Scrape cancelled - {record.Pending.Count} comics left, resume it from Preferences → Organize & scrape.")
                + (healing is null ? string.Empty : $" {healing}");
            owned?.Fail(cancelled);
            return cancelled;
        }

        if (record is not null)
        {
            jobStore!.Delete(record.Id);
        }

        UpdateReviewQueue(result, isInteractive);
        ScrapeDecisionHistory.Shared?.Flush();
        if (undo is not null)
        {
            ScrapeUndoStore.Shared!.Save(undo, result.Outcomes.Where(o => o.Kind == ScrapeOutcomeKind.Applied).Select(o => o.IssueId));
        }

        string? undone = summaryChoice.Kind == ScrapeSummaryChoiceKind.Undo && undo is not null ? UndoBatch(undo) : null;

        string? healingSummary = RecheckChangedIdentities();

        foreach (var id in books.Select(b => b.Id))
        {
            enqueueWriteBack(id);
        }

        var appliedIds = result.Outcomes.Where(o => o.Kind == ScrapeOutcomeKind.Applied).Select(o => o.IssueId).ToHashSet();
        if (appliedIds.Count > 0)
        {
            LibraryEvents.Default.Raise(new ScrapeCompletedEvent(books.Where(b => appliedIds.Contains(b.Id)).Select(b => b.SeriesId).Distinct().ToList()));
        }

        var parts = new List<string> { $"Applied a {ComicProviderFactory.DisplayName(orchestrator.Provider)} match to {result.Applied} of {books.Count} comic{(books.Count == 1 ? string.Empty : "s")}." };
        if (result.SkippedByUser > 0) parts.Add($"{result.SkippedByUser} skipped.");
        if (result.NoMatchFound > 0) parts.Add($"{result.NoMatchFound} no match found.");
        if (result.Failed > 0) parts.Add($"{result.Failed} failed.");
        if (orchestrator.BridgeLinked > 0)
        {
            parts.Add($"Linked {orchestrator.BridgeLinked} VerseDB comic{(orchestrator.BridgeLinked == 1 ? string.Empty : "s")} to Metron by barcode.");
            int autoLinked = await Task.Run(() =>
            {
                using var linkContext = createContext();
                return ContinuityUniverseAutoLinker.Run(linkContext).Count;
            }).ConfigureAwait(true);
            if (autoLinked > 0)
            {
                parts.Add($"{autoLinked} universe link{(autoLinked == 1 ? string.Empty : "s")} made automatically - review them on the Continuity screen.");
            }
        }
        if (result.Applied > 0)
        {
            using var settingsContext = createContext();
            var app = settingsContext.GetOrCreateAppSettings();
            if (!app.WriteMetadataToFiles)
            {
                parts.Add("Not written into the comic files - turn on Preferences → Advanced → Comic file metadata.");
            }
            else if (!app.WriteMetadataAutomatically)
            {
                parts.Add("Not written into the comic files yet - use Write Now… under Preferences → Advanced, or turn on automatic writing.");
            }
            else
            {
                parts.Add("Writing ComicInfo.xml into the comic files now - a second notice follows when that finishes.");
            }
        }

        if (healingSummary is not null)
        {
            parts.Add(healingSummary);
        }

        if (undone is not null)
        {
            parts.Add(undone);
        }

        var summary = string.Join(" ", parts);
        owned?.Succeed(summary, itemsProcessed: result.Applied, itemsFailed: result.Failed);
        if (summaryChoice.Kind == ScrapeSummaryChoiceKind.Review && summaryChoice.IssueIds.Count > 0)
        {
            string again = await ScrapeIssuesAsync(summaryChoice.IssueIds, isInteractive: true, cancellationToken).ConfigureAwait(false);
            return $"{summary} {again}";
        }

        return summary;
    }

    private async Task<(ScrapeBatchResult Result, ScrapeOrchestrator? Fallback)> FallBackToComicVineAsync(ScrapeBatchResult result, IReadOnlyList<Issue> books, ComicProvider provider,
        ScrapeSettings settings, bool dryRun, ComicVineRequestPriority priority, CancellationToken cancellationToken)
    {
        if (provider != ComicProvider.Metron || !settings.FallBackToComicVine)
        {
            return (result, null);
        }

        var retry = result.Outcomes
            .Where(o => o.Kind == ScrapeOutcomeKind.NoMatchFound && o.Reason is not ("Permanently skipped" or "No series name on file"))
            .Select(o => o.IssueId)
            .ToHashSet();
        if (retry.Count == 0 || _createComicVine(ComicProvider.ComicVine, priority) is not { } comicVine)
        {
            return (result, null);
        }

        ScrapeSettings fallbackSettings;
        using (var context = createContext())
        {
            fallbackSettings = ScrapeSettings.Load(context);
        }

        fallbackSettings.AutoChooseTopMatch = true;
        var fallback = new ScrapeOrchestrator(comicVine, new ComicVineMatchMemory(createContext, ComicProvider.ComicVine), fallbackSettings, ComicProvider.ComicVine,
            getCoverPath: _getCoverPath) { DryRun = dryRun };
        var second = await fallback.ScrapeAsync(books.Where(b => retry.Contains(b.Id)).ToList(), isInteractive: false, interactiveReview: null, createContext, cancellationToken)
            .ConfigureAwait(false);

        var replaced = second.Outcomes.ToDictionary(o => o.IssueId);
        return (new ScrapeBatchResult(result.Outcomes
            .Select(o => replaced.TryGetValue(o.IssueId, out var r)
                ? (r.Kind == ScrapeOutcomeKind.Applied ? r with { Reason = $"{r.Reason} (ComicVine, after Metron found nothing)" } : o)
                : o)
            .ToList()), fallback);
    }

    private IProviderBridgeSource? CreateProviderBridge(ComicProvider provider, ComicVineRequestPriority priority)
    {
        if (provider != ComicProvider.VerseDB)
        {
            return null;
        }

        using var context = createContext();
        return ComicProviderFactory.Create(context, ComicProvider.Metron, priority) is MetronClient metron ? new MetronBridgeSource(metron) : null;
    }

    private Func<ComicProvider, ComicVineIssueDetails, CancellationToken, Task<ComicVineIssueDetails?>>? CreateSecondaryDetails(ScrapeSettings settings,
        ComicVineRequestPriority priority)
    {
        bool anyPreference = settings.FieldSourcePreference.Count > 0;
        if (!anyPreference && !settings.FillBlanksFromComicVine)
        {
            return null;
        }

        var comicVine = _createComicVine(ComicProvider.ComicVine, priority);
        var metron = anyPreference ? _createComicVine(ComicProvider.Metron, priority) : null;
        bool gaveUp = false;
        return async (primary, details, ct) =>
        {
            if (gaveUp || (primary == ComicProvider.Metron && ComicVineHttp.Handler.PausedUntil is not null))
            {
                return null;
            }

            using var patience = CancellationTokenSource.CreateLinkedTokenSource(ct);
            patience.CancelAfter(SecondaryLookupPatience);
            try
            {
                if (primary == ComicProvider.Metron)
                {
                    return comicVine is not null && details.ComicVineId is int cvId ? await comicVine.GetIssueDetailsAsync(cvId, patience.Token).ConfigureAwait(false) : null;
                }

                if (metron is not IComicIssueLookup lookup)
                {
                    return null;
                }

                var hits = await lookup.FindIssuesByComicVineIdAsync(details.Id, patience.Token).ConfigureAwait(false);
                return hits.Count == 1 ? await metron.GetIssueDetailsAsync(hits[0].IssueId, patience.Token).ConfigureAwait(false) : null;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                gaveUp = true;
                return null;
            }
        };
    }

    internal static TimeSpan SecondaryLookupPatience { get; set; } = TimeSpan.FromSeconds(10);

    private async Task<ScrapeBatchResult> ApplyPreviewedAsync(ScrapeBatchResult result, ScrapeOrchestrator primary, ScrapeOrchestrator? fallback, CancellationToken cancellationToken)
    {
        var proposals = primary.Proposals.Concat(fallback?.Proposals ?? Array.Empty<ScrapeProposal>()).ToList();
        var choice = proposals.Count == 0
            ? null
            : await modalHost.ShowAsync<ScrapePreviewResult?>(resolve => new ScrapePreviewDialogView
            {
                DataContext = new ScrapePreviewDialogViewModel(proposals, resolve),
            }, Paperbunkr.App.Controls.DialogSize.XLarge).ConfigureAwait(false);
        var keep = choice?.Kept.ToHashSet() ?? new HashSet<int>();
        var excluded = choice?.ExcludedFields;

        var applied = new HashSet<int>(await Task.Run(() => primary.ApplyProposalsAsync(primary.Proposals.Where(p => keep.Contains(p.IssueId)), createContext, excluded, cancellationToken), cancellationToken).ConfigureAwait(false));
        if (fallback is not null)
        {
            applied.UnionWith(await Task.Run(() => fallback.ApplyProposalsAsync(fallback.Proposals.Where(p => keep.Contains(p.IssueId)), createContext, excluded, cancellationToken), cancellationToken).ConfigureAwait(false));
        }

        return new ScrapeBatchResult(result.Outcomes
            .Select(o => o.Kind == ScrapeOutcomeKind.Applied && !applied.Contains(o.IssueId) ? o with { Kind = ScrapeOutcomeKind.SkippedByUser, Reason = "Not applied after the preview" } : o)
            .ToList());
    }

    private static void UpdateReviewQueue(ScrapeBatchResult result, bool isInteractive)
    {
        var queue = ScrapeReviewQueue.Shared;
        if (queue is null)
        {
            return;
        }

        queue.Remove(result.Outcomes.Where(o => o.Kind is ScrapeOutcomeKind.Applied or ScrapeOutcomeKind.SkippedByUser).Select(o => o.IssueId));
        if (!isInteractive)
        {
            queue.Add(result.Outcomes
                .Where(o => o.Kind == ScrapeOutcomeKind.NoMatchFound && o.Reason is not ("Permanently skipped" or "No series name on file"))
                .Select(o => new ScrapeReviewItem(o.IssueId, o.BookLabel, o.Reason, DateTime.UtcNow)));
        }
    }

    public Task<string> ScrapeAllUnmatchedAsync(CancellationToken cancellationToken = default)
    {
        List<int> ids;
        using (var context = createContext())
        {
            ids = context.Issues.Where(i => i.MetadataSource == null && string.IsNullOrEmpty(i.Volume) && i.FilePath != null && !i.ScrapePermanentlySkipped)
                .Select(i => i.Id).ToList();
        }

        return ids.Count == 0 ? Task.FromResult("Every comic already has a match.") : ScrapeIssuesAsync(ids, isInteractive: false, cancellationToken, jobKind: "UnmatchedAll");
    }

    public async Task OpenReviewQueueAsync()
    {
        var queue = ScrapeReviewQueue.Shared;
        if (queue is null)
        {
            return;
        }

        while (true)
        {
            var toScrape = await modalHost.ShowAsync<IReadOnlyList<int>?>(resolve => new ScrapeReviewQueueDialogView
            {
                DataContext = new ScrapeReviewQueueDialogViewModel(queue, createContext, resolve),
            }).ConfigureAwait(true);

            if (toScrape is not { Count: > 0 })
            {
                return;
            }

            await ScrapeIssuesAsync(toScrape, isInteractive: true).ConfigureAwait(true);
            if (queue.Load().Count == 0)
            {
                return;
            }
        }
    }

    public string UndoBatch(ScrapeUndoBatch batch)
    {
        IReadOnlyList<int> restored;
        IReadOnlyDictionary<int, ReadingListIssueIdentity> identityBefore;
        using (var context = createContext())
        {
            identityBefore = ReadingListHealingCoordinator.Capture(context, batch.Before.Keys, includeSeriesIssues: true);
            restored = ScrapeUndoStore.Shared?.Undo(context, batch) ?? Array.Empty<int>();
        }

        string? healing = null;
        if (restored.Count > 0)
        {
            using var context = createContext();
            var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
            var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
            healing = ReadingListHealingCoordinator.Summary(ReadingListHealingCoordinator.Recheck(createContext, changed));
        }

        foreach (var id in restored)
        {
            enqueueWriteBack(id);
        }

        string message = restored.Count == 0 ? "Nothing to undo." : $"Put {restored.Count} comic{(restored.Count == 1 ? "" : "s")} back as they were before that scrape.";
        return healing is null ? message : $"{message} {healing}";
    }

    public async Task<string> RunHealthPassAsync(CancellationToken cancellationToken, IActivityJobHandle? existingJob = null)
    {
        var parts = new List<string>();
        var waiting = ScrapeReviewQueue.Shared?.Load().Select(i => i.IssueId).ToList() ?? new List<int>();
        if (waiting.Count > 0)
        {
            int before = waiting.Count;
            await ScrapeIssuesAsync(waiting, isInteractive: false, cancellationToken, existingJob, jobKind: "Health").ConfigureAwait(false);
            int after = ScrapeReviewQueue.Shared?.Load().Count ?? 0;
            parts.Add($"{Math.Max(0, before - after)} of {before} waiting comics matched");
        }

        List<string> roots;
        using (var context = createContext())
        {
            roots = context.WatchedFolders.AsNoTracking().Select(f => f.Path).ToList();
        }

        var sweep = await Task.Run(() => Paperbunkr.Data.Library.SwapFileSweeper.Sweep(roots, cancellationToken), cancellationToken).ConfigureAwait(false);
        if (sweep.Deleted > 0)
        {
            parts.Add($"{sweep.Deleted} leftover file{(sweep.Deleted == 1 ? "" : "s")} removed");
        }

        if (sweep.RestoreCandidates.Count > 0)
        {
            parts.Add($"{sweep.RestoreCandidates.Count} leftover cop{(sweep.RestoreCandidates.Count == 1 ? "y" : "ies")} kept for review in Library Health");
        }

        return parts.Count == 0 ? "Nothing needed attention." : string.Join("; ", parts) + ".";
    }

    public Task<string> ResumeAsync(ScrapeJobRecord job, CancellationToken cancellationToken = default) =>
        ScrapeIssuesAsync(job.Pending, isInteractive: false, cancellationToken, jobKind: job.Kind, resuming: job);

    public Task<string> ScrapeSeriesAsync(int seriesId, bool isInteractive = true)
    {
        List<int> ids;
        using (var context = createContext())
        {
            ids = context.Issues.Where(i => i.SeriesId == seriesId).Select(i => i.Id).ToList();
        }

        return ids.Count == 0 ? Task.FromResult("No issues in this series to scrape.") : ScrapeIssuesAsync(ids, isInteractive);
    }

    public async Task<string> ChangeSeriesMatchAsync(int seriesId)
    {
        var (book, settings) = await Task.Run(() =>
        {
            using var context = createContext();
            var first = context.Issues.Include(i => i.Series).Where(i => i.SeriesId == seriesId).AsEnumerable()
                .OrderBy(i => double.TryParse(i.Number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : double.MaxValue)
                .FirstOrDefault();
            return (first, ScrapeSettings.Load(context));
        }).ConfigureAwait(true);

        if (book is null)
        {
            return "No issues in this series to match.";
        }

        settings.AutoChooseTopMatch = false;
        var provider = StartingProvider(new[] { book }, settings.DefaultProvider);
        var source = _createComicVine(provider, ComicVineRequestPriority.High);
        if (source is null)
        {
            return provider == ComicProvider.ComicVine ? NoKeyMessage : ComicProviderFactory.MissingCredentialsMessage(provider);
        }

        var orchestrator = new ScrapeOrchestrator(source, new ComicVineMatchMemory(createContext, provider), settings, provider,
            switchTo => _createComicVine(switchTo, ComicVineRequestPriority.High) is { } other ? (other, new ComicVineMatchMemory(createContext, switchTo)) : null,
            getCoverPath: _getCoverPath)
        {
            DryRun = true,
        };
        MatchChoice? picked = null;
        var coverSelectionMemory = new Dictionary<string, string>(StringComparer.Ordinal);
        await Task.Run(() => orchestrator.ScrapeWithMatchAsync(new[] { book }, isInteractive: true,
            async (label, query, candidates, search, ct) =>
            {
                picked = await ShowMatchReviewAsync(orchestrator, settings, label, query, candidates, search, coverSelectionMemory).ConfigureAwait(false);
                return picked;
            },
            createContext)).ConfigureAwait(true);

        if (picked is null)
        {
            return "Kept the current match.";
        }

        string wanted = picked.Volume.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        using (var context = createContext())
        {
            ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Series, orchestrator.Provider, seriesId, picked.Volume.Id);
            bool linked = context.ComicMetadataExternalIds.Any(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == seriesId
                && e.Provider == orchestrator.Provider && e.ExternalId == wanted);
            if (!linked)
            {
                return $"{picked.Volume.Name} is already linked to another series in your library, so this one kept its match.";
            }
        }

        string year = string.IsNullOrWhiteSpace(picked.Volume.StartYear) ? string.Empty : $" ({picked.Volume.StartYear})";
        return $"Linked to {ComicProviderFactory.DisplayName(orchestrator.Provider)}: {picked.Volume.Name}{year}. Scrape series to fill in the comics.";
    }

    public SeriesScrapeSummary SummariseSeries(int seriesId)
    {
        using var context = createContext();
        return SeriesScrapeSummary.Load(context, seriesId, ScrapeUndoStore.Shared);
    }

    public Task<string> ScrapeUnscrapedAsync(CancellationToken cancellationToken, IActivityJobHandle? existingJob = null)
    {
        List<int> ids;
        using (var context = createContext())
        {
            ids = context.Issues.Where(i => i.MetadataSource == null && string.IsNullOrEmpty(i.Volume) && i.FilePath != null).Select(i => i.Id).ToList();
        }

        return ids.Count == 0 ? Task.FromResult("Nothing left to scrape.") : ScrapeIssuesAsync(ids, isInteractive: false, cancellationToken, existingJob);
    }

    public Control? CreateSeriesPanel(Series series, Action? onScraped = null)
    {
        if (series.ContentType is ContentType.Manga or ContentType.Manhua or ContentType.Manhwa)
        {
            return null;
        }

        return new SeriesScraperPanelView
        {
            DataContext = new SeriesScraperPanelViewModel(series.Name, async () =>
            {
                string result = await ScrapeSeriesAsync(series.Id).ConfigureAwait(true);
                onScraped?.Invoke();
                return result;
            },
            loadSummary: () => SummariseSeries(series.Id),
            changeMatch: async () =>
            {
                string result = await ChangeSeriesMatchAsync(series.Id).ConfigureAwait(true);
                onScraped?.Invoke();
                return result;
            }),
        };
    }

    private Task<MatchChoice?> ShowMatchReviewAsync(
        ScrapeOrchestrator orchestrator,
        ScrapeSettings settings,
        string bookLabel,
        string initialQuery,
        RankedSearch initialCandidates,
        ScrapeOrchestrator.SearchAndRankDelegate search,
        IDictionary<string, string> coverSelectionMemory) =>
        modalHost.ShowAsync<MatchChoice?>(resolve => new ComicVineMatchReviewDialogView
        {
            DataContext = new ComicVineMatchReviewDialogViewModel(bookLabel, initialQuery, initialCandidates, search, _ => { }, loadIssuesWithCancel: (volumeId, ct) => orchestrator.LoadIssuesAsync(volumeId, ct),
                resolveChoice: resolve, settings: settings, saveSettings: SaveScrapeSettings, bookFormat: orchestrator.CurrentBookFormat,
                coverSimilarity: (issue, fallbackUrl, ct) => orchestrator.CoverSimilarityAsync(orchestrator.CurrentIssueId, issue, fallbackUrl, ct),
                requireIssue: settings.ConfirmIssueMatch,
                provider: orchestrator.Provider, switchProvider: orchestrator.TrySwitchProvider,
                forceSeriesArt: settings.ForceSeriesArt, showCovers: settings.ShowCovers, findIssueCover: orchestrator.FindIssueSummaryAsync,
                markPermanentlySkipped: () => MarkPermanentlySkipped(orchestrator.CurrentIssueId), coverSelectionMemory: coverSelectionMemory),
        }, Paperbunkr.App.Controls.DialogSize.XLarge);

    private void SaveScrapeSettings(ScrapeSettings settings)
    {
        using var context = createContext();
        settings.Save(context);
    }

    private Task<ComicVineIssueReviewResult> ShowIssueReviewAsync(ScrapeOrchestrator orchestrator, ScrapeSettings settings, string bookLabel, IReadOnlyList<ComicVineIssueSummary> issues, ComicVineIssueSummary? autoMatched,
        IDictionary<string, string> coverSelectionMemory) =>
        modalHost.ShowAsync<ComicVineIssueReviewResult>(resolve => new ComicVineIssueReviewDialogView
        {
            DataContext = new ComicVineIssueReviewDialogViewModel(bookLabel, issues, autoMatched, readOnlyPeek: false, resolve, settings.ShowCovers,
                markPermanentlySkipped: () => MarkPermanentlySkipped(orchestrator.CurrentIssueId),
                coverSelectionMemory: coverSelectionMemory, coverMemoryScope: orchestrator.Provider.ToString()),
        });

    private Task<ScrapeSummaryChoice> ShowBatchSummaryAsync(ScrapeBatchResult result, TimeSpan took, bool canUndo) =>
        modalHost.ShowAsync<ScrapeSummaryChoice>(resolve => new ScrapeBatchSummaryDialogView
        {
            DataContext = new ScrapeBatchSummaryDialogViewModel(result, resolve, took, canUndo),
        });

    private void MarkPermanentlySkipped(int issueId)
    {
        using var context = createContext();
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            issue.ScrapePermanentlySkipped = true;
            context.SaveChanges();
        }
    }

    private byte[]? ThumbnailBytes(Issue issue)
    {
        try
        {
            string? path = _getCoverPath(issue.Id);
            return path is not null && File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? ResolveScrapeCoverPath(int issueId, Func<PaperbunkrDbContext> createContext)
    {
        string? existing = CoverThumbnailService.GetEffectiveCoverPath(issueId);
        if (existing is not null)
        {
            return existing;
        }

        string? filePath;
        long? fileSize;
        using (var context = createContext())
        {
            var source = context.Issues.Where(issue => issue.Id == issueId)
                .Select(issue => new { issue.FilePath, issue.FileSize, issue.RemoteSourceId })
                .FirstOrDefault();
            if (source is null || source.RemoteSourceId is not null || string.IsNullOrWhiteSpace(source.FilePath))
            {
                return null;
            }

            filePath = source.FilePath;
            fileSize = source.FileSize;
        }

        if (!File.Exists(filePath))
        {
            return null;
        }

        if (!new CoverThumbnailService(createContext).TryGenerateThumbnail(issueId, filePath, fileSize))
        {
            return null;
        }

        return CoverThumbnailService.GetEffectiveCoverPath(issueId);
    }
}
