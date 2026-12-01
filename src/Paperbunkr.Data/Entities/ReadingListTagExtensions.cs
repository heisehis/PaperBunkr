using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.Data.Entities;

public static class ReadingListTagExtensions
{
    public static string? JoinedTags(this ReadingList list)
    {
        var values = list.Tags.Where(t => t.Origin == ReadingListTagOrigin.User).Select(t => t.Value).ToList();
        return values.Count > 0 ? string.Join(", ", values) : null;
    }

    public static void MergeFrom(this ReadingList list, IEnumerable<string?> rawValues)
    {
        var incoming = SplitDistinct(rawValues);
        var existing = list.Tags.Where(t => t.Origin == ReadingListTagOrigin.User).ToList();

        foreach (var tag in existing)
        {
            if (!incoming.Contains(tag.Value, StringComparer.OrdinalIgnoreCase))
            {
                list.Tags.Remove(tag);
            }
        }

        var existingValues = new HashSet<string>(existing.Select(t => t.Value), StringComparer.OrdinalIgnoreCase);
        foreach (string value in incoming)
        {
            if (!existingValues.Contains(value))
            {
                list.Tags.Add(new ReadingListTag
                {
                    ReadingListId = list.Id,
                    Value = value,
                    Category = "Uncategorized",
                    Weight = IssueTagWeight.Unset,
                });
            }
        }
    }

    private static List<string> SplitDistinct(IEnumerable<string?> rawValues)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        foreach (string? raw in rawValues)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            foreach (string part in raw.Split(','))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0 && seen.Add(trimmed))
                {
                    result.Add(trimmed);
                }
            }
        }

        return result;
    }
}
