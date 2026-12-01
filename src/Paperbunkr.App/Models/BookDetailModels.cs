using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public enum BookDetailTab
{
    Overview,
    Chapters,
    Notes,

    YourReading,
}

public enum BookChapterState
{
    Unread,
    Current,
    Read,
}

public enum BookNoteKind
{
    Highlight,
    Bookmark,
    Region,
}

public enum BookNoteKindFilter
{
    All,
    Highlights,
    Bookmarks,
    Regions,
}

public sealed class BookNoteEntry
{
    public BookNoteKind Kind { get; init; }

    public int Id { get; init; }

    public int ChapterIndex { get; init; }

    public string ChapterTitle { get; init; } = string.Empty;

    public string BlockId { get; init; } = string.Empty;

    public int PageIndex { get; init; }

    public string Excerpt { get; init; } = string.Empty;

    public string? Note { get; init; }

    public BookHighlightColor? Color { get; init; }

    public DateTime Created { get; init; }

    public bool IsHighlight => Kind == BookNoteKind.Highlight;

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);

    public string KindLabel => Kind switch
    {
        BookNoteKind.Highlight => "Highlight",
        BookNoteKind.Bookmark => "Bookmark",
        _ => "Captured region",
    };

    public string Where => Kind == BookNoteKind.Region ? $"Page {PageIndex + 1}" : ChapterTitle;

    public string CreatedLabel => Created.ToLocalTime().ToString("MMM d, yyyy");
}

public sealed record BookStatTile(string Label, string Value);
