using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Services.Reader;

public sealed record BookPageStart(int UnitIndex, string BlockId, int WordOffset);

public sealed class BookPageMap
{
    private static readonly Regex SentenceEnd = new(@"(?<=[.!?…][""'”’)\]]?)\s+", RegexOptions.Compiled);

    private readonly Dictionary<(int Unit, string Block), int> _pageOfBlock;

    private BookPageMap(IReadOnlyList<BookPageStart> pages, Dictionary<(int, string), int> pageOfBlock)
    {
        Pages = pages;
        _pageOfBlock = pageOfBlock;
    }

    public IReadOnlyList<BookPageStart> Pages { get; }

    public int Count => Pages.Count;

    public static BookPageMap Build(IReadOnlyList<IReadOnlyList<BookBlock>> units, int minWords, int maxWords)
    {
        maxWords = Math.Max(maxWords, minWords + 1);
        var pages = new List<BookPageStart>();
        var pageOfBlock = new Dictionary<(int, string), int>();

        for (int unit = 0; unit < units.Count; unit++)
        {
            int wordsOnPage = 0;
            bool unitStarted = false;

            foreach (var block in units[unit])
            {
                foreach (var (wordOffset, words) in Segments(block.Text, maxWords))
                {
                    bool close = unitStarted && (wordsOnPage >= minWords || (wordsOnPage + words > maxWords && wordsOnPage >= minWords / 2));
                    if (!unitStarted || close)
                    {
                        pages.Add(new BookPageStart(unit, block.BlockId, wordOffset));
                        wordsOnPage = 0;
                        unitStarted = true;
                    }

                    pageOfBlock.TryAdd((unit, block.BlockId), pages.Count - 1);
                    wordsOnPage += words;
                }
            }

            if (!unitStarted)
            {
                pages.Add(new BookPageStart(unit, string.Empty, 0));
            }
        }

        return new BookPageMap(pages, pageOfBlock);
    }

    public int PageOf(int unitIndex, string? blockId)
    {
        if (blockId is not null && _pageOfBlock.TryGetValue((unitIndex, blockId), out int page))
        {
            return page;
        }

        for (int i = 0; i < Pages.Count; i++)
        {
            if (Pages[i].UnitIndex == unitIndex)
            {
                return i;
            }
        }

        return -1;
    }

    private static IEnumerable<(int WordOffset, int Words)> Segments(string text, int maxWords)
    {
        int total = CountWords(text);
        if (total <= maxWords)
        {
            yield return (0, total);
            yield break;
        }

        int offset = 0;
        int run = 0;
        foreach (string sentence in SentenceEnd.Split(text))
        {
            int words = CountWords(sentence);
            if (run > 0 && run + words > maxWords)
            {
                yield return (offset, run);
                offset += run;
                run = 0;
            }

            run += words;
        }

        if (run > 0)
        {
            yield return (offset, run);
        }
    }

    private static int CountWords(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
