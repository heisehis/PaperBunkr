namespace Paperbunkr.Data.Entities;

public class IssueBookmark
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public string? Label { get; set; }

    public string? Note { get; set; }

    public DateTime CreatedTime { get; set; }
}
