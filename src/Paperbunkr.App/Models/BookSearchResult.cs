namespace Paperbunkr.App.Models;

public sealed class BookSearchResult
{
    public int ChapterIndex { get; init; }

    public int CharacterOffset { get; init; }

    public string? BlockId { get; init; }

    public string ChapterTitle { get; init; } = string.Empty;

    public string Excerpt { get; init; } = string.Empty;
}
