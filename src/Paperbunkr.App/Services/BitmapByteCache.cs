using System;
using System.Collections.Generic;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public sealed class BitmapByteCache<TKey> where TKey : notnull
{
    private sealed record Entry(TKey Key, Bitmap Bitmap, long Bytes);

    private readonly object _gate = new();
    private readonly long _budgetBytes;
    private readonly LinkedList<Entry> _lru = new();
    private readonly Dictionary<TKey, LinkedListNode<Entry>> _map = new();
    private long _bytes;

    public BitmapByteCache(long budgetBytes)
    {
        if (budgetBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(budgetBytes));
        }

        _budgetBytes = budgetBytes;
    }

    public int Count
    {
        get { lock (_gate) { return _map.Count; } }
    }

    public long Bytes
    {
        get { lock (_gate) { return _bytes; } }
    }

    public bool TryGetValue(TKey key, out Bitmap? bitmap)
    {
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node))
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

    public void Add(TKey key, Bitmap bitmap) => Add(key, bitmap, GridCoverCache.EstimateBytes(bitmap));

    public void Add(TKey key, Bitmap bitmap, long bytes)
    {
        NativeBitmapPressure.Track(bitmap);
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing))
            {
                _lru.Remove(existing);
                _map.Remove(key);
                _bytes -= existing.Value.Bytes;
            }

            _map[key] = _lru.AddFirst(new Entry(key, bitmap, bytes));
            _bytes += bytes;

            while (_bytes > _budgetBytes && _lru.Count > 1)
            {
                DropLastLocked();
            }
        }
    }

    public bool Remove(TKey key)
    {
        lock (_gate)
        {
            if (!_map.TryGetValue(key, out var node))
            {
                return false;
            }

            _lru.Remove(node);
            _map.Remove(key);
            _bytes -= node.Value.Bytes;
            return true;
        }
    }

    public void Trim(long targetBytes)
    {
        lock (_gate)
        {
            while (_bytes > Math.Max(0, targetBytes) && _lru.Count > 0)
            {
                DropLastLocked();
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _lru.Clear();
            _map.Clear();
            _bytes = 0;
        }
    }

    private void DropLastLocked()
    {
        var last = _lru.Last!;
        _lru.RemoveLast();
        _map.Remove(last.Value.Key);
        _bytes -= last.Value.Bytes;
    }
}
