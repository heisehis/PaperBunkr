using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssueReadStateResolver
{
    public static Func<string, int>? PageCounter { get; set; }

    public static void MarkAsRead(Issue issue)
    {
        if (issue.PageCount is not > 0 && PageCounter is { } counter && !string.IsNullOrEmpty(issue.FilePath))
        {
            int counted = counter(issue.FilePath);
            if (counted > 0)
            {
                issue.PageCount = counted;
            }
        }

        if (issue.PageCount is not int pageCount || pageCount <= 0)
        {
            return;
        }

        issue.LastPageRead = pageCount == 1 ? 1 : pageCount - 1;
    }

    public static void MarkAsUnread(Issue issue)
    {
        issue.LastPageRead = 0;
    }
}
