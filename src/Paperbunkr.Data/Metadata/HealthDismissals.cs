using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class HealthDismissals
{
    public const string CollectionGap = "gap";

    public const string ChapterAlignment = "chapter-alignment";

    public const string Consistency = "consistency";

    public const string ContinuitySuggestion = "continuity-suggest";

    public const string ListOrder = "list-order";

    public static HashSet<string> KeysFor(PaperbunkrDbContext context, string kind) =>
        context.HealthFindingDismissals.Where(d => d.Kind == kind).Select(d => d.Key).ToHashSet(StringComparer.Ordinal);

    public static List<HealthFindingDismissal> RowsFor(PaperbunkrDbContext context, string kind) =>
        context.HealthFindingDismissals.Where(d => d.Kind == kind).OrderByDescending(d => d.DismissedAt).ToList();

    public static bool IsDismissed(PaperbunkrDbContext context, string kind, string key) =>
        context.HealthFindingDismissals.Any(d => d.Kind == kind && d.Key == key);

    public static void Dismiss(PaperbunkrDbContext context, string kind, string key, string? label = null)
    {
        if (IsDismissed(context, kind, key))
        {
            return;
        }

        context.HealthFindingDismissals.Add(new HealthFindingDismissal { Kind = kind, Key = key, Label = label, DismissedAt = DateTime.UtcNow });
        context.SaveChanges();
    }

    public static bool Restore(PaperbunkrDbContext context, string kind, string key)
    {
        var rows = context.HealthFindingDismissals.Where(d => d.Kind == kind && d.Key == key).ToList();
        if (rows.Count == 0)
        {
            return false;
        }

        context.HealthFindingDismissals.RemoveRange(rows);
        context.SaveChanges();
        return true;
    }
}
