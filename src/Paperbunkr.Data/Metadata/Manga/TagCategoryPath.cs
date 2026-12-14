using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.Data.Metadata.Manga;

public static class TagCategoryPath
{
    public const string Separator = " > ";

    public const string Uncategorized = "Uncategorized";

    public static IReadOnlyList<string> Split(string? category) =>
        string.IsNullOrWhiteSpace(category)
            ? Array.Empty<string>()
            : category.Split('>', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string FromNamePath(string? namePath, string? name)
    {
        var segments = Split(namePath).ToList();
        if (segments.Count > 1 && string.Equals(segments[^1], name?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            segments.RemoveAt(segments.Count - 1);
        }

        return segments.Count == 0 ? Uncategorized : string.Join(Separator, segments);
    }

    public static bool IsMoreSpecific(string? incoming, string? current)
    {
        var next = Split(incoming);
        var have = Split(current);
        if (next.Count == 0 || next is [Uncategorized])
        {
            return false;
        }

        if (have.Count == 0 || have is [Uncategorized])
        {
            return true;
        }

        return next.Count > have.Count && have.SequenceEqual(next.Take(have.Count), StringComparer.OrdinalIgnoreCase);
    }
}
