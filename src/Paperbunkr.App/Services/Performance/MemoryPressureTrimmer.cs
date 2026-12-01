using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Paperbunkr.App.Services.Performance;

public sealed class MemoryPressureTrimmer
{
    public const int ThresholdPercent = 85;
    public const double TrimToFraction = 0.5;

    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan TrimInterval = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan CollectInterval = TimeSpan.FromMinutes(2);

    public static MemoryPressureTrimmer Shared { get; } = new(
        () => SystemMemory.LoadPercent,
        () => Stopwatch.GetElapsedTime(0),
        TrimCoverCaches,
        ReadPrivateBytes,
        () => GC.Collect(2, GCCollectionMode.Optimized, blocking: false),
        work => Task.Run(work));

    private readonly Func<int> _loadPercent;
    private readonly Func<TimeSpan> _now;
    private readonly Action _trim;
    private readonly Func<long> _privateBytes;
    private readonly Action _requestCollection;
    private readonly Action<Action> _runInBackground;

    private readonly object _gate = new();
    private TimeSpan? _lastCheck;
    private TimeSpan? _lastTrim;
    private TimeSpan? _lastCollect;
    private int _consecutiveHigh;
    private int _trimming;

    public MemoryPressureTrimmer(
        Func<int> loadPercent,
        Func<TimeSpan> now,
        Action trim,
        Func<long> privateBytes,
        Action requestCollection,
        Action<Action> runInBackground)
    {
        _loadPercent = loadPercent;
        _now = now;
        _trim = trim;
        _privateBytes = privateBytes;
        _requestCollection = requestCollection;
        _runInBackground = runInBackground;
    }

    public int TrimCount { get; private set; }

    public void Check()
    {
        lock (_gate)
        {
            var now = _now();
            if (_lastCheck is { } last && now - last < CheckInterval)
            {
                return;
            }

            _lastCheck = now;
            _consecutiveHigh = _loadPercent() >= ThresholdPercent ? _consecutiveHigh + 1 : 0;
            if (_consecutiveHigh < 2 || (_lastTrim is { } lastTrim && now - lastTrim < TrimInterval))
            {
                return;
            }

            _lastTrim = now;
            _consecutiveHigh = 0;
            TrimCount++;
        }

        if (Interlocked.Exchange(ref _trimming, 1) == 1)
        {
            return;
        }

        _runInBackground(() =>
        {
            try
            {
                long before = _privateBytes();
                _trim();
                if (_privateBytes() >= before && CollectIsDue())
                {
                    _requestCollection();
                }
            }
            finally
            {
                Interlocked.Exchange(ref _trimming, 0);
            }
        });
    }

    private bool CollectIsDue()
    {
        lock (_gate)
        {
            var now = _now();
            if (_lastCollect is { } last && now - last < CollectInterval)
            {
                return false;
            }

            _lastCollect = now;
            return true;
        }
    }

    private static void TrimCoverCaches()
    {
        GridCoverCache.Shared.Trim((long)(GridCoverCache.BudgetBytes * TrimToFraction));
        CoverImageCache.Trim(TrimToFraction);
        BookCoverImageCache.Trim(TrimToFraction);
    }

    private static long ReadPrivateBytes()
    {
        using var process = Process.GetCurrentProcess();
        return process.PrivateMemorySize64;
    }
}
