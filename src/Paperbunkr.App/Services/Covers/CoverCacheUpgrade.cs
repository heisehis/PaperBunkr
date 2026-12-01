using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Paperbunkr.App.Services.Covers;

public static class CoverCacheUpgrade
{
    public static void RunOnce()
    {
        var state = CoverCacheState.Read();
        bool alreadyUpgraded = state.SchemaVersion >= CoverCacheState.CurrentSchemaVersion;

        bool flattenedComics = FlattenDirectory(CoverThumbnailPaths.ThumbnailDirectory, CoverThumbnailPaths.AtticDirectory);
        bool flattenedBooks = FlattenDirectory(BookCoverThumbnailPaths.ThumbnailDirectory, BookCoverThumbnailPaths.AtticDirectory);

        if (alreadyUpgraded && !flattenedComics && !flattenedBooks)
        {
            return;
        }

        CoverCacheState.RecordCounts(state.IssueCount, state.BookCount);
    }

    private static bool FlattenDirectory(string cacheDir, string atticDir)
    {
        List<string> legacy;
        try
        {
            if (!Directory.Exists(cacheDir))
            {
                return false;
            }

            legacy = Directory.GetFiles(cacheDir, "*-*.jpg").ToList();
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        if (legacy.Count == 0)
        {
            return false;
        }

        var byId = new Dictionary<int, List<string>>();
        foreach (string path in legacy)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            int dash = name.IndexOf('-');
            if (dash <= 0)
            {
                continue;
            }

            if (int.TryParse(name.AsSpan(0, dash), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
            {
                if (!byId.TryGetValue(id, out var list))
                {
                    list = new List<string>();
                    byId[id] = list;
                }

                list.Add(path);
            }
            else
            {
                CoverCacheAttic.MoveToAttic(path, atticDir);
            }
        }

        bool didWork = false;
        foreach (var (id, files) in byId)
        {
            string canonical = Path.Combine(cacheDir, $"{id.ToString(CultureInfo.InvariantCulture)}.jpg");

            var candidates = new List<string>(files);
            if (File.Exists(canonical))
            {
                candidates.Add(canonical);
            }

            string keeper = candidates
                .OrderByDescending(p => SafeWriteTime(p))
                .First();

            foreach (string loser in candidates.Where(p => !string.Equals(p, keeper, StringComparison.OrdinalIgnoreCase)))
            {
                CoverCacheAttic.MoveToAttic(loser, atticDir);
                didWork = true;
            }

            if (!string.Equals(keeper, canonical, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Move(keeper, canonical, overwrite: true);
                    didWork = true;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        return didWork;
    }

    private static DateTime SafeWriteTime(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch (IOException)
        {
            return DateTime.MinValue;
        }
    }
}
