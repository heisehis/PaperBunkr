using System;
using System.Collections.Generic;
using System.Linq;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;

namespace Paperbunkr.App.Services.Reader;

public sealed record BookUnit(int FileIndex, int Start, int End, string Title, string? Fragment)
{
    public string? Slice(string? injectedFileHtml) =>
        injectedFileHtml is null ? null : injectedFileHtml.Substring(Math.Min(Start, injectedFileHtml.Length), Math.Max(0, Math.Min(End, injectedFileHtml.Length) - Start));
}

public sealed class BookUnitSet
{
    public BookUnitSet(IReadOnlyList<BookUnit> units, IReadOnlyList<int> rowToUnit)
    {
        Units = units;
        RowToUnit = rowToUnit;
    }

    public IReadOnlyList<BookUnit> Units { get; }

    public IReadOnlyList<int> RowToUnit { get; }

    public int UnitOf(int fileIndex, string? injectedFileHtml, string? blockId)
    {
        int first = -1;
        int found = -1;
        int offset = !string.IsNullOrEmpty(blockId) && injectedFileHtml is not null ? EpubBookSource.OffsetOf(injectedFileHtml, blockId) : -1;
        for (int i = 0; i < Units.Count; i++)
        {
            if (Units[i].FileIndex != fileIndex)
            {
                continue;
            }

            if (first < 0)
            {
                first = i;
            }

            if (offset >= 0 && Units[i].Start <= offset)
            {
                found = i;
            }
        }

        return found >= 0 ? found : Math.Max(0, first);
    }

    public int RowOf(int unitIndex)
    {
        for (int row = 0; row < RowToUnit.Count; row++)
        {
            if (RowToUnit[row] == unitIndex)
            {
                return row;
            }
        }

        return -1;
    }
}

public static class BookUnitSlicer
{
    public static BookUnitSet Build(IReadOnlyList<BookTocEntry> rows, IReadOnlyList<string?> injectedFiles)
    {
        var units = new List<BookUnit>();
        var rowToUnit = new int[rows.Count];

        for (int file = 0; file < injectedFiles.Count; file++)
        {
            string? html = injectedFiles[file];
            int length = html?.Length ?? 0;
            var fileRows = Enumerable.Range(0, rows.Count).Where(r => rows[r].ChapterIndex == file).ToList();

            var cuts = new List<(int Start, string Title, string? Fragment)>();
            var rowCut = new Dictionary<int, int>();
            foreach (int r in fileRows)
            {
                int start = cuts.Count == 0 ? 0 : ElementStart(html, rows[r].Fragment);
                if (cuts.Count == 0 || start > cuts[^1].Start)
                {
                    cuts.Add((start, rows[r].Title, cuts.Count == 0 ? null : rows[r].Fragment));
                }

                rowCut[r] = cuts.Count - 1;
            }

            if (cuts.Count == 0)
            {
                cuts.Add((0, $"Chapter {file + 1}", null));
            }

            int firstUnit = units.Count;
            for (int c = 0; c < cuts.Count; c++)
            {
                int end = c + 1 < cuts.Count ? cuts[c + 1].Start : length;
                units.Add(new BookUnit(file, cuts[c].Start, end, cuts[c].Title, cuts[c].Fragment));
            }

            foreach (var (row, cut) in rowCut)
            {
                rowToUnit[row] = firstUnit + cut;
            }
        }

        return new BookUnitSet(units, rowToUnit);
    }

    private static int ElementStart(string? html, string? fragment)
    {
        if (html is null || fragment is null)
        {
            return -1;
        }

        int at = EpubBookSource.OffsetOf(html, fragment);
        return at < 0 ? -1 : Math.Max(0, html.LastIndexOf('<', at));
    }
}
