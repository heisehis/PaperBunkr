using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.Data.Entities;

public static class IssueTagExtensions
{
    public static string? JoinedGenre(this Issue issue) => Joined(issue, IssueTagField.Genre);

    public static string? JoinedTags(this Issue issue) => Joined(issue, IssueTagField.Tags);

    public static bool HasAny(this Issue issue, IssueTagField field) => issue.Tags.Any(t => t.Field == field);

    public static void MergeFrom(this Issue issue, IssueTagField field, IEnumerable<string?> rawValues)
    {
        var incoming = SplitDistinct(rawValues);
        var existing = issue.Tags.Where(t => t.Field == field).ToList();

        foreach (var tag in existing)
        {
            if (!incoming.Contains(tag.Value, StringComparer.OrdinalIgnoreCase))
            {
                issue.Tags.Remove(tag);
            }
        }

        var existingValues = new HashSet<string>(existing.Select(t => t.Value), StringComparer.OrdinalIgnoreCase);
        string defaultCategory = field == IssueTagField.Genre ? "Genre" : "Uncategorized";
        foreach (string value in incoming)
        {
            if (!existingValues.Contains(value))
            {
                issue.Tags.Add(new IssueTag
                {
                    IssueId = issue.Id,
                    Field = field,
                    Value = value,
                    Category = defaultCategory,
                    Weight = IssueTagWeight.Unset,
                });
            }
        }
    }

    public static void MergeFromCategorized(this Issue issue, IssueTagField field, IEnumerable<(string Value, string Category)> incoming)
    {
        var incomingList = incoming.ToList();
        var incomingValues = new HashSet<string>(incomingList.Select(t => t.Value), StringComparer.OrdinalIgnoreCase);
        var existing = issue.Tags.Where(t => t.Field == field).ToList();

        foreach (var tag in existing)
        {
            if (!incomingValues.Contains(tag.Value))
            {
                issue.Tags.Remove(tag);
            }
        }

        var existingValues = new HashSet<string>(existing.Select(t => t.Value), StringComparer.OrdinalIgnoreCase);
        foreach (var (value, category) in incomingList)
        {
            if (!existingValues.Contains(value))
            {
                issue.Tags.Add(new IssueTag
                {
                    IssueId = issue.Id,
                    Field = field,
                    Value = value,
                    Category = category,
                    Weight = IssueTagWeight.Unset,
                });
            }
        }
    }

    private static string? Joined(Issue issue, IssueTagField field)
    {
        var values = issue.Tags.Where(t => t.Field == field).Select(t => t.Value).ToList();
        return values.Count > 0 ? string.Join(", ", values) : null;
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
