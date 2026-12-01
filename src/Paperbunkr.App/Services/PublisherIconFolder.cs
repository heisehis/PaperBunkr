using System.IO;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class PublisherIconFolder
{
    public static string Path => AppDataPaths.Combine("publisher-icons");

    public static string Ensure()
    {
        Directory.CreateDirectory(Path);
        return Path;
    }
}
