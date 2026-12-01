using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class BooksAlphabet
{
    public static string? KeyFor(BookCardSample card, BooksSortField sort) =>
        sort == BooksSortField.Author ? card.Author : card.Title;

    public static bool Applies(bool grouped, BooksGroupField group, BooksSortField sort) =>
        grouped ? group != BooksGroupField.Status : sort is BooksSortField.Title or BooksSortField.Author;

    public static IReadOnlyList<AlphabetIndexEntry> Build(IEnumerable<BookCardSample> flat, IEnumerable<BookCardGroup> groups, bool grouped, BooksSortField sort) =>
        AlphabetIndexEntry.Build(grouped ? groups.Select(g => g.Header) : flat.Select(c => KeyFor(c, sort)));

    public static int FirstBookIndex(IReadOnlyList<BookCardSample> flat, BooksSortField sort, string letter)
    {
        for (int i = 0; i < flat.Count; i++)
        {
            if (AlphabetIndexEntry.LetterFor(KeyFor(flat[i], sort)) == letter)
            {
                return i;
            }
        }

        return -1;
    }

    public static int FirstGroupIndex(IReadOnlyList<BookCardGroup> groups, string letter)
    {
        for (int i = 0; i < groups.Count; i++)
        {
            if (AlphabetIndexEntry.LetterFor(groups[i].Header) == letter)
            {
                return i;
            }
        }

        return -1;
    }
}
