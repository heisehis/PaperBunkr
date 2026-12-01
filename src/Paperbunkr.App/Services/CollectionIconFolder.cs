using System.IO;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class CollectionIconFolder
{
    public static string Path => AppDataPaths.Combine("collection-icons");

    public static string Ensure()
    {
        Directory.CreateDirectory(Path);
        return Path;
    }
}
