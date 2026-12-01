using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.Data.Metadata;

public static class CompleteCount
{
    private const int NumberCeiling = 1000;

    private const int JumpCheckFrom = 30;

    private const int JumpIssuesPerMonth = 12;

    public static Dictionary<int, int> Compute(IReadOnlyList<Issue> library, IReadOnlyList<Issue> targets)
    {
        var result = new Dictionary<int, int>();
        var groups = library.Where(i => !i.IsPlaceholder).GroupBy(Key).ToDictionary(g => g.Key, g => Analyse(g.ToList()));

        foreach (Issue target in targets)
        {
            if (target.Series is not { IsComplete: true } || !groups.TryGetValue(Key(target), out Group? group) || group.Max is null)
            {
                continue;
            }

            int count = group.Max.Value;
            if (SeriesStatistics.ParseNumber(target.EffectiveNumber(), out float number))
            {
                int n = (int)number;
                if (group.Jump is int jump && n <= jump)
                {
                    count = jump;
                }
                else if (n > count + 1)
                {
                    count = n;
                }
            }

            result[target.Id] = count;
        }

        return result;
    }

    private static (int? SeriesId, string Volume) Key(Issue issue) => (issue.SeriesId, issue.EffectiveVolume() ?? string.Empty);

    private sealed record Group(int? Max, int? Jump);

    private static Group Analyse(List<Issue> books)
    {
        var numbered = new List<(int Month, int Number)>();
        foreach (Issue book in books)
        {
            if (SeriesStatistics.ParseNumber(book.EffectiveNumber(), out float number) && (int)number < NumberCeiling)
            {
                numbered.Add(((book.EffectiveYear() ?? -1) * 12 + (book.Month ?? -1), (int)number));
            }
        }

        if (numbered.Count == 0)
        {
            return new Group(null, null);
        }

        int max = numbered.Max(x => x.Number);
        int? jump = null;
        if (max > JumpCheckFrom)
        {
            var sorted = numbered.OrderBy(x => x.Number).ToList();
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                int issuesPerMonth = Math.Abs(sorted[i + 1].Number - sorted[i].Number) / (Math.Abs(sorted[i + 1].Month - sorted[i].Month) + 1);
                if (issuesPerMonth > JumpIssuesPerMonth && (jump is null || jump > sorted[i].Number))
                {
                    jump = sorted[i].Number;
                }
            }
        }

        return new Group(max, jump);
    }
}
