using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class LruCacheTests
{
    private sealed class TrackedDisposable : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    [Fact]
    public void Add_WithinCapacity_KeepsAllEntries()
    {
        var cache = new LruCache<int, string>(capacity: 3);

        cache.Add(1, "a");
        cache.Add(2, "b");
        cache.Add(3, "c");

        Assert.Equal(3, cache.Count);
        Assert.True(cache.TryGetValue(1, out var a) && a == "a");
        Assert.True(cache.TryGetValue(2, out var b) && b == "b");
        Assert.True(cache.TryGetValue(3, out var c) && c == "c");
    }

    [Fact]
    public void Add_ExceedingCapacity_EvictsLeastRecentlyUsed()
    {
        var cache = new LruCache<int, string>(capacity: 2);
        cache.Add(1, "a");
        cache.Add(2, "b");

        cache.Add(3, "c");

        Assert.Equal(2, cache.Count);
        Assert.False(cache.TryGetValue(1, out _));
        Assert.True(cache.TryGetValue(2, out _));
        Assert.True(cache.TryGetValue(3, out _));
    }

    [Fact]
    public void TryGetValue_RefreshesRecency_SoTouchedEntrySurvivesLaterEviction()
    {
        var cache = new LruCache<int, string>(capacity: 2);
        cache.Add(1, "a");
        cache.Add(2, "b");

        cache.TryGetValue(1, out _);
        cache.Add(3, "c");

        Assert.True(cache.TryGetValue(1, out _), "touched entry should survive eviction");
        Assert.False(cache.TryGetValue(2, out _), "untouched entry should be the one evicted");
        Assert.True(cache.TryGetValue(3, out _));
    }

    [Fact]
    public void Add_ExceedingCapacity_DoesNotDisposeEvictedValue()
    {
        var cache = new LruCache<int, TrackedDisposable>(capacity: 1);
        var first = new TrackedDisposable();
        var second = new TrackedDisposable();
        cache.Add(1, first);

        cache.Add(2, second);

        Assert.False(first.IsDisposed, "evicted value may still be referenced elsewhere and must not be force-disposed");
        Assert.False(second.IsDisposed);
    }

    [Fact]
    public void Add_UpdatingExistingKey_DoesNotCountTwiceTowardCapacity()
    {
        var cache = new LruCache<int, string>(capacity: 2);
        cache.Add(1, "a");
        cache.Add(2, "b");

        cache.Add(1, "a-updated");

        Assert.Equal(2, cache.Count);
        Assert.True(cache.TryGetValue(1, out var value) && value == "a-updated");
        Assert.True(cache.TryGetValue(2, out _));
    }

    [Fact]
    public void Remove_ExistingKey_DropsItAndReturnsTrue()
    {
        var cache = new LruCache<int, string>(capacity: 3);
        cache.Add(1, "a");
        cache.Add(2, "b");

        bool removed = cache.Remove(1);

        Assert.True(removed);
        Assert.False(cache.TryGetValue(1, out _));
        Assert.True(cache.TryGetValue(2, out _));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Remove_MissingKey_ReturnsFalse_AndDoesNotThrow()
    {
        var cache = new LruCache<int, string>(capacity: 3);
        cache.Add(1, "a");

        bool removed = cache.Remove(99);

        Assert.False(removed);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Remove_DoesNotDisposeTheValue()
    {
        var cache = new LruCache<int, TrackedDisposable>(capacity: 3);
        var value = new TrackedDisposable();
        cache.Add(1, value);

        cache.Remove(1);

        Assert.False(value.IsDisposed);
    }

    [Fact]
    public void Add_AfterRemove_AllowsANewEntryAtCapacity()
    {
        var cache = new LruCache<int, string>(capacity: 2);
        cache.Add(1, "a");
        cache.Add(2, "b");
        cache.Remove(1);

        cache.Add(3, "c");

        Assert.Equal(2, cache.Count);
        Assert.True(cache.TryGetValue(2, out _));
        Assert.True(cache.TryGetValue(3, out _));
    }

    [Fact]
    public async Task ConcurrentReadsAndWrites_DoNotThrow_AndStayBounded()
    {
        const int capacity = 64;
        var cache = new LruCache<int, int>(capacity);

        var tasks = Enumerable.Range(0, 8).Select(worker => Task.Run(() =>
        {
            for (int i = 0; i < 20_000; i++)
            {
                int key = (worker * 7 + i) % 200;
                cache.Add(key, i);
                cache.TryGetValue(key, out _);
                cache.TryGetValue((key + 1) % 200, out _);
                if (i % 50 == 0)
                {
                    cache.RemoveWhere(k => k % 13 == 0);
                }
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        Assert.True(cache.Count <= capacity, $"count {cache.Count} exceeded capacity {capacity}");
    }
}
