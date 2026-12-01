using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ComicVine;

public sealed record PullListEntry(int IssueId, int SeriesId, string SeriesName, string IssueNumber, DateTime StoreDate, DateTime? CoverDate, string? ImageUrl, DateTime? FocDate = null);

public sealed record PullListSeriesInfo(int SeriesId, string Name, string? Publisher, int? YearBegan, int? ComicVineId, int? GcdId = null);

public interface IPullListSource
{
    ComicProvider Kind { get; }

    Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken);

    Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken);
}
