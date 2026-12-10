using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.ScrollHarness;

internal static class ReconcileProbe
{
    public static int Run(string[] args)
    {
        if (AppDataPaths.RootOverride is null)
        {
            Console.Error.WriteLine("Set PAPERBUNKR_DATA_DIR to a COPY of the data folder; the reconcile probe writes to the database.");
            return 2;
        }

        string? dump = ReadArgValue(args, "--dump");
        bool wipe = Array.IndexOf(args, "--wipe-generated") >= 0;
        int repeats = int.TryParse(ReadArgValue(args, "--repeat"), out int r) ? r : 1;

        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Database.Migrate();
            Console.WriteLine(
                $"lists {context.ReadingLists.Count()}, items {context.ReadingListItems.Count()}, " +
                $"list tags {context.ReadingListTags.Count()} (generated {context.ReadingListTags.Count(t => t.Origin == ReadingListTagOrigin.Generated)}), " +
                $"issue tags {context.Set<IssueTag>().Count()}");
            if (wipe)
            {
                int removed = context.ReadingListTags.Where(t => t.Origin == ReadingListTagOrigin.Generated).ExecuteDelete();
                Console.WriteLine($"wiped {removed} generated tags");
            }
        }

        for (int i = 0; i < repeats; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            int changed = ReadingListTagReconciler.ReconcileAll(PaperbunkrDb.CreateContext);
            Console.WriteLine($"ReconcileAll run {i + 1}: {Stopwatch.GetElapsedTime(t0).TotalMilliseconds:F0} ms, changed {changed}");
        }

        if (dump is not null)
        {
            using var context = PaperbunkrDb.CreateContext();
            var rows = context.ReadingListTags.AsNoTracking()
                .OrderBy(t => t.ReadingListId).ThenBy(t => t.Origin).ThenBy(t => t.GeneratedKey).ThenBy(t => t.Value)
                .Select(t => new { t.ReadingListId, t.Origin, t.GeneratedKey, t.Value, t.Category, t.Weight })
                .ToList();
            var sb = new StringBuilder();
            foreach (var row in rows)
            {
                sb.Append(row.ReadingListId).Append('\t').Append(row.Origin).Append('\t').Append(row.GeneratedKey).Append('\t')
                    .Append(row.Value).Append('\t').Append(row.Category).Append('\t').Append(row.Weight).Append('\n');
            }

            File.WriteAllText(dump, sb.ToString());
            Console.WriteLine($"dumped {rows.Count} tags to {dump}");
        }

        return 0;
    }

    private static string? ReadArgValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
