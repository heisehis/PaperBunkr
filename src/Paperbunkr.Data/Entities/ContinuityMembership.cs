namespace Paperbunkr.Data.Entities;

public class ContinuityMembership
{
    public int Id { get; set; }

    public int ContinuityId { get; set; }

    public Continuity Continuity { get; set; } = null!;

    public int SeriesId { get; set; }

    public Series Series { get; set; } = null!;

    public string? Note { get; set; }

    public int SortOrder { get; set; }
}
