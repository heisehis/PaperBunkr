using System.Globalization;
using System.Text;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.ReadingLists;

public static class ReadingListTagGenerator
{
    public sealed record GeneratedTag(string Value, string Category, string Key);

    public static IReadOnlyList<GeneratedTag> Generate(
        string? source,
        ReadingListType type,
        string? storyEventName,
        string? continuityName,
        IEnumerable<(string Value, string? Category)> issueTags)
    {
        var result = new Dictionary<string, GeneratedTag>(StringComparer.OrdinalIgnoreCase);

        AddMetadata(result, "metadata:source", "Source", source is { Length: > 0 }
            ? ReadingListSourceRegistry.GetDisplayName(source)
            : null);
        AddMetadata(result, "metadata:type", "List type", type.ToString());
        AddMetadata(result, "metadata:event", "Story Event", storyEventName);
        AddMetadata(result, "metadata:continuity", "Continuity", continuityName);

        foreach (var tag in issueTags)
        {
            string value = tag.Value.Trim();
            if (value.Length == 0)
            {
                continue;
            }

            string category = tag.Category?.Trim() ?? string.Empty;
            string key = $"issue:{Normalize(category)}:{Normalize(value)}";
            result.TryAdd(key, new GeneratedTag(value, category, key));
        }

        return result.Values.OrderBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Value, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static void AddMetadata(IDictionary<string, GeneratedTag> result, string key, string category, string? rawValue)
    {
        string value = rawValue?.Trim() ?? string.Empty;
        if (value.Length > 0)
        {
            result[key] = new GeneratedTag(value, category, key);
        }
    }

    private static string Normalize(string value) => string.Join(' ', value.Trim().Normalize(NormalizationForm.FormKC)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
