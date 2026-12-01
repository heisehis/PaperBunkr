using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class DuplicateGroupResolver
{
    public static void RemoveIssues(IEnumerable<int> issueIds, bool deleteFile = true)
    {
        using var context = PaperbunkrDb.CreateContext();
        foreach (int issueId in issueIds)
        {
            var issue = context.Issues.Find(issueId);
            if (issue is not null)
            {
                LibraryDeletionHelper.RemoveIssue(context, issue, deleteFile);
            }
        }

        context.SaveChanges();
    }

    public static void Acknowledge(IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToList();
        using var context = PaperbunkrDb.CreateContext();
        foreach (var issue in context.Issues.Where(i => ids.Contains(i.Id)))
        {
            issue.DuplicateAcknowledged = true;
        }

        context.SaveChanges();
    }
}
