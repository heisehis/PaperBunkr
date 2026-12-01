namespace Paperbunkr.Data.Entities;

public class LocationAppearance
{
    public int Id { get; set; }

    public int LocationId { get; set; }

    public Location? Location { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }
}
