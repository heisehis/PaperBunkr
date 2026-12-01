namespace Paperbunkr.Data.Entities;

public class PageReport
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public PageReportReason Reason { get; set; }

    public DateTime CreatedAt { get; set; }

    public bool Acknowledged { get; set; }
}
