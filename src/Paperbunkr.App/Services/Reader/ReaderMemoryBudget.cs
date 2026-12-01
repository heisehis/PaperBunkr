using System;

namespace Paperbunkr.App.Services.Reader;

public sealed class ReaderMemoryBudget
{
    private const long Mib = 1024 * 1024;
    private const long AutoFloor = 128 * Mib;
    private const long AutoCeiling = 512 * Mib;

    private ReaderMemoryBudget(long totalBytes)
    {
        TotalBytes = totalBytes;
        ThumbnailBytes = Math.Min(32 * Mib, totalBytes / 8);
        RawBytesBytes = Math.Min(64 * Mib, totalBytes / 4);
        DisplayBytes = totalBytes - ThumbnailBytes;
        BandBytes = Math.Min(DisplayBytes, Math.Max(DisplayBytes / 4, BandFloor));
    }

    public long TotalBytes { get; }

    public long DisplayBytes { get; }

    public long BandBytes { get; }

    public const long BandFloor = 128 * Mib;

    public const int ResidentBands = StripBandPlan.MaxResidentBands;

    public const long BandCeiling = 512 * Mib;

    public long BandBytesFor(int stripWidth, int bandHeight)
    {
        long needed = (long)ResidentBands * Math.Max(1, stripWidth) * Math.Max(1, bandHeight) * 4;
        return Math.Max(BandBytes, Math.Min(BandCeiling, needed));
    }

    public long ThumbnailBytes { get; }

    public long RawBytesBytes { get; }

    public static ReaderMemoryBudget Resolve(int? userLimitMb)
    {
        long bytes = userLimitMb is int mb && mb > 0
            ? mb * Mib
            : AutoFor(PhysicalRamBytes());
        return new ReaderMemoryBudget(bytes);
    }

    public static long AutoFor(long physicalRamBytes) => Math.Clamp(physicalRamBytes / 32, AutoFloor, AutoCeiling);

    private static long PhysicalRamBytes()
    {
        try
        {
            long total = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            return total > 0 ? total : 8L * 1024 * Mib;
        }
        catch
        {
            return 8L * 1024 * Mib;
        }
    }
}
