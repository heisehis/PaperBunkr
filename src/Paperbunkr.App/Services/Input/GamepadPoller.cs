using System;
using System.Diagnostics;
using Avalonia.Threading;

namespace Paperbunkr.App.Services.Input;

public interface IGamepadSource
{
    bool TryGetState(int slot, out GamepadState state);
}

public sealed class GamepadPoller
{
    public static readonly TimeSpan ProbeInterval = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(16);

    private readonly IGamepadSource _source;
    private readonly Action<GamepadState, TimeSpan> _onState;
    private readonly Action? _onReset;
    private DispatcherTimer? _timer;
    private long _lastTimestamp;
    private int _slot = -1;
    private TimeSpan _sinceProbe = ProbeInterval;

    public GamepadPoller(IGamepadSource source, Action<GamepadState, TimeSpan> onState, Action? onReset = null)
    {
        _source = source;
        _onState = onState;
        _onReset = onReset;
    }

    public bool IsRunning { get; private set; }

    public int ConnectedSlot => _slot;

    public void Start()
    {
        if (IsRunning)
        {
            return;
        }

        IsRunning = true;
        _sinceProbe = ProbeInterval;
        _lastTimestamp = Stopwatch.GetTimestamp();
        _timer ??= CreateTimer();
        _timer.Start();
    }

    public void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        _timer?.Stop();
        _onReset?.Invoke();
        _slot = -1;
    }

    private DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer { Interval = PollInterval };
        timer.Tick += (_, _) =>
        {
            long now = Stopwatch.GetTimestamp();
            var elapsed = Stopwatch.GetElapsedTime(_lastTimestamp, now);
            _lastTimestamp = now;
            Poll(elapsed);
        };
        return timer;
    }

    internal void Poll(TimeSpan elapsed)
    {
        if (_slot < 0)
        {
            _sinceProbe += elapsed;
            if (_sinceProbe < ProbeInterval)
            {
                return;
            }

            _sinceProbe = TimeSpan.Zero;
            for (int slot = 0; slot < 4; slot++)
            {
                if (_source.TryGetState(slot, out _))
                {
                    _slot = slot;
                    _onReset?.Invoke();
                    break;
                }
            }

            if (_slot < 0)
            {
                return;
            }
        }

        if (!_source.TryGetState(_slot, out var state))
        {
            _slot = -1;
            _onReset?.Invoke();
            _sinceProbe = TimeSpan.Zero;
            return;
        }

        _onState(state, elapsed);
    }
}
