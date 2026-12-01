namespace Paperbunkr.Data.Entities;

public enum BookTagField
{
    Genre,
    Tags,
}

public class BookTag
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public BookTagField Field { get; set; }

    public string Value { get; set; } = string.Empty;

    public string? Category { get; set; }
}
