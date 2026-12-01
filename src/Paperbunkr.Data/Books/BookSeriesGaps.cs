namespace Paperbunkr.Data.Books;

public static class BookSeriesGaps
{
    public const int MaxSpread = 200;

    public static IReadOnlyList<int> Find(IEnumerable<float?> seriesIndices)
    {
        var all = seriesIndices.ToList();
        if (all.Count == 0 || all.Any(i => i is null))
        {
            return Array.Empty<int>();
        }

        var wholes = all
            .Select(i => i!.Value)
            .Where(i => i >= 0f && MathF.Floor(i) == i)
            .Select(i => (int)i)
            .Distinct()
            .OrderBy(i => i)
            .ToList();
        if (wholes.Count < 2)
        {
            return Array.Empty<int>();
        }

        int min = wholes[0];
        int max = wholes[^1];
        if (max - min > MaxSpread)
        {
            return Array.Empty<int>();
        }

        var owned = wholes.ToHashSet();
        return Enumerable.Range(min, max - min + 1).Where(n => !owned.Contains(n)).ToList();
    }
}
