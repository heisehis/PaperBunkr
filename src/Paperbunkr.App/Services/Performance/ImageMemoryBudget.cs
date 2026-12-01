using System;

namespace Paperbunkr.App.Services.Performance;

public static class ImageMemoryBudget
{
    public const long MinBytes = 150L * 1024 * 1024;
    public const long MaxBytes = 500L * 1024 * 1024;
    public const double ShareOfRam = 0.05;

    public const double GridShare = 0.60;
    public const double ComicShare = 0.30;
    public const double BookShare = 0.10;

    public static long TotalFor(long physicalBytes) =>
        Math.Clamp((long)(Math.Max(0, physicalBytes) * ShareOfRam), MinBytes, MaxBytes);

    private static readonly Lazy<long> s_total = new(() => TotalFor(SystemMemory.TotalPhysicalBytes));

    public static long TotalBytes => s_total.Value;

    public static long GridBytes => (long)(TotalBytes * GridShare);

    public static long ComicBytes => (long)(TotalBytes * ComicShare);

    public static long BookBytes => (long)(TotalBytes * BookShare);

    public const long GpuCacheMinBytes = 96L * 1024 * 1024;
    public const long GpuCacheMaxBytes = 384L * 1024 * 1024;

    public static long GpuCacheFor(long physicalBytes) =>
        Math.Clamp((long)(Math.Max(0, physicalBytes) * 0.025), GpuCacheMinBytes, GpuCacheMaxBytes);

    public static long GpuCacheBytes => GpuCacheFor(SystemMemory.TotalPhysicalBytes);
}
