using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;

namespace Paperbunkr.App.Services;

public sealed record BookTocEntry(int ChapterIndex, string Title, string? Fragment, string? PartTitle, long Length);

public static class BookTocBuilder
{
    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Compiled);

    public static IReadOnlyList<BookTocEntry> Build(IReadOnlyList<BookChapter> chapters)
    {
        var entries = new List<BookTocEntry>();
        for (int i = 0; i < chapters.Count; i++)
        {
            var chapter = chapters[i];
            var sections = chapter.Sections;
            if (sections.Count == 0)
            {
                entries.Add(new BookTocEntry(i, chapter.Title, null, chapter.PartTitle, TextLength(chapter, 0, null)));
                continue;
            }

            string html = chapter.Html ?? string.Empty;
            var offsets = sections.Select(s => s.Fragment is null ? 0 : Math.Max(0, EpubBookSource.OffsetOf(html, s.Fragment))).ToList();
            for (int s = 0; s < sections.Count; s++)
            {
                int end = s + 1 < sections.Count ? offsets[s + 1] : html.Length;
                entries.Add(new BookTocEntry(i, sections[s].Title, sections[s].Fragment, sections[s].PartTitle ?? chapter.PartTitle, TextLength(chapter, offsets[s], end)));
            }
        }

        return entries;
    }

    public static int ActiveIndex(IReadOnlyList<BookTocEntry> entries, int chapterIndex, string? currentHtml, string? blockId)
    {
        int first = -1;
        int active = -1;
        int blockOffset = !string.IsNullOrEmpty(blockId) && currentHtml is not null ? EpubBookSource.OffsetOf(currentHtml, blockId) : -1;

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].ChapterIndex != chapterIndex)
            {
                continue;
            }

            if (first < 0)
            {
                first = i;
            }

            if (blockOffset < 0 || currentHtml is null)
            {
                continue;
            }

            int entryOffset = entries[i].Fragment is null ? 0 : EpubBookSource.OffsetOf(currentHtml, entries[i].Fragment!);
            if (entryOffset >= 0 && entryOffset <= blockOffset)
            {
                active = i;
            }
        }

        return active >= 0 ? active : first;
    }

    private static long TextLength(BookChapter chapter, int start, int? end)
    {
        if (chapter.Html is null)
        {
            return chapter.Paragraphs.Sum(p => (long)p.Text.Length);
        }

        int from = Math.Clamp(start, 0, chapter.Html.Length);
        int to = Math.Clamp(end ?? chapter.Html.Length, from, chapter.Html.Length);
        return Tags.Replace(chapter.Html.AsSpan(from, to - from).ToString(), string.Empty).Trim().Length;
    }
}
