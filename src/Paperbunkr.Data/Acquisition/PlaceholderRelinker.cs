using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.Data.Acquisition;

public static class PlaceholderRelinker
{
    public static int Relink(PaperbunkrDbContext context, string seriesName, int? seriesId, string number, int newIssueId)
    {
        var placeholderItems = context.ReadingListItems
            .Include(i => i.Issue).ThenInclude(i => i!.Series)
            .Where(i => i.Issue != null && i.Issue.IsPlaceholder && i.IssueId != newIssueId)
            .AsEnumerable()
            .Where(i => IssueNumbers.Equal(i.Issue!.Number, number)
                && (i.Issue.SeriesId == seriesId || SeriesNames.Same(i.Issue.Series?.Name, seriesName)))
            .ToList();

        foreach (var item in placeholderItems)
        {
            bool alreadyInList = context.ReadingListItems.Any(i => i.ReadingListId == item.ReadingListId && i.IssueId == newIssueId);
            if (!alreadyInList)
            {
                ReadingListItemLinker.Relink(context, item.Id, newIssueId, Entities.MatchMethod.Metadata);
            }
        }

        return placeholderItems.Count;
    }
}
