using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;

namespace Paperbunkr.App.Scraper;

internal sealed class ScrapeTiming
{
    private readonly Func<TimeSpan> _now;
    private readonly object _gate = new();
    private TimeSpan _withUser;
    private TimeSpan _bookStarted;
    private TimeSpan _bookUserStarted;
    private string? _book;
    private int _steps;
    private string _slowestLabel = string.Empty;
    private TimeSpan _slowest;

    public ScrapeTiming()
        : this(StartClock())
    {
    }

    internal ScrapeTiming(Func<TimeSpan> now) => _now = now;

    private static Func<TimeSpan> StartClock()
    {
        var clock = Stopwatch.StartNew();
        return () => clock.Elapsed;
    }

    public void BookStarted(string label)
    {
        lock (_gate)
        {
            CloseBook();
            _book = label;
            _bookStarted = _now();
            _bookUserStarted = _withUser;
            _steps++;
        }
    }

    public async Task<T> WithUserAsync<T>(Func<Task<T>> show)
    {
        TimeSpan start = _now();
        try
        {
            return await show().ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _withUser += _now() - start;
            }
        }
    }

    public string Summary()
    {
        lock (_gate)
        {
            CloseBook();
            TimeSpan total = _now();
            string Seconds(TimeSpan t) => t.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            string slowest = _steps == 0 ? string.Empty : $"; slowest \"{_slowestLabel}\" {Seconds(_slowest)} s working";
            return $"Scrape timing: {_steps} book steps in {Seconds(total)} s - {Seconds(total - _withUser)} s working, {Seconds(_withUser)} s waiting on you{slowest}";
        }
    }

    private void CloseBook()
    {
        if (_book is null)
        {
            return;
        }

        TimeSpan working = (_now() - _bookStarted) - (_withUser - _bookUserStarted);
        if (working >= _slowest)
        {
            _slowest = working;
            _slowestLabel = _book;
        }

        _book = null;
    }
}
