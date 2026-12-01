using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.ReadingLists;

public sealed record CanonicalEntry(int Position, ArcIssue Arc, int? LocalIssueId);

public sealed record CanonicalDiff(string SourceKey, string SourceName, int ListId, IReadOnlyList<CanonicalEntry> Entries, IReadOnlyList<CanonicalEntry> Missing, int OutOfOrderCount)
{
    public bool Matches => Missing.Count == 0 && OutOfOrderCount == 0;
}

public static class ReadingListCanonicalDiff
{
    public static (IReadingListSource Source, string ArcId)? ChooseSource(StoryEvent storyEvent, Func<string, IReadingListSource?> getSource, bool preferMetron = false)
    {
        var candidates = new List<(string Key, string? ArcId)> { ("ComicVine", storyEvent.ComicVineArcId), ("Metron", storyEvent.MetronArcId) };
        if (preferMetron)
        {
            candidates.Reverse();
        }

        foreach (var (key, arcId) in candidates)
        {
            if (!string.IsNullOrEmpty(arcId) && getSource(key) is { } source)
            {
                return (source, arcId);
            }
        }

        return null;
    }

    public static IReadOnlyList<string> AvailableSourceKeys(StoryEvent storyEvent, Func<string, IReadingListSource?> getSource) =>
        new[] { ("ComicVine", storyEvent.ComicVineArcId), ("Metron", storyEvent.MetronArcId) }
            .Where(c => !string.IsNullOrEmpty(c.Item2) && getSource(c.Item1) is not null)
            .Select(c => c.Item1)
            .ToList();

    public static async Task<IReadOnlyList<ArcIssue>> FetchAsync(IReadingListSource source, string arcId, CancellationToken cancellationToken) =>
        await source.GetArcIssuesInOrderAsync(arcId, cancellationToken).ConfigureAwait(false);

    public static CanonicalDiff Compute(PaperbunkrDbContext context, int listId, string sourceKey, IReadOnlyList<ArcIssue> providerOrder)
    {
        var local = Matching.ReadingListResolver.FindExisting(context, providerOrder.Select(arc => arc.ToReference(sourceKey)).ToList());
        var entries = providerOrder
            .Select((arc, position) => new CanonicalEntry(position, arc, local[position]))
            .ToList();

        var listIssueIds = context.ReadingListItems.Where(i => i.ReadingListId == listId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => i.IssueId)
            .ToList();
        var inList = listIssueIds.ToHashSet();
        var positionOf = FirstPositions(entries);

        var missing = entries.Where(e => e.LocalIssueId is not int id || !inList.Contains(id))
            .GroupBy(e => e.LocalIssueId ?? -1 - e.Position)
            .Select(g => g.First())
            .ToList();

        var knownPositions = listIssueIds.Where(positionOf.ContainsKey).Select(id => positionOf[id]).ToList();
        int outOfOrder = knownPositions.Count - LongestIncreasingRun(knownPositions);

        return new CanonicalDiff(sourceKey, ReadingListSourceRegistry.GetDisplayName(sourceKey), listId, entries, missing, outOfOrder);
    }

    public static int InsertMissing(PaperbunkrDbContext context, CanonicalDiff diff, LibraryEvents? events = null)
    {
        var list = context.ReadingLists.Include(r => r.Items).First(r => r.Id == diff.ListId);
        context.MarkReadingListManaged(list);

        var ordered = list.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToList();
        var positionOf = FirstPositions(diff.Entries);
        var present = ordered.Select(i => i.IssueId).ToHashSet();
        var added = new List<int>();

        foreach (var entry in diff.Missing.OrderBy(e => e.Position))
        {
            int issueId = entry.LocalIssueId
                ?? ReadingListMatcher.ResolveOrCreatePlaceholder(context, entry.Arc.Series, entry.Arc.Number, year: entry.Arc.Year > 0 ? entry.Arc.Year : null).Id;
            if (!present.Add(issueId))
            {
                continue;
            }

            positionOf.TryAdd(issueId, entry.Position);
            int anchor = -1;
            for (int k = 0; k < ordered.Count; k++)
            {
                if (positionOf.TryGetValue(ordered[k].IssueId, out int p) && p < entry.Position
                    && (anchor < 0 || p >= positionOf[ordered[anchor].IssueId]))
                {
                    anchor = k;
                }
            }

            var item = new ReadingListItem { ReadingListId = list.Id, IssueId = issueId };
            ordered.Insert(anchor + 1, item);
            list.Items.Add(item);
            added.Add(issueId);
        }

        Renumber(ordered);
        list.UpdatedAt = DateTime.UtcNow;
        ReadingListManager.Record(context, list, added.Count > 0 ? ReadingListChangeKind.Added | ReadingListChangeKind.Reordered : ReadingListChangeKind.None,
            added, Array.Empty<int>(), events);
        return added.Count;
    }

    public static int ReorderToMatch(PaperbunkrDbContext context, CanonicalDiff diff, LibraryEvents? events = null)
    {
        var list = context.ReadingLists.Include(r => r.Items).First(r => r.Id == diff.ListId);
        context.MarkReadingListManaged(list);

        var ordered = list.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToList();
        var positionOf = FirstPositions(diff.Entries);
        var slots = Enumerable.Range(0, ordered.Count).Where(k => positionOf.ContainsKey(ordered[k].IssueId)).ToList();
        var known = slots.Select(k => ordered[k]).OrderBy(i => positionOf[i.IssueId]).ToList();

        int moved = 0;
        for (int s = 0; s < slots.Count; s++)
        {
            if (!ReferenceEquals(ordered[slots[s]], known[s]))
            {
                moved++;
            }

            ordered[slots[s]] = known[s];
        }

        if (moved > 0)
        {
            Renumber(ordered);
            list.UpdatedAt = DateTime.UtcNow;
        }

        ReadingListManager.Record(context, list, moved > 0 ? ReadingListChangeKind.Reordered : ReadingListChangeKind.None, Array.Empty<int>(), Array.Empty<int>(), events);
        return moved;
    }

    private static Dictionary<int, int> FirstPositions(IEnumerable<CanonicalEntry> entries)
    {
        var positionOf = new Dictionary<int, int>();
        foreach (var e in entries)
        {
            if (e.LocalIssueId is int id)
            {
                positionOf.TryAdd(id, e.Position);
            }
        }

        return positionOf;
    }

    internal static int LongestIncreasingRun(IReadOnlyList<int> values)
    {
        var tails = new List<int>();
        foreach (int v in values)
        {
            int i = tails.BinarySearch(v);
            if (i < 0)
            {
                i = ~i;
            }

            if (i == tails.Count)
            {
                tails.Add(v);
            }
            else
            {
                tails[i] = v;
            }
        }

        return tails.Count;
    }

    private static void Renumber(List<ReadingListItem> ordered)
    {
        for (int i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
        }
    }
}
