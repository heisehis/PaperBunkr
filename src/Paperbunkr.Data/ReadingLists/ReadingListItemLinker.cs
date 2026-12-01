using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ReadingLists;

public static class ReadingListItemLinker
{
    public static void Relink(PaperbunkrDbContext context, int readingListItemId, int newIssueId, MatchMethod method = MatchMethod.User)
    {
        var item = context.ReadingListItems.Include(i => i.Issue).Include(i => i.Source).First(i => i.Id == readingListItemId);
        var oldIssue = Repoint(context, item, newIssueId, method);

        context.SaveChanges();

        if (oldIssue is { IsPlaceholder: true })
        {
            TryDeleteUnreferencedPlaceholder(context, oldIssue.Id, exceptReadingListItemId: item.Id);
        }
    }

    internal static Issue? Repoint(PaperbunkrDbContext context, ReadingListItem item, int newIssueId, MatchMethod method)
    {
        var oldIssue = item.Issue;
        item.Issue = null;
        item.IssueId = newIssueId;

        if (item.Source is { } source)
        {
            source.Method = method;
            source.State = MatchState.Linked;
            source.LastCheckedUtc = DateTime.UtcNow;
        }

        var list = context.ReadingLists.Find(item.ReadingListId);
        if (list is not null)
        {
            list.UpdatedAt = DateTime.UtcNow;
        }

        return oldIssue;
    }

    internal static bool DeleteIfUnreferencedPlaceholder(PaperbunkrDbContext context, int issueId, int? exceptReadingListItemId = null)
    {
        bool referencedByList = context.ReadingListItems.Any(i => i.IssueId == issueId
            && (exceptReadingListItemId == null || i.Id != exceptReadingListItemId.Value));
        if (referencedByList
            || context.EventMemberships.Any(m => m.IssueId == issueId)
            || context.Series.Any(s => s.CoverIssueId == issueId))
        {
            return false;
        }

        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId && i.IsPlaceholder);
        if (issue is null)
        {
            return false;
        }

        context.Issues.Remove(issue);
        return true;
    }

    private static void TryDeleteUnreferencedPlaceholder(PaperbunkrDbContext context, int issueId, int exceptReadingListItemId)
    {
        if (!DeleteIfUnreferencedPlaceholder(context, issueId, exceptReadingListItemId))
        {
            return;
        }

        try
        {
            context.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            var issue = context.ChangeTracker.Entries<Issue>()
                .FirstOrDefault(e => e.Entity.Id == issueId && e.State == EntityState.Deleted);
            if (issue is not null)
            {
                issue.State = EntityState.Unchanged;
            }
        }
    }
}
