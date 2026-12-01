namespace Paperbunkr.Data.Entities;

public class CatalogIssue
{
    public int Id { get; set; }

    public int WatchedSeriesId { get; set; }

    public WatchedSeries? WatchedSeries { get; set; }

    public int ExternalIssueId { get; set; }

    public ComicProvider Provider { get; set; } = ComicProvider.ComicVine;

    public string IssueNumber { get; set; } = string.Empty;

    public string? Name { get; set; }

    public DateTime? StoreDate { get; set; }

    public DateTime? CoverDate { get; set; }

    public string? CoverImageUrl { get; set; }
}
