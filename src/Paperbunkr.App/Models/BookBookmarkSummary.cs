using System;

namespace Paperbunkr.App.Models;

public sealed class BookBookmarkSummary
{
    public int Id { get; init; }

    public int ChapterIndex { get; init; }

    public string BlockId { get; init; } = string.Empty;

    public string ChapterTitle { get; init; } = string.Empty;

    public string Excerpt { get; init; } = string.Empty;

    public DateTime CreatedTime { get; init; }
}
