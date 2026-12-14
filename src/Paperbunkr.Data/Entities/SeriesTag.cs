namespace Paperbunkr.Data.Entities;

public class SeriesTag
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public IssueTagField Field { get; set; }

    public string Value { get; set; } = string.Empty;

    public string? Category { get; set; }

    public IssueTagWeight Weight { get; set; } = IssueTagWeight.Unset;

    public bool IsSpoiler { get; set; }
}
