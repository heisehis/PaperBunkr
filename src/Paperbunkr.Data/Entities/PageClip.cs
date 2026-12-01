namespace Paperbunkr.Data.Entities;

public class PageClip
{
    public const int MaxCaptionLength = 200;

    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public int PageNumber { get; set; }

    public double RectX { get; set; }

    public double RectY { get; set; }

    public double RectWidth { get; set; }

    public double RectHeight { get; set; }

    public string ImagePath { get; set; } = string.Empty;

    public string? Caption { get; set; }

    public DateTime CreatedTime { get; set; }
}
