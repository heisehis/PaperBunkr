using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Paperbunkr.App.Services;

public sealed class HeavyJobLane
{
    private sealed class Waiter
    {
        public TaskCompletionSource<bool> Signal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private static readonly AsyncLocal<HeavyJobLane?> s_inside = new();

    private readonly bool _serialize;
    private readonly object _gate = new();
    private readonly LinkedList<Waiter> _userWaiters = new();
    private readonly LinkedList<Waiter> _scheduledWaiters = new();
    private bool _busy;

    public HeavyJobLane(bool serialize = true)
    {
        _serialize = serialize;
    }

    public static HeavyJobLane Shared { get; private set; } = new(serialize: false);

    public static void EnableShared()
    {
        if (!Shared._serialize)
        {
            Shared = new HeavyJobLane();
        }
    }

    public bool IsBusy
    {
        get { lock (_gate) { return _busy; } }
    }

    public int WaitingCount
    {
        get { lock (_gate) { return _userWaiters.Count + _scheduledWaiters.Count; } }
    }

    public bool WouldWait => _serialize && !ReferenceEquals(s_inside.Value, this) && IsBusy;

    public async Task RunAsync(bool userStarted, CancellationToken cancellationToken, Func<Task> work)
    {
        await RunAsync(userStarted, cancellationToken, async () =>
        {
            await work().ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);
    }

    public async Task<T> RunAsync<T>(bool userStarted, CancellationToken cancellationToken, Func<Task<T>> work)
    {
        using var slot = Activate(await EnterAsync(userStarted, cancellationToken).ConfigureAwait(false));
        return await work().ConfigureAwait(false);
    }

    public sealed class Slot : IDisposable
    {
        private HeavyJobLane? _lane;
        private bool _markedInside;

        internal Slot(HeavyJobLane? lane)
        {
            _lane = lane;
        }

        internal void MarkInside()
        {
            if (_lane is not null)
            {
                s_inside.Value = _lane;
                _markedInside = true;
            }
        }

        public void Dispose()
        {
            var lane = Interlocked.Exchange(ref _lane, null);
            if (lane is null)
            {
                return;
            }

            if (_markedInside && ReferenceEquals(s_inside.Value, lane))
            {
                s_inside.Value = null;
            }

            lane.Exit();
        }
    }

    public static Slot Activate(Slot slot)
    {
        slot.MarkInside();
        return slot;
    }

    public async Task<Slot> EnterAsync(bool userStarted, CancellationToken cancellationToken)
    {
        if (!_serialize || ReferenceEquals(s_inside.Value, this))
        {
            return new Slot(null);
        }

        await WaitForTurnAsync(userStarted, cancellationToken).ConfigureAwait(false);
        return new Slot(this);
    }

    private async Task WaitForTurnAsync(bool userStarted, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Waiter waiter;
        LinkedList<Waiter> queue;
        lock (_gate)
        {
            if (!_busy)
            {
                _busy = true;
                return;
            }

            waiter = new Waiter();
            queue = userStarted ? _userWaiters : _scheduledWaiters;
            queue.AddLast(waiter);
        }

        using var registration = cancellationToken.Register(() =>
        {
            bool removed;
            lock (_gate)
            {
                removed = queue.Remove(waiter);
            }

            if (removed)
            {
                waiter.Signal.TrySetCanceled(cancellationToken);
            }
        });

        await waiter.Signal.Task.ConfigureAwait(false);
    }

    private void Exit()
    {
        Waiter? next = null;
        lock (_gate)
        {
            var queue = _userWaiters.Count > 0 ? _userWaiters : _scheduledWaiters;
            if (queue.First is { } node)
            {
                next = node.Value;
                queue.RemoveFirst();
            }
            else
            {
                _busy = false;
            }
        }

        next?.Signal.TrySetResult(true);
    }
}
