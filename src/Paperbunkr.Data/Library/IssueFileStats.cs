using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Library;

public static class IssueFileStats
{
    public static bool TryApply(Issue issue)
    {
        if (string.IsNullOrWhiteSpace(issue.FilePath))
        {
            return false;
        }

        try
        {
            var info = new FileInfo(issue.FilePath);
            if (!info.Exists)
            {
                return false;
            }

            issue.FileSize = info.Length;
            issue.FileModifiedTime = info.LastWriteTimeUtc;
            issue.FileCreationTime = info.CreationTimeUtc;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public static int BackfillMissing(PaperbunkrDbContext context, CancellationToken ct = default)
    {
        var issues = context.Issues
            .Where(i => i.FileSize == null && i.FilePath != null && i.FilePath != "")
            .ToList();

        int filled = 0;
        foreach (var issue in issues)
        {
            ct.ThrowIfCancellationRequested();
            if (TryApply(issue))
            {
                filled++;
            }
        }

        if (filled > 0)
        {
            context.SaveChanges();
        }

        return filled;
    }
}
