using System.Threading;

namespace Paperbunkr.App.Services;

internal static class CoverPipelineStats
{
    private static long s_cacheHits;
    private static long s_cacheMisses;
    private static long s_decodesStarted;
    private static long s_decodesApplied;
    private static long s_decodesWasted;
    private static long s_wastedStale;
    private static long s_wastedEmpty;
    private static long s_gridRequests;
    private static long s_decodeMicros;
    private static long s_queueWaitMicros;
    private static long s_timedDecodes;
    private static long s_entranceTimersArmed;
    private static long s_panelMeasurePasses;
    private static long s_panelRealizeChanges;

    public static int SimulatedDecodeDelayMs { get; set; }

    public static bool ForceLegacyCoverPath { get; set; }

    public static long CacheHits => Interlocked.Read(ref s_cacheHits);

    public static long CacheMisses => Interlocked.Read(ref s_cacheMisses);

    public static long DecodesStarted => Interlocked.Read(ref s_decodesStarted);

    public static long DecodesApplied => Interlocked.Read(ref s_decodesApplied);

    public static long DecodesWasted => Interlocked.Read(ref s_decodesWasted);

    public static long WastedStale => Interlocked.Read(ref s_wastedStale);

    public static long WastedEmpty => Interlocked.Read(ref s_wastedEmpty);

    public static long GridRequests => Interlocked.Read(ref s_gridRequests);

    public static long DecodeMicros => Interlocked.Read(ref s_decodeMicros);

    public static long QueueWaitMicros => Interlocked.Read(ref s_queueWaitMicros);

    public static long TimedDecodes => Interlocked.Read(ref s_timedDecodes);

    public static long EntranceTimersArmed => Interlocked.Read(ref s_entranceTimersArmed);

    public static long PanelMeasurePasses => Interlocked.Read(ref s_panelMeasurePasses);

    public static long PanelRealizeChanges => Interlocked.Read(ref s_panelRealizeChanges);

    public static void CacheHit() => Interlocked.Increment(ref s_cacheHits);

    public static void CacheMiss() => Interlocked.Increment(ref s_cacheMisses);

    public static void DecodeStarted() => Interlocked.Increment(ref s_decodesStarted);

    public static void DecodeApplied() => Interlocked.Increment(ref s_decodesApplied);

    public static void DecodeWasted() => Interlocked.Increment(ref s_decodesWasted);

    public static void DecodeTimed(long decodeMicros, long queueWaitMicros)
    {
        Interlocked.Add(ref s_decodeMicros, decodeMicros);
        Interlocked.Add(ref s_queueWaitMicros, queueWaitMicros);
        Interlocked.Increment(ref s_timedDecodes);
    }

    public static void WastedBecauseStale() => Interlocked.Increment(ref s_wastedStale);

    public static void WastedBecauseEmpty() => Interlocked.Increment(ref s_wastedEmpty);

    public static void GridRequested() => Interlocked.Increment(ref s_gridRequests);

    public static void EntranceTimerArmed() => Interlocked.Increment(ref s_entranceTimersArmed);

    public static void PanelMeasured() => Interlocked.Increment(ref s_panelMeasurePasses);

    public static void PanelRealizeChanged() => Interlocked.Increment(ref s_panelRealizeChanges);

    public static void Reset()
    {
        Interlocked.Exchange(ref s_cacheHits, 0);
        Interlocked.Exchange(ref s_cacheMisses, 0);
        Interlocked.Exchange(ref s_decodesStarted, 0);
        Interlocked.Exchange(ref s_decodesApplied, 0);
        Interlocked.Exchange(ref s_decodesWasted, 0);
        Interlocked.Exchange(ref s_wastedStale, 0);
        Interlocked.Exchange(ref s_wastedEmpty, 0);
        Interlocked.Exchange(ref s_gridRequests, 0);
        Interlocked.Exchange(ref s_decodeMicros, 0);
        Interlocked.Exchange(ref s_queueWaitMicros, 0);
        Interlocked.Exchange(ref s_timedDecodes, 0);
        Interlocked.Exchange(ref s_entranceTimersArmed, 0);
        Interlocked.Exchange(ref s_panelMeasurePasses, 0);
        Interlocked.Exchange(ref s_panelRealizeChanges, 0);
    }
}
