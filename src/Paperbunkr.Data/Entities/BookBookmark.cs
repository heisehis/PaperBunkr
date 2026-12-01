namespace Paperbunkr.Data.Entities;

public class BookBookmark
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public int ChapterIndex { get; set; }

    public string BlockId { get; set; } = string.Empty;

    public double? ProgressionFraction { get; set; }

    public string Excerpt { get; set; } = string.Empty;

    public DateTime CreatedTime { get; set; }
}
