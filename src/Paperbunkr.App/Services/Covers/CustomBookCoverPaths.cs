using System;
using System.Globalization;
using System.IO;

namespace Paperbunkr.App.Services.Covers;

public static class CustomBookCoverPaths
{
    public static string Directory { get; set; } = BuildDefaultDirectory();

    private static string BuildDefaultDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("custom-book-covers");
    }

    public static string GetCachePath(int bookId)
    {
        System.IO.Directory.CreateDirectory(Directory);
        return Path.Combine(Directory, $"{bookId.ToString(CultureInfo.InvariantCulture)}.jpg");
    }

    public static bool Exists(int bookId)
    {
        try
        {
            return File.Exists(GetCachePath(bookId));
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static void Delete(int bookId)
    {
        try
        {
            string path = GetCachePath(bookId);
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
