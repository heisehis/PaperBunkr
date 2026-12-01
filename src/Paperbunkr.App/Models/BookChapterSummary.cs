namespace Paperbunkr.App.Models;

public sealed class BookChapterSummary
{
    public int Index { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? Fragment { get; init; }

    public bool IsActive { get; init; }

    public BookChapterState State { get; init; }

    public double LengthFraction { get; init; }

    public double CurrentFraction { get; init; }

    public bool IsRead => State == BookChapterState.Read;

    public bool IsCurrent => State == BookChapterState.Current;

    public bool IsUnread => State == BookChapterState.Unread;

    public string? PartTitle { get; init; }
}
