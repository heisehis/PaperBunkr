namespace Paperbunkr.Data.Entities;

public class PageHash
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public long Hash { get; set; }

    public string ContentStamp { get; set; } = string.Empty;
}
