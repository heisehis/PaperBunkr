namespace Paperbunkr.Data.Entities;

public class SeriesConflict
{
    public int Id { get; set; }

    public int? ExistingSeriesId { get; set; }

    public Series? ExistingSeries { get; set; }

    public int? SeriesAId { get; set; }

    public Series? SeriesA { get; set; }

    public int? SeriesBId { get; set; }

    public Series? SeriesB { get; set; }

    public string IncomingName { get; set; } = string.Empty;

    public string MatchedName { get; set; } = string.Empty;

    public double Similarity { get; set; }

    public SeriesConflictStatus Status { get; set; } = SeriesConflictStatus.Pending;

    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
}
