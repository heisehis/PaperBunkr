using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;

namespace Paperbunkr.Data.ReadingLists;

public sealed record ReconcileResult(
    IReadOnlyList<int> AddedIssueIds,
    IReadOnlyList<int> RemovedIssueIds,
    int MovedCount,
    int ReplacedPlaceholderCount,
    IReadOnlyDictionary<int, ReadingListItem> ItemsByIssue)
{
    public bool Reordered => MovedCount > 0;

    public ReadingListChangeKind Kind =>
        (AddedIssueIds.Count > 0 ? ReadingListChangeKind.Added : ReadingListChangeKind.None)
        | (RemovedIssueIds.Count > 0 ? ReadingListChangeKind.Removed : ReadingListChangeKind.None)
        | (Reordered ? ReadingListChangeKind.Reordered : ReadingListChangeKind.None);
}

internal static class ReadingListReconciler
{
    public static ReconcileResult Reconcile(PaperbunkrDbContext context, ReadingList list, IReadOnlyList<int> order, IReadOnlyList<string?>? labels = null)
    {
        context.MarkReadingListManaged(list);

        foreach (var duplicateGroup in list.Items.GroupBy(i => i.IssueId).Where(g => g.Count() > 1).ToList())
        {
            foreach (var extra in duplicateGroup.OrderBy(i => i.Id).Skip(1).ToList())
            {
                context.ReadingListItems.Remove(extra);
                list.Items.Remove(extra);
            }
        }

        var oldByIssueId = list.Items.ToDictionary(i => i.IssueId);
        var itemsByIssue = new Dictionary<int, ReadingListItem>();
        var added = new List<int>();
        int moved = 0;
        int sortOrder = 0;

        for (int k = 0; k < order.Count; k++)
        {
            int issueId = order[k];
            if (itemsByIssue.ContainsKey(issueId))
            {
                continue;
            }

            string? label = labels is null ? null : labels[k];
            if (oldByIssueId.TryGetValue(issueId, out var existing))
            {
                if (existing.SortOrder != sortOrder)
                {
                    moved++;
                }

                existing.SortOrder = sortOrder++;
                if (labels is not null)
                {
                    existing.GroupLabel = label;
                }

                itemsByIssue[issueId] = existing;
            }
            else
            {
                var item = new ReadingListItem { ReadingListId = list.Id, IssueId = issueId, SortOrder = sortOrder++, GroupLabel = label };
                context.ReadingListItems.Add(item);
                itemsByIssue[issueId] = item;
                added.Add(issueId);
            }
        }

        var removed = new List<int>();
        int replacedPlaceholders = 0;
        foreach (var oldItem in oldByIssueId.Values.Where(i => !itemsByIssue.ContainsKey(i.IssueId)).ToList())
        {
            var orphanedIssue = oldItem.Issue;
            int oldItemId = oldItem.Id;
            context.ReadingListItems.Remove(oldItem);
            removed.Add(oldItem.IssueId);

            if (orphanedIssue is { IsPlaceholder: true })
            {
                replacedPlaceholders++;
                bool referencedElsewhere = context.ReadingListItems.Any(i => i.IssueId == orphanedIssue.Id && i.Id != oldItemId);
                if (!referencedElsewhere)
                {
                    context.Issues.Remove(orphanedIssue);
                }
            }
        }

        list.UpdatedAt = DateTime.UtcNow;
        return new ReconcileResult(added, removed, moved, replacedPlaceholders, itemsByIssue);
    }
}
