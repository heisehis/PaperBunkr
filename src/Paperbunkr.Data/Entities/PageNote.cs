namespace Paperbunkr.Data.Entities;

public class PageNote
{
    public const int MaxTextLength = 2000;

    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTime CreatedTime { get; set; }

    public DateTime ModifiedTime { get; set; }
}
