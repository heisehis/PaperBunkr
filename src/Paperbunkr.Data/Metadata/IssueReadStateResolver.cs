using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssueReadStateResolver
{
    public static void MarkAsRead(Issue issue)
    {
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
