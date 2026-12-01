using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ActivityGroupHeader(string Title, int Count);

public static class ActivityJobGrouping
{
    public static string CategoryFor(ActivityJobKind kind) => kind switch
    {
        ActivityJobKind.LibraryScan or ActivityJobKind.LibraryVerify or ActivityJobKind.BookScan or ActivityJobKind.Migration => "Library",
        ActivityJobKind.GenerateCovers or ActivityJobKind.SyncMetadata or ActivityJobKind.TrackerFetch or ActivityJobKind.Scrape => "Covers and metadata",
        ActivityJobKind.Acquisition or ActivityJobKind.Import => "Downloads and imports",
        ActivityJobKind.RemoteSync or ActivityJobKind.Sharing => "Sharing",
        ActivityJobKind.Plugin => "Plugins",
        _ => "Other",
    };

    private static readonly string[] Order = { "Library", "Covers and metadata", "Downloads and imports", "Sharing", "Plugins", "Other" };

    public static IReadOnlyList<object> Group(IReadOnlyList<ActivityJob> jobs)
    {
        var byCategory = jobs
            .GroupBy(j => CategoryFor(j.Kind))
            .OrderBy(g => System.Array.IndexOf(Order, g.Key))
            .ToList();

        if (byCategory.Count < 2)
        {
            return jobs.Cast<object>().ToList();
        }

        var result = new List<object>(jobs.Count + byCategory.Count);
        foreach (var group in byCategory)
        {
            result.Add(new ActivityGroupHeader(group.Key, group.Count()));
            result.AddRange(group);
        }

        return result;
    }
}
