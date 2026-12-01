namespace Paperbunkr.Data.ReadingLists;

public sealed record ReadingListOverlapPair(int ListA, int ListB, int Shared, int SmallerCount)
{
    public double Fraction => SmallerCount == 0 ? 0 : (double)Shared / SmallerCount;

    public int Other(int listId) => listId == ListA ? ListB : ListA;
}

public static class ReadingListOverlap
{
    public const double Threshold = 0.60;

    public const int MinimumSmallerCount = 5;

    public static IReadOnlyList<ReadingListOverlapPair> Find(
        IReadOnlyList<(int ListId, IReadOnlySet<int> IssueIds)> lists, IReadOnlySet<(int, int)> dismissed)
    {
        var sizes = lists.ToDictionary(l => l.ListId, l => l.IssueIds.Count);
        var listsByIssue = new Dictionary<int, List<int>>();
        foreach (var (listId, issueIds) in lists)
        {
            if (issueIds.Count < MinimumSmallerCount)
            {
                continue;
            }

            foreach (int issueId in issueIds)
            {
                if (!listsByIssue.TryGetValue(issueId, out var holders))
                {
                    listsByIssue[issueId] = holders = new List<int>();
                }

                holders.Add(listId);
            }
        }

        var shared = new Dictionary<(int, int), int>();
        foreach (var holders in listsByIssue.Values)
        {
            for (int i = 0; i < holders.Count; i++)
            {
                for (int j = i + 1; j < holders.Count; j++)
                {
                    var key = Normalize(holders[i], holders[j]);
                    shared[key] = shared.GetValueOrDefault(key) + 1;
                }
            }
        }

        var pairs = new List<ReadingListOverlapPair>();
        foreach (var ((a, b), count) in shared)
        {
            int smaller = Math.Min(sizes[a], sizes[b]);
            if (smaller >= MinimumSmallerCount && count >= Threshold * smaller && !dismissed.Contains((a, b)))
            {
                pairs.Add(new ReadingListOverlapPair(a, b, count, smaller));
            }
        }

        return pairs.OrderByDescending(p => p.Fraction).ThenBy(p => p.ListA).ThenBy(p => p.ListB).ToList();
    }

    public static (int, int) Normalize(int a, int b) => a < b ? (a, b) : (b, a);
}
