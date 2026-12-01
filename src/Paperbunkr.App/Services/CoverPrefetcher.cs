using System;
using System.Collections.Generic;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

internal static class CoverPrefetcher
{
    public const int ViewportsAhead = 2;

    public static IEnumerable<int> ComputeIndexes(int itemCount, int firstRealized, int lastRealized, int direction, int itemsPerRow, int visibleRows)
    {
        if (itemCount <= 0 || lastRealized < firstRealized)
        {
            yield break;
        }

        int budget = Math.Max(1, ViewportsAhead * Math.Max(1, visibleRows) * Math.Max(1, itemsPerRow));

        if (direction > 0)
        {
            for (int i = 1; i <= budget && lastRealized + i < itemCount; i++)
            {
                yield return lastRealized + i;
            }

            yield break;
        }

        if (direction < 0)
        {
            for (int i = 1; i <= budget && firstRealized - i >= 0; i++)
            {
                yield return firstRealized - i;
            }

            yield break;
        }

        int half = Math.Max(1, budget / 2);
        for (int i = 1; i <= half; i++)
        {
            if (lastRealized + i < itemCount)
            {
                yield return lastRealized + i;
            }

            if (firstRealized - i >= 0)
            {
                yield return firstRealized - i;
            }
        }
    }

    public static bool ShouldDropPending(int previousDirection, int direction, int previousFirst, int first, int realizedCount)
    {
        if (direction != 0 && previousDirection != 0 && direction != previousDirection)
        {
            return true;
        }

        return previousFirst >= 0 && Math.Abs(first - previousFirst) > Math.Max(1, realizedCount);
    }

    public static int Prefetch(IReadOnlyList<object?> items, IEnumerable<int> indexes, double decodeWidthDip, double renderScaling)
    {
        if (CoverPipelineStats.ForceLegacyCoverPath)
        {
            return 0;
        }

        int bucket = GridCoverCache.BucketFor(decodeWidthDip, renderScaling);
        int queued = 0;
        foreach (int index in indexes)
        {
            if (index < 0 || index >= items.Count || items[index] is not ICoverKeyProvider { CoverKey: { } stem })
            {
                continue;
            }

            if (GridCoverCache.Shared.TryGet(stem, bucket, out _))
            {
                continue;
            }

            CoverDecodeQueue.Shared.Request(stem, bucket, CoverDecodeQueue.Priority.Prefetch, null);
            queued++;
        }

        return queued;
    }
}
