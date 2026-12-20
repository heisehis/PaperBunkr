using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using System.Text;

namespace Paperbunkr.Data.ReadingLists;

public static class ReadingListTagReconciler
{
    public static int Reconcile(PaperbunkrDbContext context, IEnumerable<int> readingListIds)
    {
        int changed = 0;
        var ids = readingListIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return 0;
        }

        var heads = context.ReadingLists.AsNoTracking()
            .Where(list => ids.Contains(list.Id))
            .Select(list => new
            {
                list.Id,
                list.Source,
                list.Type,
                StoryEventName = list.StoryEvent == null ? null : list.StoryEvent.Name,
                ContinuityName = list.Continuity == null ? null : list.Continuity.Name,
            })
            .ToDictionary(list => list.Id);

        var issueTagsByList = (
                from item in context.ReadingListItems.AsNoTracking()
                where ids.Contains(item.ReadingListId)
                join issue in context.Issues.AsNoTracking() on item.IssueId equals issue.Id
                join tag in context.IssueTags.AsNoTracking() on issue.Id equals tag.IssueId
                orderby item.ReadingListId, item.Id, tag.Id
                select new { item.ReadingListId, tag.Value, tag.Category })
            .ToList()
            .ToLookup(row => row.ReadingListId, row => (row.Value, row.Category));

        var listTagsByList = context.ReadingListTags
            .Where(tag => ids.Contains(tag.ReadingListId))
            .ToList()
            .ToLookup(tag => tag.ReadingListId);

        foreach (int listId in ids)
        {
            if (!heads.TryGetValue(listId, out var head))
            {
                continue;
            }

            var desired = ReadingListTagGenerator.Generate(
                head.Source, head.Type, head.StoryEventName, head.ContinuityName, issueTagsByList[listId].Select(t => (t.Value, (string?)t.Category)));
            var listTags = listTagsByList[listId].ToList();
            var generated = listTags.Where(tag => tag.Origin == ReadingListTagOrigin.Generated)
                .ToDictionary(tag => tag.GeneratedKey ?? string.Empty, StringComparer.OrdinalIgnoreCase);
            var userTags = listTags.Where(tag => tag.Origin == ReadingListTagOrigin.User).ToList();

            foreach (var wanted in desired)
            {
                if (userTags.Any(tag => SameTag(tag.Value, tag.Category, wanted.Value, wanted.Category)))
                {
                    if (generated.Remove(wanted.Key, out var redundant))
                    {
                        context.ReadingListTags.Remove(redundant);
                        changed++;
                    }

                    continue;
                }

                if (generated.Remove(wanted.Key, out var existing))
                {
                    if (existing.Value != wanted.Value || existing.Category != wanted.Category || existing.Weight != IssueTagWeight.Unset)
                    {
                        existing.Value = wanted.Value;
                        existing.Category = EmptyAsNull(wanted.Category);
                        existing.Weight = IssueTagWeight.Unset;
                        changed++;
                    }
                }
                else
                {
                    context.ReadingListTags.Add(new ReadingListTag
                    {
                        ReadingListId = listId,
                        Value = wanted.Value,
                        Category = EmptyAsNull(wanted.Category),
                        Weight = IssueTagWeight.Unset,
                        Origin = ReadingListTagOrigin.Generated,
                        GeneratedKey = wanted.Key,
                    });
                    changed++;
                }
            }

            foreach (var obsolete in generated.Values)
            {
                context.ReadingListTags.Remove(obsolete);
                changed++;
            }
        }

        if (changed > 0)
        {
            context.SaveChanges();
        }

        return changed;
    }

    public static int ReconcileAll(Func<PaperbunkrDbContext> contextFactory, int batchSize = 100)
    {
        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize));
        }

        int total = 0;
        int lastId = 0;
        while (true)
        {
            int[] ids;
            using (var context = contextFactory())
            {
                ids = context.ReadingLists.AsNoTracking().Where(list => list.Id > lastId)
                    .OrderBy(list => list.Id).Select(list => list.Id).Take(batchSize).ToArray();
            }

            if (ids.Length == 0)
            {
                return total;
            }

            using (var context = contextFactory())
            {
                total += Reconcile(context, ids);
            }

            lastId = ids[^1];
        }
    }

    public static bool SameTag(string? leftValue, string? leftCategory, string? rightValue, string? rightCategory) =>
        string.Equals(Normalize(leftValue), Normalize(rightValue), StringComparison.OrdinalIgnoreCase)
        && string.Equals(Normalize(leftCategory), Normalize(rightCategory), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string? value) => string.Join(' ', (value ?? string.Empty).Trim().Normalize(NormalizationForm.FormKC)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static string? EmptyAsNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
