namespace Paperbunkr.Data.Entities;

public class CollectionItem
{
    public int Id { get; set; }

    public int CollectionId { get; set; }

    public Collection? Collection { get; set; }

    public int SortOrder { get; set; }

    public int? SeriesId { get; set; }

    public Series? Series { get; set; }

    public int? IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int? BookId { get; set; }

    public Book? Book { get; set; }
}
