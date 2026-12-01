namespace Paperbunkr.Data.Entities;

public class SeriesRelationDismissal
{
    public int Id { get; set; }

    public int LowerSeriesId { get; set; }

    public Series? LowerSeries { get; set; }

    public int HigherSeriesId { get; set; }

    public Series? HigherSeries { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
