using cYo.Common.Text;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.SmartLists;

internal static class SeriesStatistics
{
    public readonly record struct Key(string Series, string Volume);

    public readonly record struct Stats(float LastNumber, int MaxYear, int MaxCount, int MaxGapSize,
        DateTime? LastAdded, DateTime? LastOpened, DateTime? LastPublished, DateTime? LastReleased);

    public static Key KeyOf(Issue issue) => new(issue.Series?.Name ?? string.Empty, issue.EffectiveVolume() ?? string.Empty);

    public static Dictionary<Key, Stats> Compute(IEnumerable<Issue> issues) =>
        issues.GroupBy(KeyOf).ToDictionary(g => g.Key, g => Of(g.ToList()));

    public static Stats Of(IReadOnlyCollection<Issue> group)
    {
        float lastNumber = group.Max(SafeNumber);
        int maxYear = group.Max(i => i.EffectiveYear() ?? -1);
        int maxCount = group.Max(i => i.Count ?? -1);
        return new Stats(lastNumber, maxYear, maxCount, MaxGapSize(group),
            group.MaxDate(i => i.AddedTime), group.MaxDate(i => i.OpenedTime),
            group.MaxDate(i => PublishedDate(i)), group.MaxDate(i => i.ReleasedTime));
    }

    private static DateTime? MaxDate(this IReadOnlyCollection<Issue> group, Func<Issue, DateTime?> selector)
    {
        DateTime[] values = group.Select(selector).Where(d => d.HasValue).Select(d => d!.Value).ToArray();
        return values.Length == 0 ? null : values.Max();
    }

    private static DateTime? PublishedDate(Issue issue)
    {
        int year = issue.EffectiveYear() ?? 0;
        if (year <= 0) return null;
        year = Math.Clamp(year, 1, 9999);
        int month = Math.Clamp(issue.Month ?? 1, 1, 12);
        int day = Math.Clamp(issue.Day ?? 1, 1, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day);
    }

    public static float SafeNumber(Issue issue) => ParseNumber(issue.EffectiveNumber(), out float number) ? number : -1f;

    public static bool ParseNumber(string? text, out float number)
    {
        text = text?.Trim() ?? string.Empty;
        if (text == "1/2")
        {
            number = 0.5f;
            return true;
        }

        return text.TryParse(out number, invariant: true);
    }

    private static int MaxGapSize(IReadOnlyCollection<Issue> group)
    {
        var numbers = group
            .SelectMany(i => new[] { SafeNumber(i) }.Concat(RangeNumbers(i)))
            .Where(n => n > 0f)
            .OrderBy(n => n)
            .ToList();
        if (numbers.Count == 0)
        {
            return 0;
        }

        float largest = 0f;
        float previous = numbers[0];
        foreach (float n in numbers.Skip(1))
        {
            float step = n - previous;
            if (step > 1f)
            {
                largest = Math.Max(largest, step);
            }

            previous = n;
        }

        return (int)largest;
    }

    private static IEnumerable<float> RangeNumbers(Issue issue) =>
        new TextNumberFloat(issue.EffectiveNumber() ?? string.Empty).GetRange().Skip(1);
}
