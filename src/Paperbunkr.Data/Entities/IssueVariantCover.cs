namespace Paperbunkr.Data.Entities;

public class IssueVariantCover
{
    public int Id { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }

    public string? Name { get; set; }

    public string ImageUrl { get; set; } = string.Empty;
}
