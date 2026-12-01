using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Paperbunkr.App.Services.Reader;

public enum StagingAction
{
    None,

    Ensure,

    Discard,
}

public sealed record StagingTarget(int IssueId, string? FilePath, bool IsRemote, bool FileIsMissing);

public sealed class NextIssueStager : IDisposable
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(2);

    public const int StageWhenRemainingAtMost = 2;

    public const int DiscardWhenRemainingAtLeast = 5;

    private readonly Func<int, int?, int?, int?, ReadingQueue?, StagingTarget?> _resolveNext;
    private readonly Func<string, int?, ReaderImagePipeline?> _open;
    private readonly Func<string, string?> _stampOf;
    private readonly Action<ReaderImagePipeline> _dispose;
    private readonly Func<DateTime> _utcNow;
    private readonly object _gate = new();

    private int _generation;
    private int? _stagedForIssueId;
    private int? _stagedIssueId;
    private ReaderImagePipeline? _pipeline;
    private string? _stagedStamp;
    private DateTime _lastTouchedUtc;
    private Timer? _idleTimer;
    private Task _pendingWork = Task.CompletedTask;
    private bool _disposed;

    public NextIssueStager(
        Func<int, int?, int?, StagingTarget?> resolveNext,
        Func<string, int?, ReaderImagePipeline?>? open = null,
        Func<string, string?>? stampOf = null,
        Action<ReaderImagePipeline>? dispose = null,
        Func<DateTime>? utcNow = null)
        : this((issueId, seriesId, readingListId, _) => resolveNext(issueId, seriesId, readingListId), open, stampOf, dispose, utcNow)
    {
    }

    public NextIssueStager(
        Func<int, int?, int?, int?, StagingTarget?> resolveNext,
        Func<string, int?, ReaderImagePipeline?>? open = null,
        Func<string, string?>? stampOf = null,
        Action<ReaderImagePipeline>? dispose = null,
        Func<DateTime>? utcNow = null)
        : this((issueId, seriesId, listId, eventId, _) => resolveNext(issueId, seriesId, listId, eventId), open, stampOf, dispose, utcNow)
    {
    }

    public NextIssueStager(
        Func<int, int?, int?, int?, ReadingQueue?, StagingTarget?> resolveNext,
        Func<string, int?, ReaderImagePipeline?>? open = null,
        Func<string, string?>? stampOf = null,
        Action<ReaderImagePipeline>? dispose = null,
        Func<DateTime>? utcNow = null)
    {
        _resolveNext = resolveNext;
        _open = open ?? ((path, limit) => ReaderImagePipeline.TryOpen(path, limit));
        _stampOf = stampOf ?? DefaultStampOf;
        _dispose = dispose ?? (p => p.Dispose());
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public static StagingAction EvaluatePosition(int position, int pageCount)
    {
        if (pageCount <= 0 || position < 0)
        {
            return StagingAction.None;
        }

        int remaining = pageCount - 1 - position;
        if (remaining <= StageWhenRemainingAtMost)
        {
            return StagingAction.Ensure;
        }

        return remaining >= DiscardWhenRemainingAtLeast ? StagingAction.Discard : StagingAction.None;
    }

    internal static string? DefaultStampOf(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? $"{info.Length}:{info.LastWriteTimeUtc.Ticks}" : null;
    }

    public bool HasStaged
    {
        get { lock (_gate) { return _pipeline is not null; } }
    }

    public int? StagedIssueId
    {
        get { lock (_gate) { return _pipeline is not null ? _stagedIssueId : null; } }
    }

    internal Task PendingWork
    {
        get { lock (_gate) { return _pendingWork; } }
    }

    public void EnsureStaged(int currentIssueId, int? seriesId, int? readingListId, int? memoryLimitMb, int viewportWidth, int? storyEventId = null, ReadingQueue? queue = null)
    {
        int generation;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (_stagedForIssueId == currentIssueId)
            {
                _lastTouchedUtc = _utcNow();
                return;
            }

            DiscardLocked();
            _stagedForIssueId = currentIssueId;
            generation = ++_generation;
            _lastTouchedUtc = _utcNow();
            _pendingWork = Task.Run(() => Stage(generation, currentIssueId, seriesId, readingListId, storyEventId, memoryLimitMb, viewportWidth, queue));
        }
    }

    private void Stage(int generation, int currentIssueId, int? seriesId, int? readingListId, int? storyEventId, int? memoryLimitMb, int viewportWidth, ReadingQueue? queue)
    {
        ReaderImagePipeline? pipeline = null;
        try
        {
            var target = _resolveNext(currentIssueId, seriesId, readingListId, storyEventId, queue);
            if (target is not { IsRemote: false, FileIsMissing: false, FilePath: { Length: > 0 } path })
            {
                return;
            }

            if (IsStale(generation))
            {
                return;
            }

            string? stamp = _stampOf(path);
            if (stamp is null)
            {
                return;
            }

            pipeline = _open(path, memoryLimitMb);
            if (pipeline is null)
            {
                return;
            }

            pipeline.RecordStats = false;
            pipeline.SetViewportWidth(viewportWidth);
            if (pipeline.PageCount > 0)
            {
                pipeline.SetVirtualizationWindow(0, Math.Min(1, pipeline.PageCount - 1));
            }

            lock (_gate)
            {
                if (_disposed || generation != _generation)
                {
                }
                else
                {
                    _pipeline = pipeline;
                    _stagedIssueId = target.IssueId;
                    _stagedStamp = stamp;
                    _lastTouchedUtc = _utcNow();
                    EnsureIdleTimerLocked();
                    pipeline = null;
                }
            }
        }
        catch
        {
        }
        finally
        {
            if (pipeline is not null)
            {
                SafeDispose(pipeline);
            }
        }
    }

    private bool IsStale(int generation)
    {
        lock (_gate)
        {
            return _disposed || generation != _generation;
        }
    }

    public ReaderImagePipeline? TryAdopt(int issueId, string? filePath)
    {
        ReaderImagePipeline? pipeline;
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            pipeline = _pipeline;
            bool matches = pipeline is not null
                           && _stagedIssueId == issueId
                           && filePath is not null
                           && _stagedStamp is not null
                           && _stampOf(filePath) == _stagedStamp;
            if (!matches)
            {
                DiscardLocked();
                return null;
            }

            _pipeline = null;
            _stagedIssueId = null;
            _stagedForIssueId = null;
            _stagedStamp = null;
            _generation++;
            StopIdleTimerLocked();
        }

        pipeline!.RecordStats = true;
        return pipeline;
    }

    public void Discard()
    {
        lock (_gate)
        {
            DiscardLocked();
        }
    }

    internal void ExpireIfIdle()
    {
        lock (_gate)
        {
            if (_pipeline is not null && _utcNow() - _lastTouchedUtc >= IdleTimeout)
            {
                DiscardLocked();
            }
        }
    }

    private void DiscardLocked()
    {
        _generation++;
        var pipeline = _pipeline;
        _pipeline = null;
        _stagedIssueId = null;
        _stagedForIssueId = null;
        _stagedStamp = null;
        StopIdleTimerLocked();
        if (pipeline is not null)
        {
            _ = Task.Run(() => SafeDispose(pipeline));
        }
    }

    private void SafeDispose(ReaderImagePipeline pipeline)
    {
        try
        {
            _dispose(pipeline);
        }
        catch
        {
        }
    }

    private void EnsureIdleTimerLocked()
    {
        _idleTimer ??= new Timer(_ => ExpireIfIdle(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    private void StopIdleTimerLocked()
    {
        _idleTimer?.Dispose();
        _idleTimer = null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            DiscardLocked();
            _disposed = true;
        }
    }
}
