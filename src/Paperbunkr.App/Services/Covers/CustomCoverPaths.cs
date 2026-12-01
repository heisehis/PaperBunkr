using System;
using System.Globalization;
using System.IO;

namespace Paperbunkr.App.Services.Covers;

public static class CustomCoverPaths
{
    public static string Directory { get; set; } = BuildDefaultDirectory();

    private static string BuildDefaultDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("custom-covers");
    }

    public static string GetCachePath(int issueId)
    {
        System.IO.Directory.CreateDirectory(Directory);
        return Path.Combine(Directory, $"{issueId.ToString(CultureInfo.InvariantCulture)}.jpg");
    }

    public static bool Exists(int issueId)
    {
        try
        {
            return File.Exists(GetCachePath(issueId));
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static void Delete(int issueId)
    {
        try
        {
            string path = GetCachePath(issueId);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
