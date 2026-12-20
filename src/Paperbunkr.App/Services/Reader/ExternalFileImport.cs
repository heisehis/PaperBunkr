using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Reader;

public static class ExternalFileImport
{
    public static async Task<int> AddAsync(string path, RecentReaderFiles recent)
    {
        path = Path.GetFullPath(path);
        var remembered = File.Exists(path) ? recent.Find(path, new FileInfo(path).Length) : null;

        int? existing = FindIssueId(path);
        if (existing is null)
        {
            var result = await Task.Run(() => new LibraryFolderScanner()
                .ImportNewFilesAsync(new[] { path }, new Progress<(int Done, int Total)>(), CancellationToken.None));
            existing = result.AddedIssueIds.Count == 1 ? result.AddedIssueIds[0] : FindIssueId(path);
            if (existing is null)
            {
                throw new InvalidOperationException("That file couldn't be added to your library.");
            }

            if (remembered is not null)
            {
                Carry(existing.Value, remembered);
            }
        }

        recent.Remove(path);
        return existing.Value;
    }

    public static int? FindIssueId(string path)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Issues.AsNoTracking()
            .Where(i => i.FilePath != null && EF.Functions.Collate(i.FilePath, "NOCASE") == path)
            .Select(i => (int?)i.Id)
            .FirstOrDefault();
    }

    private static void Carry(int issueId, RecentReaderFile remembered)
    {
        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        issue.LastPageRead = remembered.Page;
        if (remembered.Direction is { } direction && direction != issue.Series?.ReadingMode)
        {
            issue.ReadingModeOverride = direction;
        }

        issue.PageFitModeOverride = remembered.Fit ?? issue.PageFitModeOverride;
        context.SaveChanges();
    }
}
