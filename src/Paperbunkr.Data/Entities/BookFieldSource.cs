namespace Paperbunkr.Data.Entities;

public enum BookFieldSourceKind
{
    File,
    OpenLibrary,
    GoogleBooks,
    Manual,

    Calibre,

    Opds,
}

public class BookFieldSource
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public string Field { get; set; } = string.Empty;

    public BookFieldSourceKind Source { get; set; }

    public DateTime FetchedUtc { get; set; }

    public string? SourceRef { get; set; }
}
