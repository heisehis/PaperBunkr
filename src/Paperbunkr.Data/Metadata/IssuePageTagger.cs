using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssuePageTagger
{
    public static IssuePage? SetPageType(PaperbunkrDbContext context, int issueId, int pageNumber, PageType type)
    {
        var row = context.IssuePages.FirstOrDefault(p => p.IssueId == issueId && p.PageNumber == pageNumber);

        if (type == PageType.Story && (row is null || (row.RotationDegrees == 0 && row.SpreadPosition is null or PageSpreadPosition.Default)))
        {
            if (row is not null)
            {
                context.IssuePages.Remove(row);
                context.SaveChanges();
            }

            return null;
        }

        if (row is null)
        {
            row = new IssuePage { IssueId = issueId, PageNumber = pageNumber };
            context.IssuePages.Add(row);
        }

        row.PageType = type;
        context.SaveChanges();
        return row;
    }
}
