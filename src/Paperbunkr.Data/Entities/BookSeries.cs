namespace Paperbunkr.Data.Entities;

public class BookSeries
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? SortName { get; set; }

    public string? Author { get; set; }

    public List<Book> Books { get; set; } = new();
}
