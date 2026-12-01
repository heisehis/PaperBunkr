using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed class BookHighlightSummary
{
    public int Id { get; init; }

    public int ChapterIndex { get; init; }

    public string BlockId { get; init; } = string.Empty;

    public int StartOffset { get; init; }

    public int Length { get; init; }

    public BookHighlightColor Color { get; init; }

    public string? Note { get; init; }

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);

    public string ChapterTitle { get; init; } = string.Empty;

    public string Excerpt { get; init; } = string.Empty;

    public DateTime CreatedTime { get; init; }
}
