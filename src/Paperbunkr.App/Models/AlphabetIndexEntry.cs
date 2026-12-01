using System;
using System.Collections.Generic;
using System.Linq;
using cYo.Common.Text;

namespace Paperbunkr.App.Models;

public sealed record AlphabetIndexEntry(string Letter, bool HasItems)
{
    private static readonly string[] AllLetters =
        Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).Append("#").ToArray();

    public static string LetterFor(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        trimmed = trimmed[trimmed.IndexAfterArticle()..].TrimStart();
        char first = trimmed.Length > 0 ? char.ToUpperInvariant(trimmed[0]) : '\0';
        return char.IsAsciiLetter(first) ? first.ToString() : "#";
    }

    public static string? LetterForItem(object? item) => item switch
    {
        GridSectionHeader h => h.Header,
        SeriesCardGroup g => g.Header,
        IssueListRowGroup g => g.Header,
        IssueListRow r => LetterFor(r.SeriesName),
        SeriesCardSample c => LetterFor(c.Name),
        string s => LetterFor(s),
        _ => null,
    };

    public static IReadOnlyList<AlphabetIndexEntry> Build(IEnumerable<string?> names)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? name in names)
        {
            present.Add(LetterFor(name));
        }

        return AllLetters.Select(l => new AlphabetIndexEntry(l, present.Contains(l))).ToList();
    }
}
