using System.Globalization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists;

internal static class SameXDifferentY
{
    private static readonly Dictionary<string, SmartListField> FieldsByName = BuildFieldIndex();

    public static HashSet<int> Compute(IReadOnlyList<Issue> library, string? x, string? y)
    {
        var flagged = new HashSet<int>();
        string[] xs = Split(x);
        if (xs.Length == 0)
        {
            return flagged;
        }

        string[] ys = Split(y);
        var groups = new Dictionary<string, List<Issue>>(StringComparer.Ordinal);
        foreach (Issue issue in library)
        {
            string key = string.Concat(xs.Select(name => Resolve(name, issue) is { } value ? "-" + value : string.Empty));
            if (key.Length == 0)
            {
                continue;
            }

            if (!groups.TryGetValue(key, out List<Issue>? members))
            {
                groups[key] = members = new List<Issue>();
            }

            members.Add(issue);
        }

        foreach (List<Issue> members in groups.Values.Where(g => g.Count >= 2))
        {
            if (ys.Length == 0 || ys.Any(name => members.Select(m => Resolve(name, m) ?? "None").Distinct(StringComparer.Ordinal).Skip(1).Any()))
            {
                flagged.UnionWith(members.Select(m => m.Id));
            }
        }

        return flagged;
    }

    private static string? Resolve(string name, Issue issue)
    {
        if (FieldsByName.TryGetValue(name, out SmartListField field))
        {
            return FieldText(field, issue);
        }

        return issue.CustomValues.FirstOrDefault(cv => string.Equals(cv.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;
    }

    private static string? FieldText(SmartListField field, Issue issue) => SmartListCatalog.Definitions[field].DataType switch
    {
        SmartListDataType.Text => SmartListCatalog.TextSelectors[field](issue),
        SmartListDataType.Number => SmartListCatalog.NumberSelectors[field](issue).ToString(CultureInfo.InvariantCulture),
        SmartListDataType.Toggle => SmartListCatalog.ToggleSelectors[field](issue).ToString(),
        SmartListDataType.Date => SmartListCatalog.DateSelectors[field](issue)?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
        _ => null,
    };

    private static string[] Split(string? list) =>
        (list ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static Dictionary<string, SmartListField> BuildFieldIndex()
    {
        var index = new Dictionary<string, SmartListField>(StringComparer.OrdinalIgnoreCase);
        foreach (SmartListFieldDefinition definition in SmartListCatalog.Definitions.Values)
        {
            bool hasSelector = definition.DataType switch
            {
                SmartListDataType.Text => SmartListCatalog.TextSelectors.ContainsKey(definition.Field),
                SmartListDataType.Number => SmartListCatalog.NumberSelectors.ContainsKey(definition.Field),
                SmartListDataType.Toggle => SmartListCatalog.ToggleSelectors.ContainsKey(definition.Field),
                SmartListDataType.Date => SmartListCatalog.DateSelectors.ContainsKey(definition.Field),
                _ => false,
            };
            if (!hasSelector)
            {
                continue;
            }

            index.TryAdd(definition.Field.ToString(), definition.Field);
            index.TryAdd(definition.Label, definition.Field);
        }

        return index;
    }
}
