using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using cYo.Projects.ComicRack.Engine.IO.Provider.Readers;
using Paperbunkr.Sharing.Client;

namespace Paperbunkr.App.Services.Sharing;

public sealed class RemotePageFetcher : IDisposable
{
    private readonly Func<int, ShareClient> _clientFor;
    private readonly PeerPageCache _cache;
    private readonly SemaphoreSlim _slots;
    private readonly ConcurrentDictionary<(int Source, int Issue, int Page), Lazy<Task<byte[]?>>> _inflight = new();

    public RemotePageFetcher(Func<int, ShareClient> clientFor, PeerPageCache cache, int maxConcurrent = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrent, 1);
        _clientFor = clientFor;
        _cache = cache;
        MaxConcurrent = maxConcurrent;
        _slots = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    public int MaxConcurrent { get; }

    public int InFlight => MaxConcurrent - _slots.CurrentCount;

    public int PeakInFlight { get; private set; }

    public byte[]? GetPage(int sourceId, int remoteIssueId, int pageIndex, CancellationToken cancellationToken)
    {
        if (_cache.TryGet(sourceId, remoteIssueId, pageIndex, out byte[]? cached))
        {
            return cached;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var key = (sourceId, remoteIssueId, pageIndex);
        Lazy<Task<byte[]?>> shared = _inflight.GetOrAdd(key, k => new Lazy<Task<byte[]?>>(() => FetchAsync(k.Source, k.Issue, k.Page)));
        try
        {
            Task<byte[]?> task = shared.Value;
            task.Wait(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return task.Result;
        }
        catch (AggregateException ex) when (ex.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
        finally
        {
            if (shared.IsValueCreated && shared.Value.IsCompleted)
            {
                _inflight.TryRemove(key, out _);
            }
        }
    }

    public async Task<int> GetPageCountAsync(int sourceId, int remoteIssueId, CancellationToken cancellationToken)
    {
        var pages = await _clientFor(sourceId).GetPagesAsync(remoteIssueId, cancellationToken).ConfigureAwait(false);
        return pages.PageCount;
    }

    public void Dispose() => _slots.Dispose();

    private async Task<byte[]?> FetchAsync(int sourceId, int remoteIssueId, int pageIndex)
    {
        await _slots.WaitAsync().ConfigureAwait(false);
        try
        {
            PeakInFlight = Math.Max(PeakInFlight, InFlight);

            if (_cache.TryGet(sourceId, remoteIssueId, pageIndex, out byte[]? cached))
            {
                return cached;
            }

            byte[]? bytes = await _clientFor(sourceId).GetPageBytesAsync(remoteIssueId, pageIndex).ConfigureAwait(false);
            if (bytes is { Length: > 0 })
            {
                _cache.Put(sourceId, remoteIssueId, pageIndex, bytes);
            }

            return bytes;
        }
        finally
        {
            _slots.Release();
        }
    }
}

internal sealed class RemoteImageProvider : ImageProvider
{
    private readonly int _pageCount;
    private readonly Func<int, byte[]?> _readPage;
    private readonly string _hash;

    public RemoteImageProvider(int sourceId, int remoteIssueId, int pageCount, Func<int, byte[]?> readPage)
    {
        _pageCount = pageCount;
        _readPage = readPage;
        _hash = $"remote:{sourceId}:{remoteIssueId}:{pageCount}";
        SourceKey = $"remote://{sourceId}/{remoteIssueId}";
    }

    public string SourceKey { get; }

    public override bool IsSlow => true;

    public override string CreateHash() => _hash;

    protected override void OnCheckSource()
    {
    }

    protected override void OnParse()
    {
        for (int i = 0; i < _pageCount; i++)
        {
            FireIndexReady(new ProviderImageInfo(i, i.ToString(), 0));
        }
    }

    protected override byte[] OnRetrieveSourceByteImage(int index) =>
        _readPage(index) ?? throw new InvalidOperationException($"Page {index} is no longer available from the host.");
}

internal sealed class RemoteAccessorSession : IComicAccessorSession
{
    private readonly Func<int, CancellationToken, byte[]?> _read;
    private readonly CancellationTokenSource _cts = new();

    public RemoteAccessorSession(int count, Func<int, CancellationToken, byte[]?> read)
    {
        Count = count;
        _read = read;
    }

    public int Count { get; }

    public byte[] ReadEntryBytes(string entryName)
    {
        if (!int.TryParse(entryName, out int page))
        {
            throw new ArgumentException("Remote entries are addressed by page index.", nameof(entryName));
        }

        return _read(page, _cts.Token) ?? throw new InvalidOperationException($"Page {page} is no longer available from the host.");
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
