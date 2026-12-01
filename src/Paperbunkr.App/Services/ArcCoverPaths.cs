using System;
using System.IO;

namespace Paperbunkr.App.Services;

public static class ArcCoverPaths
{
    public static string CacheDirectory { get; set; } = BuildDefaultDirectory();

    private static string BuildDefaultDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("arc-covers");
    }

    public static string GetCachePath(int readingListId)
    {
        Directory.CreateDirectory(CacheDirectory);
        return Path.Combine(CacheDirectory, $"{readingListId}.jpg");
    }
}
