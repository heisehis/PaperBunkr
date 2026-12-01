namespace Paperbunkr.Data.Entities;

public class BookHighlight
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public int ChapterIndex { get; set; }

    public string BlockId { get; set; } = string.Empty;

    public int StartOffset { get; set; }

    public int Length { get; set; }

    public BookHighlightColor Color { get; set; }

    public string? Note { get; set; }

    public string Excerpt { get; set; } = string.Empty;

    public DateTime CreatedTime { get; set; }
}
