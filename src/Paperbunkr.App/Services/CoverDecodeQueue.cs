using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

internal sealed class CoverDecodeQueue : IDisposable
{
    public enum Priority
    {
        Visible,
        Prefetch,
    }

    public sealed class Ticket
    {
        private readonly CoverDecodeQueue _owner;

        internal Ticket(CoverDecodeQueue owner, Action<Bitmap?> callback)
        {
            _owner = owner;
            Callback = callback;
        }

        internal Action<Bitmap?> Callback { get; }

        internal Job? Job { get; set; }

        internal bool Cancelled { get; set; }

        public void Cancel() => _owner.Cancel(this);
    }

    internal sealed class Job
    {
        public required (string Stem, int Bucket) Key { get; init; }
        public List<Ticket> Waiters { get; } = new();
        public LinkedListNode<Job>? Node { get; set; }
        public bool IsVisible { get; set; }
        public bool Running { get; set; }
        public long EnqueuedAt { get; init; } = System.Diagnostics.Stopwatch.GetTimestamp();
    }

    private readonly object _gate = new();
    private readonly Func<string, int, Bitmap?> _decode;
    private readonly int _visibleCapacity;
    private readonly int _prefetchCapacity;
    private readonly LinkedList<Job> _visible = new();
    private readonly LinkedList<Job> _prefetch = new();
    private readonly Dictionary<(string Stem, int Bucket), Job> _pending = new();
    private readonly List<Thread> _workers = new();
    private bool _shutdown;

    public CoverDecodeQueue(Func<string, int, Bitmap?> decode, int workerCount, int visibleCapacity = 256, int prefetchCapacity = 512)
    {
        _decode = decode;
        _visibleCapacity = visibleCapacity;
        _prefetchCapacity = prefetchCapacity;

        for (int i = 0; i < workerCount; i++)
        {
            var thread = new Thread(WorkerLoop)
            {
                IsBackground = true,
                Name = $"CoverDecode-{i}",
                Priority = ThreadPriority.BelowNormal,
            };
            _workers.Add(thread);
            thread.Start();
        }
    }

    public static readonly CoverDecodeQueue Shared = new(GridCoverDecoder.DecodeAndCache, Math.Clamp(Environment.ProcessorCount * 2, 4, 8));

    public int OverflowDropped { get; private set; }

    public int Dequeued { get; private set; }

    public int QueuedCount
    {
        get { lock (_gate) { return _visible.Count + _prefetch.Count; } }
    }

    public int VisibleQueuedCount
    {
        get { lock (_gate) { return _visible.Count; } }
    }

    public Ticket? Request(string stem, int bucket, Priority priority, Action<Bitmap?>? onDone)
    {
        var dropped = new List<Ticket>();
        Ticket? ticket = onDone is null ? null : new Ticket(this, onDone);
        var key = (stem, bucket);

        lock (_gate)
        {
            if (_pending.TryGetValue(key, out var existing))
            {
                if (ticket is not null)
                {
                    existing.Waiters.Add(ticket);
                    ticket.Job = existing;
                }

                if (!existing.Running && priority == Priority.Visible)
                {
                    existing.Node!.List!.Remove(existing.Node);
                    existing.IsVisible = true;
                    existing.Node = _visible.AddFirst(existing);
                }

                return ticket;
            }

            var job = new Job { Key = key, IsVisible = priority == Priority.Visible };
            if (ticket is not null)
            {
                job.Waiters.Add(ticket);
                ticket.Job = job;
            }

            job.Node = priority == Priority.Visible ? _visible.AddFirst(job) : _prefetch.AddLast(job);
            _pending[key] = job;

            if (_visible.Count > _visibleCapacity)
            {
                DropLast(_visible, dropped);
            }

            if (_prefetch.Count > _prefetchCapacity)
            {
                DropLast(_prefetch, dropped);
            }

            Monitor.Pulse(_gate);
        }

        foreach (var lost in dropped)
        {
            SafeInvoke(lost.Callback, null);
        }

        return ticket;
    }

    public void ClearPrefetch()
    {
        lock (_gate)
        {
            foreach (var job in _prefetch)
            {
                _pending.Remove(job.Key);
            }

            _prefetch.Clear();
        }
    }

    private void DropLast(LinkedList<Job> list, List<Ticket> dropped)
    {
        var last = list.Last!;
        list.RemoveLast();
        _pending.Remove(last.Value.Key);
        OverflowDropped++;
        foreach (var waiter in last.Value.Waiters.Where(w => !w.Cancelled))
        {
            dropped.Add(waiter);
        }
    }

    private void Cancel(Ticket ticket)
    {
        lock (_gate)
        {
            if (ticket.Cancelled)
            {
                return;
            }

            ticket.Cancelled = true;
            var job = ticket.Job;
            if (job is null)
            {
                return;
            }

            job.Waiters.Remove(ticket);
            if (!job.Running && job.IsVisible && job.Waiters.Count == 0 && job.Node is { List: { } list })
            {
                list.Remove(job.Node);
                job.Node = null;
                _pending.Remove(job.Key);
                Dequeued++;
            }
        }
    }

    private Job? TakeNext()
    {
        var node = _visible.First ?? _prefetch.First;
        if (node is null)
        {
            return null;
        }

        node.List!.Remove(node);
        var job = node.Value;
        job.Node = null;
        job.Running = true;
        return job;
    }

    private void WorkerLoop()
    {
        while (true)
        {
            Job? job;
            lock (_gate)
            {
                while (!_shutdown && _visible.Count == 0 && _prefetch.Count == 0)
                {
                    Monitor.Wait(_gate);
                }

                if (_shutdown)
                {
                    return;
                }

                job = TakeNext();
            }

            if (job is not null)
            {
                Process(job);
            }
        }
    }

    internal bool RunOne()
    {
        Job? job;
        lock (_gate)
        {
            job = TakeNext();
        }

        if (job is null)
        {
            return false;
        }

        Process(job);
        return true;
    }

    private void Process(Job job)
    {
        Bitmap? result = null;
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            CoverPipelineStats.DecodeStarted();
            result = _decode(job.Key.Stem, job.Key.Bucket);
        }
        catch
        {
        }

        long finished = System.Diagnostics.Stopwatch.GetTimestamp();
        CoverPipelineStats.DecodeTimed(
            (long)System.Diagnostics.Stopwatch.GetElapsedTime(started, finished).TotalMicroseconds,
            (long)System.Diagnostics.Stopwatch.GetElapsedTime(job.EnqueuedAt, started).TotalMicroseconds);

        Ticket[] waiters;
        lock (_gate)
        {
            _pending.Remove(job.Key);
            waiters = job.Waiters.Where(w => !w.Cancelled).ToArray();
            job.Waiters.Clear();
        }

        foreach (var waiter in waiters)
        {
            SafeInvoke(waiter.Callback, result);
        }
    }

    private static void SafeInvoke(Action<Bitmap?> callback, Bitmap? bitmap)
    {
        try
        {
            callback(bitmap);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _shutdown = true;
            Monitor.PulseAll(_gate);
        }
    }
}
