using Microsoft.Extensions.Hosting;
using Paperbunkr.Data;

namespace Paperbunkr.Daemon.Services;

public sealed class AcquisitionService(AcquisitionCycle cycle, Func<PaperbunkrDbContext> createContext, Func<DateTime>? now = null, DownloadTracker? downloads = null, ScrapeSweeper? scrapes = null) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan DownloadTick = TimeSpan.FromSeconds(10);
    private readonly Func<DateTime> _now = now ?? (() => DateTime.UtcNow);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _runRequested;
    private DateTime _lastRun = DateTime.MinValue;

    public void RunNow() => Interlocked.Exchange(ref _runRequested, 1);

    public async Task RunNowAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Interlocked.Exchange(ref _runRequested, 0);
            _lastRun = _now();
            await cycle.RunAsync(manual: true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.WhenAll(SearchLoopAsync(stoppingToken), DownloadLoopAsync(stoppingToken)).ConfigureAwait(false);
    }

    private async Task SearchLoopAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Tick);
        try
        {
            do
            {
                await TickAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task DownloadLoopAsync(CancellationToken stoppingToken)
    {
        if (downloads is null && scrapes is null)
        {
            return;
        }

        using var timer = new PeriodicTimer(DownloadTick);
        try
        {
            do
            {
                await DownloadTickAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async Task DownloadTickAsync(CancellationToken cancellationToken)
    {
        if (downloads is not null && (downloads.HasActiveDownloads() || downloads.HasPendingReport))
        {
            await downloads.TickAsync(cancellationToken).ConfigureAwait(false);
        }

        if (scrapes is not null && scrapes.HasWork())
        {
            await scrapes.SweepAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task TickAsync(CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            bool manual = Interlocked.Exchange(ref _runRequested, 0) == 1;

            if (!manual && !IntervalElapsed())
            {
                return;
            }

            _lastRun = _now();
            await cycle.RunAsync(manual, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IntervalElapsed()
    {
        int minutes;
        bool enabled;
        using (var context = createContext())
        {
            var settings = context.GetOrCreateAcquisitionSettings();
            minutes = Math.Max(15, settings.PollIntervalMinutes);
            enabled = settings.Enabled;
        }

        if (!enabled)
        {
            return false;
        }

        int backoff = 1 << Math.Min(cycle.ConsecutiveIndexerFailures, 3);
        return _now() - _lastRun >= TimeSpan.FromMinutes(minutes * backoff);
    }
}
