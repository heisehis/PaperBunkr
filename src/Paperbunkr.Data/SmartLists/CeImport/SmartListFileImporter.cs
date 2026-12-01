using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists.CeImport;

public sealed record SmartListImportResult(SmartList? List, IReadOnlyList<CeImportWarning> Warnings, string? RefusedReason);

public static class SmartListFileImporter
{
    public static SmartListImportResult Import(PaperbunkrDbContext context, string path, CeSmartListReader? reader = null)
    {
        using FileStream stream = File.OpenRead(path);
        CeSmartListDraft draft = (reader ?? new CeSmartListReader()).Read(stream, Path.GetFileNameWithoutExtension(path));
        return Save(context, draft);
    }

    public static SmartListImportResult Save(PaperbunkrDbContext context, CeSmartListDraft draft)
    {
        if (draft.IsEmpty)
        {
            return new SmartListImportResult(
                null,
                draft.Warnings,
                $"'{draft.Name}' was not imported: none of its conditions can be used here, and a list with no conditions would match your whole library.");
        }

        SmartList list = draft.List;
        list.Name = UniqueName(context, draft.Name);
        list.SortOrder = context.SmartLists.Count();
        context.SmartLists.Add(list);
        context.SaveChanges();
        return new SmartListImportResult(list, draft.Warnings, null);
    }

    private static string UniqueName(PaperbunkrDbContext context, string name)
    {
        var existing = context.SmartLists.Select(s => s.Name).ToList().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!existing.Contains(name))
        {
            return name;
        }

        for (int n = 2; ; n++)
        {
            string candidate = $"{name} ({n})";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
