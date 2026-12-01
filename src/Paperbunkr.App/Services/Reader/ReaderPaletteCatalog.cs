using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Services.Reader;

public sealed record ReaderPaletteEntry(string Title, string Group, string? Shortcut, Action Run);

public static class ReaderPaletteCatalog
{
    public const int MaxResults = 12;

    public const int MaxUntyped = 30;

    private static readonly Regex PageNumber = new(@"^\s*(?:go\s*to\s*)?(?:page|pg|p|#)?\s*(\d{1,6})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool TryParsePageNumber(string? query, out int page)
    {
        page = 0;
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        var match = PageNumber.Match(query);
        return match.Success && int.TryParse(match.Groups[1].Value, out page) && page >= 0;
    }

    public static IReadOnlyList<ReaderPaletteEntry> Rank(IReadOnlyList<ReaderPaletteEntry> entries, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return entries.Take(MaxUntyped).ToList();
        }

        string trimmed = query.Trim();
        var scored = new List<(ReaderPaletteEntry Entry, int Score, int Order)>();
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            int? title = QuickOpenMatcher.Score(trimmed, entry.Title);
            int? grouped = QuickOpenMatcher.Score(trimmed, $"{entry.Group} {entry.Title}");
            int? best = title is null ? grouped : grouped is null ? title : Math.Max(title.Value, grouped.Value);
            if (best is { } score)
            {
                scored.Add((entry, score, i));
            }
        }

        return scored
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Entry.Title.Length)
            .ThenBy(s => s.Order)
            .Take(MaxResults)
            .Select(s => s.Entry)
            .ToList();
    }
}
