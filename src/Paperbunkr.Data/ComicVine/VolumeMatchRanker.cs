using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.Data.ComicVine;

public sealed record LocalSeriesHints(string Name, int? Year = null, int? HighestIssueNumber = null, string? Publisher = null);

public sealed record RankedVolume(ComicVineVolume Volume, double Score);

public static class VolumeMatchRanker
{
    public const double PublisherAgreementBonus = 8;

    public static IReadOnlyList<RankedVolume> Rank(IEnumerable<ComicVineVolume> volumes, LocalSeriesHints hints, int currentYear)
    {
        return volumes
            .Select(v => new RankedVolume(v, Score(v, hints, currentYear)))
            .OrderByDescending(r => r.Score)
            .ThenByDescending(r => r.Volume.CountOfIssues)
            .ThenBy(r => r.Volume.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static double Score(ComicVineVolume volume, LocalSeriesHints hints, int currentYear)
    {
        var candidate = new ComicVineVolumeSearchResult(
            volume.Id, volume.Name, volume.StartYear?.ToString(System.Globalization.CultureInfo.InvariantCulture), volume.Publisher, volume.CountOfIssues, volume.ImageUrl);

        double score = MatchScoreCalculator.Compute(
            hints.Name, bookFormat: null,
            hints.HighestIssueNumber?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            hints.Year, candidate, wasPreviouslyChosenForSimilarBook: false, currentYear);

        if (!string.IsNullOrWhiteSpace(hints.Publisher) && !string.IsNullOrWhiteSpace(volume.Publisher)
            && string.Equals(hints.Publisher.Trim(), volume.Publisher.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            score += PublisherAgreementBonus;
        }

        return score;
    }
}

public interface IComicVineVolumeSearch
{
    Task<IReadOnlyList<ComicVineVolume>> SearchVolumesAsync(string query, int maxResults, CancellationToken cancellationToken);
}

public interface IIssueFirstSeriesSearch
{
    Task<IReadOnlyList<ComicVineVolume>> FindSeriesByIssueAsync(string seriesName, string issueNumber, int? year, CancellationToken cancellationToken);
}

public static class VolumeSearchService
{
    public const int MaxVolumesConsidered = 300;

    public static async Task<IReadOnlyList<RankedVolume>> SearchAndRankAsync(
        IComicVineClient client, string query, LocalSeriesHints hints, CancellationToken cancellationToken, int? currentYear = null)
    {
        var volumes = client is IComicVineVolumeSearch paged
            ? await paged.SearchVolumesAsync(query, MaxVolumesConsidered, cancellationToken).ConfigureAwait(false)
            : await client.SearchVolumesAsync(query, cancellationToken).ConfigureAwait(false);

        return VolumeMatchRanker.Rank(volumes, hints, currentYear ?? DateTime.UtcNow.Year);
    }
}
