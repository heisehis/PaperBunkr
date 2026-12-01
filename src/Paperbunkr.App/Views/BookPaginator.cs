using System;
using System.Collections.Generic;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;

namespace Paperbunkr.App.Views;

public static class BookPaginator
{
    public const string ParagraphSeparator = "\n\n";

    public static int[] ComputeParagraphOffsets(IReadOnlyList<BookParagraph> paragraphs)
    {
        var offsets = new int[paragraphs.Count];
        int running = 0;
        for (int i = 0; i < paragraphs.Count; i++)
        {
            offsets[i] = running;
            running += paragraphs[i].Text.Length + ParagraphSeparator.Length;
        }

        return offsets;
    }

    public static int FindParagraphIndex(IReadOnlyList<BookParagraph> paragraphs, int characterOffset)
    {
        if (paragraphs.Count == 0)
        {
            return 0;
        }

        int[] offsets = ComputeParagraphOffsets(paragraphs);
        int index = Array.BinarySearch(offsets, characterOffset);
        if (index >= 0)
        {
            return index;
        }

        int insertionPoint = ~index;
        return Math.Clamp(insertionPoint - 1, 0, paragraphs.Count - 1);
    }
}
