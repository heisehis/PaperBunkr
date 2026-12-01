namespace Paperbunkr.Data.Entities;

public class IssuePage
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public PageType PageType { get; set; } = PageType.Story;

    public int RotationDegrees { get; set; }

    public PageSpreadPosition? SpreadPosition { get; set; }
}
