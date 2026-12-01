using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Paperbunkr.App.Services;

public static class BookCoverThumbnailPaths
{
    public static string ThumbnailDirectory { get; set; } = BuildDefaultDirectory();

    public static string AtticDirectory => Path.Combine(ThumbnailDirectory, ".attic");

    private static string BuildDefaultDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("book-thumbnails");
    }

    public static string GetCachePath(string stem)
    {
        Directory.CreateDirectory(ThumbnailDirectory);
        return Path.Combine(ThumbnailDirectory, $"{stem}.jpg");
    }

    public static string GetCachePath(int bookId) =>
        GetCachePath(bookId.ToString(CultureInfo.InvariantCulture));

    public static IReadOnlyList<string> EnumerateForBook(int bookId)
    {
        string id = bookId.ToString(CultureInfo.InvariantCulture);
        return Snapshot($"{id}.jpg").Concat(Snapshot($"{id}-*.jpg")).Distinct().ToList();
    }

    public static IReadOnlyList<string> EnumerateAll() => Snapshot("*.jpg");

    public static IReadOnlyList<string> EnumerateAttic()
    {
        try
        {
            Directory.CreateDirectory(AtticDirectory);
            return Directory.GetFiles(AtticDirectory, "*.jpg");
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    private static IReadOnlyList<string> Snapshot(string pattern)
    {
        try
        {
            Directory.CreateDirectory(ThumbnailDirectory);
            return Directory.GetFiles(ThumbnailDirectory, pattern);
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    public static void DeleteCachedThumbnail(int bookId)
    {
        try
        {
            foreach (string path in EnumerateForBook(bookId).ToList())
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
