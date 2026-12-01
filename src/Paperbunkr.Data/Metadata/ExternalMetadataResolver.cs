using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ExternalMetadataResolver
{
    public static IReadOnlyList<ExternalMediaId> GetExternalIds(PaperbunkrDbContext context, int seriesId) =>
        context.ExternalMediaIds.Where(e => e.SeriesId == seriesId).ToList();

    public static IReadOnlyList<ExternalRating> GetRatings(PaperbunkrDbContext context, int seriesId) =>
        context.ExternalRatings.Where(r => r.SeriesId == seriesId).ToList();

    public static ExternalMetadataSnapshot? GetLatestSnapshot(PaperbunkrDbContext context, int seriesId, ExternalMetadataProvider provider) =>
        context.ExternalMetadataSnapshots
            .Where(s => s.SeriesId == seriesId && s.Provider == provider)
            .OrderByDescending(s => s.RetrievedAt)
            .FirstOrDefault();
}
