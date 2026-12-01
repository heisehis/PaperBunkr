using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class LibraryPathRepairService
{
    private static readonly Regex Backup =
        new(@"^(?<real>.+?)~RF[0-9a-fA-F]+\.TMP$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public readonly record struct RepairResult(int Reconnected, int NeedsManualReview)
    {
        public bool DidSomething => Reconnected > 0 || NeedsManualReview > 0;
    }

    public static RepairResult RunOnce(PaperbunkrDbContext context)
    {
        var suspects = context.Issues
            .Where(i => i.FilePath != null && i.FilePath.Contains("~RF"))
            .ToList()
            .Where(i => Backup.IsMatch(i.FilePath!))
            .ToList();

        if (suspects.Count == 0)
        {
            return default;
        }

        var takenPaths = new System.Collections.Generic.HashSet<string>(
            context.Issues.Where(i => i.FilePath != null).Select(i => i.FilePath!),
            StringComparer.OrdinalIgnoreCase);

        int reconnected = 0;
        int manual = 0;

        foreach (var issue in suspects)
        {
            string real = Backup.Match(issue.FilePath!).Groups["real"].Value;

            if (!File.Exists(real))
            {
                issue.FileIsMissing = true;
                manual++;
                continue;
            }

            if (takenPaths.Contains(real))
            {
                manual++;
                continue;
            }

            issue.FilePath = real;
            issue.FileIsMissing = false;
            issue.MissingAcknowledged = false;
            takenPaths.Add(real);
            reconnected++;
        }

        if (reconnected > 0 || manual > 0)
        {
            context.SaveChanges();
        }

        return new RepairResult(reconnected, manual);
    }
}
