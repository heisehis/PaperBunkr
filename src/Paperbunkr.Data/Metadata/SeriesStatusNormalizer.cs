using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class SeriesStatusNormalizer
{
    public static SeriesStatus Normalize(string? rawStatus)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            return SeriesStatus.Unknown;
        }

        return rawStatus.Trim().ToUpperInvariant() switch
        {
            "FINISHED" or "COMPLETED" => SeriesStatus.Completed,
            "RELEASING" or "ONGOING" => SeriesStatus.Ongoing,
            "CANCELLED" or "CANCELED" => SeriesStatus.Cancelled,
            "HIATUS" => SeriesStatus.Hiatus,
            _ => SeriesStatus.Unknown,
        };
    }
}
