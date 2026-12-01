using System;
using Avalonia.Threading;

namespace Paperbunkr.App.Services.Reader;

public sealed class ReaderActivityTracker
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(10);

    private readonly ReadingSessionClock _clock = new();
    private readonly Func<DateTime> _now;
    private readonly bool _useTimer;
    private DispatcherTimer? _timer;
    private bool _running;

    public ReaderActivityTracker(Func<DateTime>? now = null, bool useTimer = true)
    {
        _now = now ?? (() => DateTime.Now);
        _useTimer = useTimer;
    }

    public void Start()
    {
        var now = _now();
        _clock.Reset(now);
        _running = true;
        if (!_useTimer)
        {
            return;
        }

        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = TickInterval };
            _timer.Tick += (_, _) => Tick();
        }

        _timer.Start();
    }

    public void NoteInput()
    {
        if (_running)
        {
            _clock.NoteInput(_now());
        }
    }

    public void Tick()
    {
        if (_running)
        {
            _clock.Tick(_now(), present: true);
        }
    }

    public int Stop()
    {
        if (!_running)
        {
            return 0;
        }

        Tick();
        _running = false;
        _timer?.Stop();
        return (int)Math.Floor(_clock.ActiveTime.TotalSeconds);
    }
}
