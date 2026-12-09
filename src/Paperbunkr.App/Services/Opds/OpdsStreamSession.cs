using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Opds;

public interface IOpdsProgressPusher
{
    bool Supports(OpdsStream stream);

    Task PushAsync(OpdsStream stream, int pageIndex, int pageCount, OpdsCredentials? credentials, CancellationToken ct);
}

public sealed partial class KomgaProgressPusher(OpdsClient client) : IOpdsProgressPusher
{
    [GeneratedRegex(@"^(?<root>.*?)/opds/v[\d.]+/books/(?<id>[^/]+)/pages/", RegexOptions.IgnoreCase)]
    private static partial Regex KomgaPages();

    public static Uri? ProgressUrl(OpdsStream stream)
    {
        var match = KomgaPages().Match(stream.HrefTemplate);
        return match.Success ? new Uri($"{match.Groups["root"].Value}/api/v1/books/{match.Groups["id"].Value}/read-progress") : null;
    }

    public bool Supports(OpdsStream stream) => ProgressUrl(stream) is not null;

    public Task PushAsync(OpdsStream stream, int pageIndex, int pageCount, OpdsCredentials? credentials, CancellationToken ct)
    {
        var url = ProgressUrl(stream) ?? throw new InvalidOperationException("Not a Komga page link.");
        bool completed = pageCount > 0 && pageIndex >= pageCount - 1;
        string json = completed
            ? "{\"completed\":true}"
            : $"{{\"page\":{pageIndex + 1},\"completed\":false}}";
        return client.SendJsonAsync(HttpMethod.Patch, url, json, credentials, ct);
    }
}

public sealed class OpdsStreamSession : IDisposable
{
    public const int PrefetchAhead = 2;
    public const int KeepAround = 4;

    private readonly OpdsClient _client;
    private readonly OpdsCatalog _catalog;
    private readonly OpdsEntry _entry;
    private readonly OpdsStream _stream;
    private readonly OpdsCredentials? _credentials;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly IReadOnlyList<IOpdsProgressPusher> _pushers;
    private readonly Func<DateTime> _clock;
    private readonly Dictionary<int, Task<byte[]>> _pages = new();
    private readonly object _gate = new();
    private readonly CancellationTokenSource _life = new();

    public OpdsStreamSession(
        OpdsCatalog catalog,
        OpdsEntry entry,
        OpdsClient? client = null,
        OpdsCredentials? credentials = null,
        Func<PaperbunkrDbContext>? contextFactory = null,
        IReadOnlyList<IOpdsProgressPusher>? pushers = null,
        Func<DateTime>? clock = null)
    {
        _stream = entry.Stream ?? throw new ArgumentException("This entry cannot be streamed.", nameof(entry));
        _catalog = catalog;
        _entry = entry;
        _client = client ?? new OpdsClient();
        _credentials = credentials;
        _contextFactory = contextFactory ?? PaperbunkrDb.CreateContext;
        _pushers = pushers ?? [new KomgaProgressPusher(_client)];
        _clock = clock ?? (() => DateTime.UtcNow);
    }

    public static bool CanStream(OpdsEntry entry) => entry.Stream is not null;

    public int PageCount => _stream.Count;

    public bool SyncsProgressToServer => _pushers.Any(p => p.Supports(_stream));

    public int StartPage()
    {
        int local;
        using (var context = _contextFactory())
        {
            local = context.OpdsStreamProgresses.Where(p => p.CatalogId == _catalog.Id && p.EntryId == _entry.Id).Select(p => (int?)p.LastPage).FirstOrDefault() ?? 0;
        }

        int server = _stream.LastRead is int lastRead ? lastRead - 1 : 0;
        int start = Math.Max(local, server);
        return PageCount > 0 ? Math.Clamp(start, 0, PageCount - 1) : Math.Max(start, 0);
    }

    public Task<byte[]> GetPageAsync(int pageIndex, CancellationToken ct = default)
    {
        if (pageIndex < 0 || (PageCount > 0 && pageIndex >= PageCount))
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex));
        }

        Task<byte[]> page;
        lock (_gate)
        {
            page = Fetch(pageIndex);
            for (int next = pageIndex + 1; next <= pageIndex + PrefetchAhead && (PageCount == 0 || next < PageCount); next++)
            {
                Fetch(next);
            }

            foreach (int far in _pages.Keys.Where(k => Math.Abs(k - pageIndex) > KeepAround).ToList())
            {
                _pages.Remove(far);
            }
        }

        return page.WaitAsync(ct);
    }

    public IReadOnlyCollection<int> CachedPages
    {
        get
        {
            lock (_gate)
            {
                return _pages.Keys.OrderBy(k => k).ToList();
            }
        }
    }

    private Task<byte[]> Fetch(int pageIndex)
    {
        if (_pages.TryGetValue(pageIndex, out var existing) && !existing.IsFaulted && !existing.IsCanceled)
        {
            return existing;
        }

        var task = _client.GetBytesAsync(_stream.PageUrl(pageIndex), _credentials, _life.Token);
        _pages[pageIndex] = task;
        _ = task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        return task;
    }

    public async Task SaveProgressAsync(int pageIndex, CancellationToken ct = default)
    {
        using (var context = _contextFactory())
        {
            var row = context.OpdsStreamProgresses.FirstOrDefault(p => p.CatalogId == _catalog.Id && p.EntryId == _entry.Id);
            if (row is null)
            {
                row = new OpdsStreamProgress { CatalogId = _catalog.Id, EntryId = _entry.Id };
                context.OpdsStreamProgresses.Add(row);
            }

            row.Title = _entry.Title.Length <= 500 ? _entry.Title : _entry.Title[..500];
            row.LastPage = pageIndex;
            row.PageCount = PageCount;
            row.UpdatedUtc = _clock();
            context.SaveChanges();
        }

        foreach (var pusher in _pushers.Where(p => p.Supports(_stream)))
        {
            try
            {
                await pusher.PushAsync(_stream, pageIndex, PageCount, _credentials, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or UnauthorizedAccessException or TaskCanceledException)
            {
            }
        }
    }

    public void Dispose()
    {
        _life.Cancel();
        _life.Dispose();
        lock (_gate)
        {
            _pages.Clear();
        }
    }
}
