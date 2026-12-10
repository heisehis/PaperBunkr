namespace Paperbunkr.Data.Entities;

public class WatchedSeries
{
    public int Id { get; set; }

    public int ExternalVolumeId { get; set; }

    public ComicProvider Provider { get; set; } = ComicProvider.ComicVine;

    public string Name { get; set; } = string.Empty;

    public string? Publisher { get; set; }

    public int? StartYear { get; set; }

    public string? CoverImageUrl { get; set; }

    public int? SeriesId { get; set; }

    public Series? Series { get; set; }

    public bool WatchFutureReleases { get; set; }

    public bool IsPaused { get; set; }

    public WatchedSeriesPauseReason PausedReason { get; set; }

    public string? StopAfterIssue { get; set; }

    public bool PauseWhenEnded { get; set; } = true;

    public DateTime AddedAt { get; set; }

    public DateTime? LastRefreshedAt { get; set; }

    public DateTime? LastCatalogFetchAt { get; set; }

    public List<CatalogIssue> Catalog { get; set; } = new();

    public List<WantedIssue> WantedIssues { get; set; } = new();
}
