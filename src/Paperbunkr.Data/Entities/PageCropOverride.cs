namespace Paperbunkr.Data.Entities;

public class PageCropOverride
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public PageCropMode Mode { get; set; }
}
