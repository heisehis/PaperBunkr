using System;
using System.Linq;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.Services;

public static class LibraryDeletionHelper
{
    public static void RemoveIssue(PaperbunkrDbContext context, Issue issue, bool deleteFile = true)
    {
        ReadingListManager.RemoveIssueFromAllLists(context, issue.Id);

        var memberships = context.EventMemberships.Where(m => m.IssueId == issue.Id);
        context.EventMemberships.RemoveRange(memberships);

        if (!IsFileStillUsedByAnotherEntry(context, issue))
        {
            RecordRemovedFilePath(context, issue.FilePath, keepFile: !deleteFile);

            if (deleteFile && !issue.FileIsMissing)
            {
                RecycleBinHelper.SendToRecycleBin(issue.FilePath);
            }
        }

        DeleteClipFiles(context, issue.Id);

        context.Issues.Remove(issue);
        CoverImageCache.Invalidate(issue.Id);
    }

    private static void DeleteClipFiles(PaperbunkrDbContext context, int issueId)
    {
        foreach (string path in context.PageClips.Where(c => c.IssueId == issueId).Select(c => c.ImagePath).ToList())
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }
            catch (System.IO.IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    internal static bool IsFileStillUsedByAnotherEntry(PaperbunkrDbContext context, Issue issue)
    {
        if (string.IsNullOrEmpty(issue.FilePath))
        {
            return false;
        }

        string path = issue.FilePath;
        string pattern = CaseBlindLikePattern(path);
        return context.Issues
            .Where(i => i.Id != issue.Id && EF.Functions.Like(i.FilePath!, pattern, LikeEscape))
            .AsEnumerable()
            .Any(other => string.Equals(other.FilePath, path, StringComparison.OrdinalIgnoreCase)
                && context.Entry(other).State != EntityState.Deleted);
    }

    private const string LikeEscape = "!";

    private static string CaseBlindLikePattern(string path)
    {
        var pattern = new StringBuilder(path.Length);
        foreach (Rune rune in path.EnumerateRunes())
        {
            if (!rune.IsAscii)
            {
                pattern.Append('_');
                continue;
            }

            char c = (char)rune.Value;
            if (c is '%' or '_' or '!')
            {
                pattern.Append(LikeEscape);
            }

            pattern.Append(c);
        }

        return pattern.ToString();
    }

    private static void RecordRemovedFilePath(PaperbunkrDbContext context, string? filePath, bool keepFile = false)
    {
        if (filePath is null)
        {
            return;
        }

        var existing = context.RemovedFilePaths.FirstOrDefault(r => r.FilePath == filePath);
        if (existing is not null)
        {
            existing.RemovedAtUtc = DateTime.UtcNow;
            existing.KeepFile |= keepFile;
        }
        else
        {
            context.RemovedFilePaths.Add(new RemovedFilePath { FilePath = filePath, RemovedAtUtc = DateTime.UtcNow, KeepFile = keepFile });
        }
    }

    public static void RemoveSeries(PaperbunkrDbContext context, Series series, bool deleteFile = true)
    {
        foreach (var issue in series.Issues.ToList())
        {
            RemoveIssue(context, issue, deleteFile);
        }

        context.Series.Remove(series);
    }
}
