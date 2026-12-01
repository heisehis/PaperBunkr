using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Services;

public sealed class LruCache<TKey, TValue> where TKey : notnull
{
    private readonly int _capacity;
    private readonly object _gate = new();
    private readonly Dictionary<TKey, TValue> _values = new();
    private readonly LinkedList<TKey> _recencyOrder = new();
    private readonly Dictionary<TKey, LinkedListNode<TKey>> _recencyNodes = new();

    public LruCache(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        }

        _capacity = capacity;
    }

    public int Count
    {
        get { lock (_gate) { return _values.Count; } }
    }

    public bool TryGetValue(TKey key, out TValue value)
    {
        lock (_gate)
        {
            if (_values.TryGetValue(key, out value!))
            {
                Touch(key);
                return true;
            }

            return false;
        }
    }

    public void Add(TKey key, TValue value)
    {
        lock (_gate)
        {
            if (_values.ContainsKey(key))
            {
                _values[key] = value;
                Touch(key);
                return;
            }

            if (_values.Count >= _capacity)
            {
                EvictLeastRecentlyUsed();
            }

            _values[key] = value;
            _recencyNodes[key] = _recencyOrder.AddFirst(key);
        }
    }

    public bool Remove(TKey key)
    {
        lock (_gate)
        {
            return RemoveLocked(key);
        }
    }

    private bool RemoveLocked(TKey key)
    {
        if (!_recencyNodes.TryGetValue(key, out var node))
        {
            return false;
        }

        _recencyOrder.Remove(node);
        _recencyNodes.Remove(key);
        _values.Remove(key);
        return true;
    }

    public void RemoveWhere(Func<TKey, bool> predicate)
    {
        lock (_gate)
        {
            List<TKey>? doomed = null;
            foreach (var key in _values.Keys)
            {
                if (predicate(key))
                {
                    (doomed ??= new List<TKey>()).Add(key);
                }
            }

            if (doomed is null)
            {
                return;
            }

            foreach (var key in doomed)
            {
                RemoveLocked(key);
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _values.Clear();
            _recencyOrder.Clear();
            _recencyNodes.Clear();
        }
    }

    private void Touch(TKey key)
    {
        if (_recencyNodes.TryGetValue(key, out var node))
        {
            _recencyOrder.Remove(node);
            _recencyNodes[key] = _recencyOrder.AddFirst(key);
        }
    }

    private void EvictLeastRecentlyUsed()
    {
        var lru = _recencyOrder.Last;
        if (lru is null)
        {
            return;
        }

        _recencyOrder.RemoveLast();
        _recencyNodes.Remove(lru.Value);
        _values.Remove(lru.Value);
    }
}
