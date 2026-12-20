using System;

namespace Paperbunkr.App.Services;

public static class ArchivePageCounter
{
    public static int Count(string filePath)
    {
        try
        {
            using var provider = PageDecodeCore.TryOpenProvider(filePath);
            return provider?.Count ?? 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
