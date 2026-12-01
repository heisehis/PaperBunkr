using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class FirstPageAd
{
    public static bool Apply(PaperbunkrDbContext context, int issueId)
    {
        int? pages = context.Issues.Where(i => i.Id == issueId).Select(i => i.PageCount).FirstOrDefault();
        if (pages is not >= 2)
        {
            return false;
        }

        IssuePageTagger.SetPageType(context, issueId, 0, PageType.Advertisement);
        IssuePageTagger.SetPageType(context, issueId, 1, PageType.Cover);
        return true;
    }
}
