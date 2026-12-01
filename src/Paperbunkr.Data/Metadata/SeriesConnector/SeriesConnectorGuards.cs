using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.SeriesConnector;

public static class SeriesConnectorGuards
{
    public static (int Low, int High) Pair(int a, int b) => a < b ? (a, b) : (b, a);

    public static bool IsBlocked(SeriesConnectorSnapshot snapshot, int a, int b)
    {
        if (a == b)
        {
            return true;
        }

        var pair = Pair(a, b);
        return snapshot.UserPairs.Contains(pair) || snapshot.DismissedPairs.Contains(pair);
    }

    public static bool SamePublisher(ConnectorSeries a, ConnectorSeries b) =>
        a.PublisherKey is null || b.PublisherKey is null || string.Equals(a.PublisherKey, b.PublisherKey, StringComparison.Ordinal);

    public static bool SameContentFamily(ConnectorSeries a, ConnectorSeries b) => IsMangaFamily(a.ContentType) == IsMangaFamily(b.ContentType);

    private static bool IsMangaFamily(ContentType type) => type is ContentType.Manga or ContentType.Manhua or ContentType.Manhwa;

    public static int OverlapYears(ConnectorSeries a, ConnectorSeries b)
    {
        if (a.StartYear is not int aStart || b.StartYear is not int bStart)
        {
            return 0;
        }

        int aEnd = a.EndYear ?? aStart, bEnd = b.EndYear ?? bStart;
        return Math.Max(0, Math.Min(aEnd, bEnd) - Math.Max(aStart, bStart) + 1);
    }
}
