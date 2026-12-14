using System;
using Paperbunkr.App.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Opds;

public sealed record OpdsJobProgress(int JobId, long Done, long? Total);

public sealed class OpdsDownloadQueue
{
    public const int FeedCap = 500;

    public static readonly IReadOnlyList<TimeSpan> RetryDelays = [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10)];

    private static readonly JsonSerializerOptions Json = new() { IncludeFields = false };

    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly OpdsClient _client;
    private readonly OpdsDownloadService _downloads;
    private readonly IActivityService? _activity;
    private readonly Func<DateTime> _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Func<OpdsCatalog, OpdsCredentials?> _credentials;
    private readonly bool _useHeavyLane;
    private readonly object _gate = new();

    private bool _started;
    private bool _workerActive;
    private bool _kickRequested;
    private CancellationTokenSource? _wake;
    private int? _currentJobId;
    private CancellationTokenSource? _currentCts;
    private OpdsDownloadJobStatus? _requestedStatus;

    public OpdsDownloadQueue(
        Func<PaperbunkrDbContext>? contextFactory = null,
        OpdsClient? client = null,
        OpdsDownloadService? downloads = null,
        IActivityService? activity = null,
        Func<DateTime>? clock = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        Func<OpdsCatalog, OpdsCredentials?>? credentials = null,
        bool useHeavyLane = true)
    {
        _contextFactory = contextFactory ?? PaperbunkrDb.CreateContext;
        _client = client ?? new OpdsClient();
        _downloads = downloads ?? new OpdsDownloadService(_contextFactory, _client);
        _activity = activity;
        _clock = clock ?? (() => DateTime.UtcNow);
        _delay = delay ?? Task.Delay;
        _credentials = credentials ?? OpdsCatalogStore.CredentialsOf;
        _useHeavyLane = useHeavyLane;
    }

    public static OpdsDownloadQueue Shared { get; private set; } = new();

    public static void StartShared(IActivityService activity)
    {
        Shared = new OpdsDownloadQueue(activity: activity);
        Shared.Start();
    }

    public event EventHandler? Changed;

    public event EventHandler<int>? RunFinished;

    public event EventHandler<OpdsJobProgress>? Progress;

    public void Start()
    {
        ResetInterrupted();
        lock (_gate)
        {
            _started = true;
        }

        Kick();
    }

    public int ResetInterrupted()
    {
        using var context = _contextFactory();
        var running = context.OpdsDownloadJobs.Where(j => j.Status == OpdsDownloadJobStatus.Running).ToList();
        running.ForEach(j => j.Status = OpdsDownloadJobStatus.Queued);
        context.SaveChanges();
        return running.Count;
    }

    public IReadOnlyList<OpdsDownloadJob> List()
    {
        using var context = _contextFactory();
        return context.OpdsDownloadJobs.OrderBy(j => j.SortOrder).ThenBy(j => j.Id).ToList();
    }

    public int? Enqueue(OpdsCatalog catalog, OpdsEntry entry, OpdsTarget? target = null)
    {
        int? id = EnqueueCore(catalog, entry, target);
        if (id is not null)
        {
            OnChanged();
            Kick();
        }

        return id;
    }

    private int? EnqueueCore(OpdsCatalog catalog, OpdsEntry entry, OpdsTarget? target)
    {
        var chosenTarget = target ?? OpdsClient.TargetFor(entry);
        var link = OpdsClient.ChooseAcquisition(entry.Acquisitions, chosenTarget);
        if (link is null || string.IsNullOrWhiteSpace(entry.Id))
        {
            return null;
        }

        using var context = _contextFactory();
        if (OpdsDownloadService.IsInLibrary(context, catalog.Id, entry.Id))
        {
            return null;
        }

        var existing = context.OpdsDownloadJobs.FirstOrDefault(j => j.CatalogId == catalog.Id && j.EntryId == entry.Id);
        if (existing is not null && existing.Status is not (OpdsDownloadJobStatus.Failed or OpdsDownloadJobStatus.Cancelled or OpdsDownloadJobStatus.Done))
        {
            return null;
        }

        int nextOrder = (context.OpdsDownloadJobs.Max(j => (int?)j.SortOrder) ?? 0) + 1;
        var job = existing ?? new OpdsDownloadJob { CatalogId = catalog.Id, EntryId = entry.Id, CreatedUtc = _clock() };
        if (existing is not null && (existing.LinkHref != link.Href || existing.Status == OpdsDownloadJobStatus.Done))
        {
            if (existing.PartPath is not null)
            {
                TryDelete(existing.PartPath);
            }

            job.PartPath = null;
            job.BytesDone = 0;
            job.BytesTotal = null;
        }

        job.FilePath = null;
        job.BookId = null;
        job.IssueId = null;
        job.Title = Truncate(entry.Title, 500);
        job.EntryJson = JsonSerializer.Serialize(entry, Json);
        job.LinkHref = link.Href;
        job.LinkType = link.Type;
        job.Target = chosenTarget;
        job.Status = OpdsDownloadJobStatus.Queued;
        job.Attempts = 0;
        job.NextAttemptUtc = null;
        job.Error = null;
        job.FinishedUtc = null;
        job.SortOrder = nextOrder;
        if (existing is null)
        {
            context.OpdsDownloadJobs.Add(job);
        }

        context.SaveChanges();
        return job.Id;
    }

    public async Task<int> EnqueueFeedAsync(OpdsCatalog catalog, Uri feedUrl, OpdsTarget? target = null, int cap = FeedCap, CancellationToken ct = default)
    {
        var credentials = _credentials(catalog);
        var seen = new HashSet<Uri>();
        int added = 0;
        int considered = 0;
        Uri? next = feedUrl;
        while (next is not null && considered < cap && seen.Add(next))
        {
            var feed = await _client.GetFeedAsync(next, credentials, ct).ConfigureAwait(false);
            foreach (var entry in feed.Entries.Where(e => e.IsAcquisition))
            {
                if (considered >= cap)
                {
                    break;
                }

                considered++;
                if (EnqueueCore(catalog, entry, target) is not null)
                {
                    added++;
                }
            }

            next = feed.Next;
        }

        if (added > 0)
        {
            OnChanged();
            Kick();
        }

        return added;
    }

    public bool Pause(int jobId) => RequestStop(jobId, OpdsDownloadJobStatus.Paused, from: [OpdsDownloadJobStatus.Queued]);

    public bool Cancel(int jobId)
    {
        bool changed = RequestStop(jobId, OpdsDownloadJobStatus.Cancelled, from: [OpdsDownloadJobStatus.Queued, OpdsDownloadJobStatus.Paused, OpdsDownloadJobStatus.Failed]);
        if (changed)
        {
            DeletePartOf(jobId);
        }

        return changed;
    }

    public void ClearFinished()
    {
        using (var context = _contextFactory())
        {
            context.OpdsDownloadJobs.RemoveRange(context.OpdsDownloadJobs.Where(j => j.Status == OpdsDownloadJobStatus.Done || j.Status == OpdsDownloadJobStatus.Cancelled));
            context.SaveChanges();
        }

        OnChanged();
    }

    public bool Resume(int jobId) => Requeue(jobId, OpdsDownloadJobStatus.Paused);

    public bool Retry(int jobId) => Requeue(jobId, OpdsDownloadJobStatus.Failed);

    private bool Requeue(int jobId, OpdsDownloadJobStatus from)
    {
        using (var context = _contextFactory())
        {
            var job = context.OpdsDownloadJobs.FirstOrDefault(j => j.Id == jobId);
            if (job is null || job.Status != from)
            {
                return false;
            }

            job.Status = OpdsDownloadJobStatus.Queued;
            job.Attempts = 0;
            job.NextAttemptUtc = null;
            job.Error = null;
            context.SaveChanges();
        }

        OnChanged();
        Kick();
        return true;
    }

    private bool RequestStop(int jobId, OpdsDownloadJobStatus to, OpdsDownloadJobStatus[] from)
    {
        lock (_gate)
        {
            if (_currentJobId == jobId)
            {
                _requestedStatus = to;
                _currentCts?.Cancel();
                return true;
            }

            using var context = _contextFactory();
            var job = context.OpdsDownloadJobs.FirstOrDefault(j => j.Id == jobId);
            if (job is null || !from.Contains(job.Status))
            {
                return false;
            }

            job.Status = to;
            job.FinishedUtc = to == OpdsDownloadJobStatus.Cancelled ? _clock() : null;
            context.SaveChanges();
        }

        OnChanged();
        return true;
    }

    private void DeletePartOf(int jobId)
    {
        using var context = _contextFactory();
        if (context.OpdsDownloadJobs.FirstOrDefault(j => j.Id == jobId) is { PartPath: { } part, Status: OpdsDownloadJobStatus.Cancelled })
        {
            TryDelete(part);
        }
    }

    private void Kick()
    {
        lock (_gate)
        {
            _kickRequested = true;
            _wake?.Cancel();
            if (!_started || _workerActive)
            {
                return;
            }

            _workerActive = true;
        }

        _ = Task.Run(WorkerAsync);
    }

    private async Task WorkerAsync()
    {
        while (true)
        {
            lock (_gate)
            {
                _kickRequested = false;
            }

            try
            {
                await RunPendingAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            lock (_gate)
            {
                if (!_kickRequested)
                {
                    _workerActive = false;
                    return;
                }
            }
        }
    }

    private async Task WaitAsync(TimeSpan delay, CancellationToken ct)
    {
        using var wake = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (_gate)
        {
            if (_kickRequested)
            {
                return;
            }

            _wake = wake;
        }

        try
        {
            await _delay(delay, wake.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
        finally
        {
            lock (_gate)
            {
                _wake = null;
            }
        }
    }

    public async Task RunPendingAsync(CancellationToken ct)
    {
        IActivityJobHandle? handle = null;
        int processed = 0;
        int failed = 0;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                lock (_gate)
                {
                    _kickRequested = false;
                }

                var (job, wait) = NextJob();
                if (job is null)
                {
                    if (wait is not TimeSpan delay)
                    {
                        break;
                    }

                    await WaitAsync(delay, handle?.CancellationToken ?? ct).ConfigureAwait(false);
                    continue;
                }

                if (handle is null && _activity is not null)
                {
                    handle = _activity.StartJob(ActivityJobKind.Acquisition, "Downloading from catalogs");
                    handle.Begin();
                }

                if (handle is not null)
                {
                    var (doneCount, totalCount) = Counts();
                    handle.Report(doneCount, totalCount, job.Title);
                }

                var runToken = handle is null ? ct : CancellationTokenSource.CreateLinkedTokenSource(ct, handle.CancellationToken).Token;
                var outcome = await ProcessAsync(job, runToken).ConfigureAwait(false);
                if (outcome == OpdsDownloadJobStatus.Done)
                {
                    processed++;
                }
                else if (outcome == OpdsDownloadJobStatus.Failed)
                {
                    failed++;
                }

                if (handle is { CancellationToken.IsCancellationRequested: true })
                {
                    PauseAllQueued();
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (handle is not null)
            {
                string summary = failed == 0 ? $"Downloaded {processed}" : $"Downloaded {processed}, {failed} failed";
                handle.Succeed(summary, new ActivityLink(ActivityLinkKind.WantedScreen), itemsProcessed: processed, itemsFailed: failed);
                handle.Dispose();
            }

            if (processed > 0)
            {
                RunFinished?.Invoke(this, processed);
            }
        }
    }

    private (OpdsDownloadJob? Job, TimeSpan? Wait) NextJob()
    {
        using var context = _contextFactory();
        var now = _clock();
        var queued = context.OpdsDownloadJobs.Where(j => j.Status == OpdsDownloadJobStatus.Queued).OrderBy(j => j.SortOrder).ThenBy(j => j.Id).ToList();
        var ready = queued.FirstOrDefault(j => j.NextAttemptUtc is null || j.NextAttemptUtc <= now);
        if (ready is not null)
        {
            return (ready, null);
        }

        var soonest = queued.Where(j => j.NextAttemptUtc is not null).Select(j => j.NextAttemptUtc!.Value).DefaultIfEmpty().Min();
        return queued.Count == 0 ? (null, null) : (null, soonest - now);
    }

    private (int Done, int Total) Counts()
    {
        using var context = _contextFactory();
        var statuses = context.OpdsDownloadJobs.Where(j => j.FinishedUtc == null || j.FinishedUtc >= DateTime.UtcNow.AddHours(-12)).Select(j => j.Status).ToList();
        int done = statuses.Count(s => s is OpdsDownloadJobStatus.Done or OpdsDownloadJobStatus.Failed);
        int total = statuses.Count(s => s is not (OpdsDownloadJobStatus.Cancelled or OpdsDownloadJobStatus.Paused));
        return (done, total);
    }

    private void PauseAllQueued()
    {
        using var context = _contextFactory();
        foreach (var job in context.OpdsDownloadJobs.Where(j => j.Status == OpdsDownloadJobStatus.Queued))
        {
            job.Status = OpdsDownloadJobStatus.Paused;
        }

        context.SaveChanges();
        OnChanged();
    }

    private async Task<OpdsDownloadJobStatus> ProcessAsync(OpdsDownloadJob snapshot, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (_gate)
        {
            _currentJobId = snapshot.Id;
            _currentCts = cts;
            _requestedStatus = null;
        }

        OpdsDownloadJobStatus result;
        try
        {
            result = await RunJobAsync(snapshot.Id, cts.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _currentJobId = null;
                _currentCts = null;
            }
        }

        OnChanged();
        return result;
    }

    private async Task<OpdsDownloadJobStatus> RunJobAsync(int jobId, CancellationToken ct)
    {
        OpdsEntry entry;
        OpdsCatalog? catalog;
        OpdsDownloadJob job;
        using (var context = _contextFactory())
        {
            job = context.OpdsDownloadJobs.First(j => j.Id == jobId);
            catalog = context.OpdsCatalogs.FirstOrDefault(c => c.Id == job.CatalogId);
            entry = JsonSerializer.Deserialize<OpdsEntry>(job.EntryJson, Json)!;
            if (catalog is null)
            {
                return Finish(context, job, OpdsDownloadJobStatus.Failed, "The catalog was removed.");
            }

            if (job.Status != OpdsDownloadJobStatus.Queued)
            {
                return job.Status;
            }

            job.Status = OpdsDownloadJobStatus.Running;
            if (job.PartPath is null && (job.FilePath is null || !File.Exists(job.FilePath)))
            {
                var link = new OpdsLink("http://opds-spec.org/acquisition", job.LinkHref, job.LinkType, null);
                string extension = OpdsClient.ExtensionFor(link) ?? ".bin";
                string folder = job.Target == OpdsTarget.Comics ? OpdsDownloadService.ComicFolderFor(context, entry) : OpdsDownloadService.BookFolderFor(context);
                string name = FileNameFor(entry, job.Target);
                job.PartPath = OpdsClient.NewPartPath(folder, name, extension);
            }

            context.SaveChanges();
        }

        OnChanged();
        long bytes = job.BytesDone;
        long? total = job.BytesTotal;
        try
        {
            if (job.FilePath is null || !File.Exists(job.FilePath))
            {
                var progress = new Progress<(long Done, long? Total)>(p =>
                {
                    bytes = p.Done;
                    total = p.Total;
                    Progress?.Invoke(this, new OpdsJobProgress(jobId, p.Done, p.Total));
                });
                await _client.ResumeDownloadAsync(new Uri(job.LinkHref), job.PartPath!, _credentials(catalog), progress, ct).ConfigureAwait(false);
                string finalPath = OpdsClient.FinalPathFor(job.PartPath!);
                File.Move(job.PartPath!, finalPath);
                Update(jobId, j =>
                {
                    j.FilePath = finalPath;
                    j.PartPath = null;
                    j.BytesDone = new FileInfo(finalPath).Length;
                    j.BytesTotal = j.BytesDone;
                });
                job.FilePath = finalPath;
            }

            var (bookId, issueId) = await ImportAsync(job.CatalogId, entry, job.FilePath!, job.Target, ct).ConfigureAwait(false);
            using var done = _contextFactory();
            var row = done.OpdsDownloadJobs.First(j => j.Id == jobId);
            row.BookId = bookId;
            row.IssueId = issueId;
            return Finish(done, row, OpdsDownloadJobStatus.Done, null);
        }
        catch (OperationCanceledException)
        {
            OpdsDownloadJobStatus? requested;
            lock (_gate)
            {
                requested = _requestedStatus;
            }

            using var context = _contextFactory();
            var row = context.OpdsDownloadJobs.First(j => j.Id == jobId);
            row.BytesDone = bytes;
            row.BytesTotal = total;
            if (requested == OpdsDownloadJobStatus.Cancelled)
            {
                if (row.PartPath is not null)
                {
                    TryDelete(row.PartPath);
                }

                return Finish(context, row, OpdsDownloadJobStatus.Cancelled, null);
            }

            row.Status = OpdsDownloadJobStatus.Paused;
            context.SaveChanges();
            return OpdsDownloadJobStatus.Paused;
        }
        catch (Exception ex)
        {
            using var context = _contextFactory();
            var row = context.OpdsDownloadJobs.First(j => j.Id == jobId);
            row.BytesDone = bytes;
            row.BytesTotal = total;
            row.Attempts++;
            string message = Describe(ex, row.FilePath is not null);
            if (!IsPermanent(ex) && row.Attempts <= RetryDelays.Count)
            {
                row.Status = OpdsDownloadJobStatus.Queued;
                row.NextAttemptUtc = _clock() + RetryDelays[row.Attempts - 1];
                row.Error = message;
                context.SaveChanges();
                return OpdsDownloadJobStatus.Queued;
            }

            return Finish(context, row, OpdsDownloadJobStatus.Failed, message);
        }
    }

    private async Task<(int? BookId, int? IssueId)> ImportAsync(int catalogId, OpdsEntry entry, string path, OpdsTarget target, CancellationToken ct)
    {
        if (!_useHeavyLane)
        {
            return await _downloads.ImportAndRecordAsync(catalogId, entry, path, target, requireImport: true).ConfigureAwait(false);
        }

        using var slot = HeavyJobLane.Activate(await HeavyJobLane.Shared.EnterAsync(userStarted: true, ct).ConfigureAwait(false));
        return await _downloads.ImportAndRecordAsync(catalogId, entry, path, target, requireImport: true).ConfigureAwait(false);
    }

    public static string FileNameFor(OpdsEntry entry, OpdsTarget target)
    {
        if (target == OpdsTarget.Books)
        {
            return string.IsNullOrWhiteSpace(entry.Author) ? entry.Title : $"{entry.Title} - {entry.Author}";
        }

        return !string.IsNullOrWhiteSpace(entry.Series) && entry.SeriesIndex is float index
            ? $"{entry.Series} {index.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}"
            : entry.Title;
    }

    public static bool IsPermanent(Exception ex) => ex switch
    {
        UnauthorizedAccessException => true,
        InvalidDataException => true,
        HttpRequestException { StatusCode: HttpStatusCode code } => (int)code is >= 400 and < 500 and not 408 and not 429,
        _ => false,
    };

    private static string Describe(Exception ex, bool downloaded) => ex switch
    {
        UnauthorizedAccessException => "The catalog asked for a username and password, or rejected the ones saved.",
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } => "The catalog no longer has this file.",
        _ when downloaded => $"Downloaded, but it could not be added to the library: {ex.Message}",
        _ => ex.Message,
    };

    private OpdsDownloadJobStatus Finish(PaperbunkrDbContext context, OpdsDownloadJob job, OpdsDownloadJobStatus status, string? error)
    {
        job.Status = status;
        job.Error = error;
        job.NextAttemptUtc = null;
        job.FinishedUtc = _clock();
        context.SaveChanges();
        return status;
    }

    private void Update(int jobId, Action<OpdsDownloadJob> change)
    {
        using var context = _contextFactory();
        change(context.OpdsDownloadJobs.First(j => j.Id == jobId));
        context.SaveChanges();
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
