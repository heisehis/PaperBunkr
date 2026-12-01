using System.Net;
using System.Net.Http;

namespace Paperbunkr.Data.ComicVine;

public enum ComicVineRequestPriority
{
    High = 0,
    Low = 1,
}

public sealed class ComicVineRateLimitHandler : DelegatingHandler
{
    public static readonly HttpRequestOptionsKey<ComicVineRequestPriority> PriorityKey = new("Paperbunkr.ComicVine.Priority");

    public sealed class Options
    {
        public TimeSpan MinSpacing { get; init; } = TimeSpan.FromMilliseconds(1100);
        public int HourlyLimit { get; init; } = 200;
        public int LowPriorityLimit { get; init; } = 150;
        public TimeSpan Window { get; init; } = TimeSpan.FromHours(1);
        public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(20);
        public IReadOnlyList<TimeSpan> CoolOffs { get; init; } =
            [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];
        public TimeSpan ForegroundQuietPeriod { get; init; } = TimeSpan.Zero;

        public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.UtcNow;
        public Func<TimeSpan, CancellationToken, Task> Delay { get; init; } = (t, ct) => Task.Delay(t, ct);
    }

    private sealed class Waiter
    {
        public readonly TaskCompletionSource Granted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly Options _options;
    private readonly object _gate = new();
    private readonly Queue<Waiter> _high = new();
    private readonly Queue<Waiter> _low = new();
    private readonly List<DateTimeOffset> _grants = new();
    private DateTimeOffset _lastGrant = DateTimeOffset.MinValue;
    private DateTimeOffset _lastHighGrant = DateTimeOffset.MinValue;
    private DateTimeOffset _pausedUntil = DateTimeOffset.MinValue;
    private int _consecutiveViolations;
    private bool _pumping;
    private CancellationTokenSource? _waitCts;

    public ComicVineRateLimitHandler(HttpMessageHandler innerHandler, Options? options = null)
        : base(innerHandler)
    {
        _options = options ?? new Options();
    }

    public DateTimeOffset? PausedUntil
    {
        get
        {
            lock (_gate)
            {
                return _options.Now() < _pausedUntil ? _pausedUntil : null;
            }
        }
    }

    public void ReportRateLimited(TimeSpan? retryAfter = null)
    {
        lock (_gate)
        {
            var coolOff = retryAfter ?? _options.CoolOffs[Math.Min(_consecutiveViolations, _options.CoolOffs.Count - 1)];
            _consecutiveViolations++;
            var until = _options.Now() + coolOff;
            if (until > _pausedUntil)
            {
                _pausedUntil = until;
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var priority = request.Options.TryGetValue(PriorityKey, out var p) ? p : ComicVineRequestPriority.High;
        await AcquireSlotAsync(priority, cancellationToken).ConfigureAwait(false);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.RequestTimeout);

        var response = await base.SendAsync(request, timeout.Token).ConfigureAwait(false);

        if (response.StatusCode is HttpStatusCode.TooManyRequests or (HttpStatusCode)420)
        {
            var retryAfter = response.Headers.RetryAfter?.Delta;
            ReportRateLimited(retryAfter);
        }
        else if (response.IsSuccessStatusCode)
        {
            lock (_gate)
            {
                _consecutiveViolations = 0;
            }
        }

        return response;
    }

    private async Task AcquireSlotAsync(ComicVineRequestPriority priority, CancellationToken cancellationToken)
    {
        var waiter = new Waiter();
        using var registration = cancellationToken.Register(() => waiter.Granted.TrySetCanceled(cancellationToken));

        bool startPump;
        lock (_gate)
        {
            (priority == ComicVineRequestPriority.High ? _high : _low).Enqueue(waiter);
            _waitCts?.Cancel();
            startPump = !_pumping;
            _pumping = true;
        }

        if (startPump)
        {
            _ = Task.Run(PumpAsync);
        }

        await waiter.Granted.Task.ConfigureAwait(false);
    }

    private async Task PumpAsync()
    {
        while (true)
        {
            Waiter? granted = null;
            TimeSpan wait = TimeSpan.Zero;
            CancellationTokenSource? cts = null;

            lock (_gate)
            {
                DropCancelled(_high);
                DropCancelled(_low);

                var queue = _high.Count > 0 ? _high : _low.Count > 0 ? _low : null;
                if (queue is null)
                {
                    _pumping = false;
                    return;
                }

                var now = _options.Now();
                _grants.RemoveAll(g => now - g >= _options.Window);

                if (now < _pausedUntil)
                {
                    wait = _pausedUntil - now;
                }

                var sinceLast = now - _lastGrant;
                if (sinceLast < _options.MinSpacing)
                {
                    wait = Max(wait, _options.MinSpacing - sinceLast);
                }

                bool isLow = ReferenceEquals(queue, _low);
                if (isLow && _options.ForegroundQuietPeriod > TimeSpan.Zero && _lastHighGrant != DateTimeOffset.MinValue)
                {
                    var sinceHigh = now - _lastHighGrant;
                    if (sinceHigh < _options.ForegroundQuietPeriod)
                    {
                        wait = Max(wait, _options.ForegroundQuietPeriod - sinceHigh);
                    }
                }

                int limit = isLow ? _options.LowPriorityLimit : _options.HourlyLimit;
                if (_grants.Count >= limit)
                {
                    var frees = _grants[_grants.Count - limit] + _options.Window;
                    wait = Max(wait, frees - now);
                }

                if (wait <= TimeSpan.Zero)
                {
                    granted = queue.Dequeue();
                    _grants.Add(now);
                    _lastGrant = now;
                    if (!isLow)
                    {
                        _lastHighGrant = now;
                    }
                }
                else
                {
                    cts = new CancellationTokenSource();
                    _waitCts = cts;
                }
            }

            if (granted is not null)
            {
                if (!granted.Granted.TrySetResult())
                {
                    lock (_gate)
                    {
                        if (_grants.Count > 0)
                        {
                            _grants.RemoveAt(_grants.Count - 1);
                        }
                    }
                }

                continue;
            }

            try
            {
                await _options.Delay(wait, cts!.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_waitCts, cts))
                    {
                        _waitCts = null;
                    }
                }

                cts!.Dispose();
            }
        }
    }

    private static void DropCancelled(Queue<Waiter> queue)
    {
        while (queue.Count > 0 && queue.Peek().Granted.Task.IsCanceled)
        {
            queue.Dequeue();
        }
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
