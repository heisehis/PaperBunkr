using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine;

namespace Paperbunkr.Data.Metadata.SeriesConnector;

public interface IMetronSeriesLinks
{
    Task<IReadOnlyList<ComicVineIdName>> GetAssociatedSeriesAsync(int metronSeriesId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ComicSeriesHit>> FindSeriesByComicVineIdAsync(int comicVineSeriesId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ComicSeriesHit>> FindSeriesByGcdIdAsync(int gcdSeriesId, CancellationToken cancellationToken);

    Task<PullListSeriesInfo?> GetSeriesInfoAsync(int metronSeriesId, CancellationToken cancellationToken);
}
