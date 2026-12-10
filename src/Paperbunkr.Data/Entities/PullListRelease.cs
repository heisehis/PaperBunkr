namespace Paperbunkr.Data.Entities;

public class PullListRelease
{
    public int Id { get; set; }

    public ComicProvider Provider { get; set; } = ComicProvider.Metron;

    public int ExternalIssueId { get; set; }

    public int SeriesId { get; set; }

    public string SeriesName { get; set; } = string.Empty;

    public string IssueNumber { get; set; } = string.Empty;

    public DateTime StoreDate { get; set; }

    public DateTime? CoverDate { get; set; }

    public DateTime? FocDate { get; set; }

    public string? CoverImageUrl { get; set; }

    public DateTime FetchedAt { get; set; }

    public bool IsHidden { get; set; }

    public decimal? Price { get; set; }

    public string? PriceCurrency { get; set; }

    public DateTime? PriceFetchedAt { get; set; }
}

public class ReleaseSeriesInfo
{
    public ComicProvider Provider { get; set; } = ComicProvider.Metron;

    public int SeriesId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Publisher { get; set; }

    public int? YearBegan { get; set; }

    public int? ComicVineId { get; set; }

    public string? SeriesType { get; set; }

    public string? Status { get; set; }

    public DateTime FetchedAt { get; set; }
}
