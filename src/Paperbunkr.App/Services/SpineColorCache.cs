using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;

namespace Paperbunkr.App.Services;

public static class SpineColorCache
{
    public const string BookKeyPrefix = "book:";

    private static readonly ConcurrentDictionary<string, Color?> s_colors = new();
    private static readonly ConcurrentDictionary<string, bool> s_inflight = new();
    private static readonly SemaphoreSlim s_gate = new(2);

    public static bool TryGet(string coverKey, out Color? color) => s_colors.TryGetValue(coverKey, out color);

    public static void Request(string coverKey, Action onReady)
    {
        if (s_colors.ContainsKey(coverKey) || !s_inflight.TryAdd(coverKey, true))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            Color? result = null;
            await s_gate.WaitAsync().ConfigureAwait(false);
            try
            {
                using var bitmap = coverKey.StartsWith(BookKeyPrefix, StringComparison.Ordinal)
                    ? BookCoverImageCache.DecodeFromDisk(coverKey[BookKeyPrefix.Length..])
                    : CoverImageCache.DecodeFromDisk(coverKey);
                var palette = CoverPalette.FromBitmap(bitmap);
                result = palette.Count > 0 ? palette.First() : null;
            }
            catch (Exception)
            {
            }
            finally
            {
                s_gate.Release();
            }

            s_colors[coverKey] = result;
            s_inflight.TryRemove(coverKey, out _);
            Dispatcher.UIThread.Post(onReady, DispatcherPriority.Background);
        });
    }

    public static void Clear() => s_colors.Clear();
}
