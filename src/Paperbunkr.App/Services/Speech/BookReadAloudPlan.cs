using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.Services.Speech;

public sealed record SpeechBlock(string BlockId, string Text);

public static class BookReadAloudPlan
{
    public static IReadOnlyList<SpeechBlock> Build(string? chapterHtml, string? startBlockId)
    {
        if (string.IsNullOrWhiteSpace(chapterHtml))
        {
            return Array.Empty<SpeechBlock>();
        }

        var blocks = BookBlockReader.Read(chapterHtml).Select(b => new SpeechBlock(b.BlockId, b.Text)).ToList();

        if (startBlockId is not null && Number(startBlockId) is int startNumber)
        {
            return blocks.Where(b => Number(b.BlockId) >= startNumber).ToList();
        }

        return blocks;
    }

    private static int? Number(string blockId) =>
        blockId.StartsWith("pb-p", StringComparison.Ordinal) && int.TryParse(blockId.AsSpan(4), out int n) ? n : null;
}
