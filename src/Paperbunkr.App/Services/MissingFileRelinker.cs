using System.Linq;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class MissingFileRelinker
{
    public static bool RelinkToCandidate(PaperbunkrDbContext context, int missingIssueId, int candidateIssueId)
    {
        if (missingIssueId == candidateIssueId)
        {
            return false;
        }

        var missing = context.Issues.FirstOrDefault(i => i.Id == missingIssueId);
        var candidate = context.Issues.FirstOrDefault(i => i.Id == candidateIssueId);
        if (missing is null || candidate is null || string.IsNullOrEmpty(candidate.FilePath))
        {
            return false;
        }

        missing.FilePath = candidate.FilePath;
        missing.FileSize = candidate.FileSize ?? missing.FileSize;
        missing.PageCount = candidate.PageCount ?? missing.PageCount;
        missing.FileModifiedTime = candidate.FileModifiedTime ?? missing.FileModifiedTime;
        missing.FileCreationTime = candidate.FileCreationTime ?? missing.FileCreationTime;
        missing.FileIsMissing = false;
        missing.IsPlaceholder = false;
        missing.MissingVerificationCount = 0;
        missing.MissingAcknowledged = false;

        if ((candidate.LastPageRead ?? 0) > (missing.LastPageRead ?? 0))
        {
            missing.LastPageRead = candidate.LastPageRead;
        }

        if (candidate.OpenedTime is { } opened && (missing.OpenedTime is null || opened > missing.OpenedTime))
        {
            missing.OpenedTime = opened;
        }

        missing.OpenCount += candidate.OpenCount;

        context.SaveChanges();

        LibraryDeletionHelper.RemoveIssue(context, candidate, deleteFile: false);
        context.SaveChanges();

        CoverImageCache.Invalidate(missing.Id);
        return true;
    }
}
