using System;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Paperbunkr.App.Services;

public static class FileWriteBackCoordinator
{
    public const string ScratchMarker = ".pbwrite-";

    private static readonly Regex ReplaceFileBackup = new(@"~RF[0-9a-fA-F]+\.TMP$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly ConcurrentDictionary<string, DateTime> SuppressedUntilUtc =
        new(StringComparer.OrdinalIgnoreCase);

    public static void Suppress(string path, TimeSpan window)
    {
        if (!string.IsNullOrEmpty(path))
        {
            SuppressedUntilUtc[path] = DateTime.UtcNow + window;
        }
    }

    public static bool IsSuppressed(string path)
    {
        if (path.IndexOf(ScratchMarker, StringComparison.Ordinal) >= 0 || ReplaceFileBackup.IsMatch(path))
        {
            return true;
        }

        if (!SuppressedUntilUtc.TryGetValue(path, out var until))
        {
            return false;
        }

        if (DateTime.UtcNow >= until)
        {
            SuppressedUntilUtc.TryRemove(path, out _);
            return false;
        }

        return true;
    }

    private static readonly ConcurrentDictionary<string, (int Count, TaskCompletionSource Done)> Writing =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly object WritingGate = new();

    public static TimeSpan SettleTimeout { get; set; } = TimeSpan.FromSeconds(90);

    public static IDisposable BeginWrite(string path)
    {
        string key = Normalize(path);
        lock (WritingGate)
        {
            Writing.AddOrUpdate(key,
                _ => (1, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)),
                (_, existing) => (existing.Count + 1, existing.Done));
        }

        return new WriteHandle(key);
    }

    public static bool IsWriting(string path) => Writing.ContainsKey(Normalize(path));

    public static async Task WaitForSettledAsync(string path, CancellationToken cancellationToken)
    {
        if (!Writing.TryGetValue(Normalize(path), out var entry))
        {
            return;
        }

        try
        {
            await entry.Done.Task.WaitAsync(SettleTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }
    }

    private static string Normalize(string path)
    {
        try
        {
            return System.IO.Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or System.IO.PathTooLongException)
        {
            return path;
        }
    }

    private sealed class WriteHandle(string key) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            lock (WritingGate)
            {
                if (!Writing.TryGetValue(key, out var entry))
                {
                    return;
                }

                if (entry.Count > 1)
                {
                    Writing[key] = (entry.Count - 1, entry.Done);
                    return;
                }

                Writing.TryRemove(key, out _);
                entry.Done.TrySetResult();
            }
        }
    }

    internal static void Reset()
    {
        SuppressedUntilUtc.Clear();
        Writing.Clear();
    }
}
