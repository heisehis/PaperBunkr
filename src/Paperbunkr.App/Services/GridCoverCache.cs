using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services.Performance;

namespace Paperbunkr.App.Services;

internal sealed class GridCoverCache
{
    public static readonly GridCoverCache Shared = new(BudgetBytes);

    public static long BudgetBytes => ImageMemoryBudget.GridBytes;

    public const int MinBucket = 96;
    public const int MaxBucket = 320;
    public const int BucketStep = 64;

    private sealed record Entry((string Stem, int Bucket) Key, Bitmap Bitmap, long Bytes);

    private sealed class LeaseState
    {
        public int Count;
        public bool Evicted;
    }

    private readonly object _gate = new();
    private readonly long _budgetBytes;
    private readonly LinkedList<Entry> _lru = new();
    private readonly Dictionary<(string Stem, int Bucket), LinkedListNode<Entry>> _map = new();

    private readonly ConditionalWeakTable<Bitmap, LeaseState> _leases = new();
    private long _bytes;

    public GridCoverCache(long budgetBytes)
    {
        if (budgetBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(budgetBytes));
        }

        _budgetBytes = budgetBytes;
    }

    public long Bytes
    {
        get { lock (_gate) { return _bytes; } }
    }

    public int Count
    {
        get { lock (_gate) { return _map.Count; } }
    }

    public static int BucketFor(double displayWidthDip, double renderScaling)
    {
        double pixels = Math.Max(1, displayWidthDip) * Math.Max(1, renderScaling);
        int bucket = (int)(Math.Ceiling(pixels / BucketStep) * BucketStep);
        return Math.Clamp(bucket, MinBucket, MaxBucket);
    }

    public static long EstimateBytes(Bitmap bitmap) => (long)bitmap.PixelSize.Width * bitmap.PixelSize.Height * 4;

    public bool TryGet(string stem, int bucket, out Bitmap? bitmap)
    {
        lock (_gate)
        {
            if (_map.TryGetValue((stem, bucket), out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                bitmap = node.Value.Bitmap;
                return true;
            }
        }

        bitmap = null;
        return false;
    }

    public bool TryLease(string stem, int bucket, out Bitmap? bitmap)
    {
        lock (_gate)
        {
            if (_map.TryGetValue((stem, bucket), out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                bitmap = node.Value.Bitmap;
                _leases.GetOrCreateValue(bitmap).Count++;
                return true;
            }
        }

        bitmap = null;
        return false;
    }

    public void Release(Bitmap bitmap)
    {
        bool dispose = false;
        lock (_gate)
        {
            if (_leases.TryGetValue(bitmap, out var state))
            {
                state.Count = Math.Max(0, state.Count - 1);
                if (state.Count == 0)
                {
                    dispose = state.Evicted;
                    _leases.Remove(bitmap);
                }
            }
        }

        if (dispose)
        {
            DisposeQuietly(bitmap);
        }
    }

    internal int LeaseCount(Bitmap bitmap)
    {
        lock (_gate)
        {
            return _leases.TryGetValue(bitmap, out var state) ? state.Count : 0;
        }
    }

    public Bitmap Add(string stem, int bucket, Bitmap decoded) => Add(stem, bucket, decoded, EstimateBytes(decoded));

    public Bitmap Add(string stem, int bucket, Bitmap decoded, long bytes)
    {
        List<Bitmap>? doomed = null;
        lock (_gate)
        {
            var key = (stem, bucket);
            if (_map.TryGetValue(key, out var existing))
            {
                _lru.Remove(existing);
                _lru.AddFirst(existing);
                return existing.Value.Bitmap;
            }

            var node = _lru.AddFirst(new Entry(key, decoded, bytes));
            _map[key] = node;
            _bytes += bytes;

            while (_bytes > _budgetBytes && _lru.Count > 1)
            {
                EvictLocked(_lru.Last!, ref doomed);
            }
        }

        DisposeAll(doomed);
        return decoded;
    }

    public void Remove(string stem)
    {
        List<Bitmap>? doomed = null;
        lock (_gate)
        {
            var matches = new List<LinkedListNode<Entry>>();
            foreach (var pair in _map)
            {
                if (string.Equals(pair.Key.Stem, stem, StringComparison.Ordinal))
                {
                    matches.Add(pair.Value);
                }
            }

            foreach (var node in matches)
            {
                EvictLocked(node, ref doomed);
            }
        }

        DisposeAll(doomed);
    }

    public void Trim(long targetBytes)
    {
        List<Bitmap>? doomed = null;
        lock (_gate)
        {
            while (_bytes > Math.Max(0, targetBytes) && _lru.Count > 0)
            {
                EvictLocked(_lru.Last!, ref doomed);
            }
        }

        DisposeAll(doomed);
    }

    public void Clear() => Trim(0);

    private void EvictLocked(LinkedListNode<Entry> node, ref List<Bitmap>? doomed)
    {
        var entry = node.Value;
        _lru.Remove(node);
        _map.Remove(entry.Key);
        _bytes -= entry.Bytes;

        if (_leases.TryGetValue(entry.Bitmap, out var state) && state.Count > 0)
        {
            state.Evicted = true;
        }
        else
        {
            (doomed ??= new List<Bitmap>()).Add(entry.Bitmap);
        }
    }

    private static void DisposeAll(List<Bitmap>? doomed)
    {
        if (doomed is null)
        {
            return;
        }

        foreach (var bitmap in doomed)
        {
            DisposeQuietly(bitmap);
        }
    }

    private static void DisposeQuietly(Bitmap bitmap)
    {
        try
        {
            bitmap.Dispose();
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
        {
        }
    }
}
