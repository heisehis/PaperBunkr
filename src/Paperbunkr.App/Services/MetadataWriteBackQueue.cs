using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Timer = System.Timers.Timer;

namespace Paperbunkr.App.Services;

public class MetadataWriteBackQueue : IDisposable
{
    public const int ProgressJobThreshold = 20;

    private static readonly TimeSpan[] DefaultRetryDelays = { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(5) };

    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly MetadataFileWriteBackService _service;
    private readonly Action<string, string> _showToast;
    private readonly IActivityService _activity;
    private readonly TimeSpan _debounceWindow;
    private readonly TimeSpan[] _retryDelays;

    private readonly object _pendingLock = new();
    private readonly Dictionary<int, bool> _pending = new();
    private readonly Dictionary<int, int> _attempts = new();
    private readonly SemaphoreSlim _flushGate = new(1, 1);
    private readonly Timer _debounceTimer;
    private bool _disposed;

    public MetadataWriteBackQueue(Action<string, string> showToast, IActivityService? activity = null)
        : this(PaperbunkrDb.CreateContext, new MetadataFileWriteBackService(), showToast, TimeSpan.FromMilliseconds(300), activity)
    {
    }

    internal MetadataWriteBackQueue(
        Func<PaperbunkrDbContext> contextFactory,
        MetadataFileWriteBackService service,
        Action<string, string> showToast,
        TimeSpan debounceWindow,
        IActivityService? activity = null,
        IReadOnlyList<TimeSpan>? retryDelays = null)
    {
        _contextFactory = contextFactory;
        _service = service;
        _showToast = showToast;
        _activity = activity ?? new ActivityService();
        _debounceWindow = debounceWindow;
        _retryDelays = retryDelays?.ToArray() ?? DefaultRetryDelays;

        _debounceTimer = new Timer(_debounceWindow.TotalMilliseconds) { AutoReset = false };
        _debounceTimer.Elapsed += OnDebounceElapsed;
    }

    public void Enqueue(int issueId, bool manual = false)
    {
        if (_disposed)
        {
            return;
        }

        lock (_pendingLock)
        {
            _pending[issueId] = _pending.TryGetValue(issueId, out bool existing) && existing || manual;
        }

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    public void Enqueue(IEnumerable<int> issueIds, bool manual = false)
    {
        foreach (int id in issueIds)
        {
            Enqueue(id, manual);
        }
    }

    public int EnqueueDirty()
    {
        List<int> ids;
        using (var context = _contextFactory())
        {
            ids = context.Issues.AsNoTracking()
                .Where(i => i.EmbeddedDirty && i.Series!.EmbeddedSyncEnabled && i.EmbeddedSyncState != EmbeddedSyncState.UnsupportedFormat && i.EmbeddedSyncState != EmbeddedSyncState.SkippedMissingFile)
                .Select(i => i.Id)
                .ToList();
        }

        Enqueue(ids);
        return ids.Count;
    }

    private void OnDebounceElapsed(object? sender, ElapsedEventArgs e) => _ = FlushAsync();

    public Task FlushNowAsync() => DrainNowAsync();

    internal Task DrainNowAsync()
    {
        _debounceTimer.Stop();
        return FlushAsync();
    }

    private async Task FlushAsync()
    {
        Dictionary<int, bool> batch;
        lock (_pendingLock)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            batch = new Dictionary<int, bool>(_pending);
            _pending.Clear();
        }

        await _flushGate.WaitAsync().ConfigureAwait(false);
        IActivityJobHandle? progressJob = null;
        try
        {
            bool masterEnabled;
            bool automaticEnabled;
            bool includeSidecar;
            bool includeMetronInfo;
            int writers;
            using (var context = _contextFactory())
            {
                var settings = context.GetOrCreateAppSettings();
                masterEnabled = settings.WriteMetadataToFiles;
                automaticEnabled = settings.WriteMetadataAutomatically;
                includeSidecar = settings.WriteNativeSidecar;
                includeMetronInfo = settings.WriteMetronInfo;

                writers = Paperbunkr.Data.ComicVine.Scraping.ScrapeSettings.Load(context).Speed switch
                {
                    Paperbunkr.Data.ComicVine.Scraping.ScrapeSpeed.Careful => 1,
                    Paperbunkr.Data.ComicVine.Scraping.ScrapeSpeed.Fast => 3,
                    _ => 2,
                };
            }

            if (!masterEnabled)
            {
                return;
            }

            var tally = new BatchTally();
            int done = 0;
            int eligible = batch.Count(kv => kv.Value || automaticEnabled);
            if (eligible >= ProgressJobThreshold)
            {
                progressJob = _activity.StartJob(ActivityJobKind.SyncMetadata, "Embedding metadata in files");
                progressJob.Report(0, eligible);
            }

            var tallyGate = new object();
            using var slots = new SemaphoreSlim(writers, writers);
            var running = new List<Task>();
            foreach (var (issueId, manual) in batch)
            {
                if (!manual && !automaticEnabled)
                {
                    continue;
                }

                if (progressJob?.CancellationToken.IsCancellationRequested == true)
                {
                    break;
                }

                await slots.WaitAsync().ConfigureAwait(false);
                bool single = batch.Count == 1 && !manual;
                running.Add(Task.Run(async () =>
                {
                    try
                    {
                        var outcome = await _service.WriteAsync(issueId, includeSidecar, includeMetronInfo, force: manual).ConfigureAwait(false);
                        lock (tallyGate)
                        {
                            tally.Add(outcome, single);
                            HandleRetry(issueId, outcome);
                            if (outcome.Result is MetadataWriteBackResult.SkippedExternalModification or MetadataWriteBackResult.Failed)
                            {
                                tally.NoteAttention(issueId);
                            }

                            progressJob?.Report(++done, eligible, outcome.FileName);
                        }
                    }
                    finally
                    {
                        slots.Release();
                    }
                }));
            }

            await Task.WhenAll(running).ConfigureAwait(false);

            ReportBatch(tally, progressJob);
            progressJob = null;
            ScheduleLeftoverSweep(batch.Keys);
        }
        finally
        {
            progressJob?.Dispose();
            _flushGate.Release();
        }
    }

    private void ScheduleLeftoverSweep(IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToList();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(Paperbunkr.Data.Library.SwapFileSweeper.MinimumAge + TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                List<string> paths;
                using (var context = _contextFactory())
                {
                    paths = context.Issues.AsNoTracking().Where(i => ids.Contains(i.Id) && i.FilePath != null).Select(i => i.FilePath!).ToList();
                }

                Paperbunkr.Data.Library.SwapFileSweeper.SweepBeside(paths);
            }
            catch (Exception)
            {
            }
        });
    }

    private void HandleRetry(int issueId, MetadataWriteBackOutcome outcome)
    {
        if (outcome.Result != MetadataWriteBackResult.Failed)
        {
            lock (_pendingLock)
            {
                _attempts.Remove(issueId);
            }

            return;
        }

        int attempt;
        lock (_pendingLock)
        {
            _attempts[issueId] = attempt = _attempts.GetValueOrDefault(issueId) + 1;
        }

        if (attempt > _retryDelays.Length)
        {
            lock (_pendingLock)
            {
                _attempts.Remove(issueId);
            }

            _service.MarkNeedsAttention(issueId, outcome.ErrorMessage);
            return;
        }

        TimeSpan delay = _retryDelays[attempt - 1];
        _ = Task.Delay(delay).ContinueWith(_ => Enqueue(issueId), TaskScheduler.Default);
    }

    private sealed class BatchTally
    {
        public int Wrote;
        public int AlreadyCurrent;
        public int Unwritable;
        public int Failed;
        public int WithoutMetronInfo;
        public int ChangedOutside;
        public List<string> SkippedFormat { get; } = new();
        public string? LastFailureMessage;
        public string? SingleSkipToast;
        public HashSet<int> AttentionIssueIds { get; } = new();

        public void NoteAttention(int issueId) => AttentionIssueIds.Add(issueId);

        public void Add(MetadataWriteBackOutcome outcome, bool singleAutomaticItem)
        {
            switch (outcome.Result)
            {
                case MetadataWriteBackResult.Success:
                    Wrote++;
                    break;
                case MetadataWriteBackResult.SuccessWithoutMetronInfo:
                    Wrote++;
                    WithoutMetronInfo++;
                    LastFailureMessage = outcome.ErrorMessage;
                    break;
                case MetadataWriteBackResult.SkippedUnsupportedFormat:
                    SkippedFormat.Add(outcome.FileName ?? "a file");
                    if (singleAutomaticItem)
                    {
                        SingleSkipToast = $"{outcome.FileName} can't be updated (not a CBZ/CB7/CBT), so its metadata is in the library only.";
                    }

                    break;
                case MetadataWriteBackResult.SkippedMissingFile:
                case MetadataWriteBackResult.SkippedReadOnly:
                    Unwritable++;
                    break;
                case MetadataWriteBackResult.SkippedAlreadyCurrent:
                case MetadataWriteBackResult.SkippedSyncDisabled:
                    AlreadyCurrent++;
                    break;
                case MetadataWriteBackResult.SkippedExternalModification:
                    ChangedOutside++;
                    break;
                case MetadataWriteBackResult.Failed:
                    Failed++;
                    LastFailureMessage = outcome.ErrorMessage;
                    break;
            }
        }

        public bool NothingToSay => Wrote == 0 && SkippedFormat.Count == 0 && Unwritable == 0 && Failed == 0 && ChangedOutside == 0 && AlreadyCurrent == 0;
    }

    private void ReportBatch(BatchTally tally, IActivityJobHandle? progressJob)
    {
        if (tally.SingleSkipToast is not null)
        {
            progressJob?.Dispose();
            _showToast("Saved to library only", tally.SingleSkipToast);
            return;
        }

        if (tally.NothingToSay || (tally.Wrote == 0 && tally.SkippedFormat.Count == 0 && tally.Unwritable == 0 && tally.Failed == 0 && tally.ChangedOutside == 0 && progressJob is null))
        {
            progressJob?.Dispose();
            return;
        }

        var parts = new List<string>();
        if (tally.Wrote > 0)
        {
            parts.Add($"{tally.Wrote} file{(tally.Wrote == 1 ? "" : "s")} updated");
        }

        if (tally.AlreadyCurrent > 0)
        {
            parts.Add($"{tally.AlreadyCurrent} already up to date");
        }

        if (tally.SkippedFormat.Count > 0)
        {
            parts.Add($"{tally.SkippedFormat.Count} skipped (unsupported format)");
        }

        if (tally.Unwritable > 0)
        {
            parts.Add($"{tally.Unwritable} not written (file missing or read-only)");
        }

        if (tally.ChangedOutside > 0)
        {
            parts.Add($"{tally.ChangedOutside} changed outside Paperbunkr, left alone");
        }

        if (tally.Failed > 0)
        {
            parts.Add($"{tally.Failed} failed, will retry");
        }

        if (tally.WithoutMetronInfo > 0)
        {
            parts.Add($"{tally.WithoutMetronInfo} without MetronInfo.xml");
        }

        string message = string.Join(" · ", parts) + ".";
        if ((tally.Failed > 0 || tally.WithoutMetronInfo > 0) && tally.LastFailureMessage is not null)
        {
            message += $" Last error: {tally.LastFailureMessage}";
        }

        bool problem = tally.Failed > 0 || tally.WithoutMetronInfo > 0 || tally.ChangedOutside > 0;
        var link = AttentionLink(tally);

        var job = progressJob ?? _activity.StartJob(ActivityJobKind.SyncMetadata, "Writing metadata to files");
        using (job)
        {
            if (problem)
            {
                job.Fail(message, link);
            }
            else
            {
                job.Succeed(message, link);
            }
        }
    }

    private ActivityLink? AttentionLink(BatchTally tally)
    {
        if (tally.AttentionIssueIds.Count == 0)
        {
            return null;
        }

        try
        {
            using var context = _contextFactory();
            var seriesIds = context.Issues.AsNoTracking().Where(i => tally.AttentionIssueIds.Contains(i.Id)).Select(i => i.SeriesId).Distinct().Take(2).ToList();
            return seriesIds.Count == 1 ? new ActivityLink(ActivityLinkKind.SeriesDetail, seriesIds[0].ToString()) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounceTimer.Elapsed -= OnDebounceElapsed;
        _debounceTimer.Dispose();
        _flushGate.Dispose();
    }
}
