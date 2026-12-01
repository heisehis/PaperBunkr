using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services.Reader;

public static class BookHighlightPayload
{
    public static string Build(IEnumerable<BookHighlightSummary> highlights) =>
        JsonSerializer.Serialize(highlights.Select(h => new
        {
            id = h.Id,
            blockId = h.BlockId,
            startOffset = h.StartOffset,
            length = h.Length,
            color = h.Color.ToString(),
            hasNote = !string.IsNullOrWhiteSpace(h.Note),
        }));
}
