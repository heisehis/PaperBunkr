using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tracking;

public static class TrackerLinkResolver
{
    public static async Task<IReadOnlyList<ScoredMetadataMatch>> SearchAsync(
        ITrackerSearchProvider provider, PaperbunkrDbContext context, int seriesId, string query, CancellationToken cancellationToken)
    {
        var series = context.Series.Include(s => s.Titles).FirstOrDefault(s => s.Id == seriesId);
        if (series is null || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<ScoredMetadataMatch>();
        }

        var knownTitles = new[] { series.Name }.Concat(series.Titles.Select(t => t.Value)).ToList();
        var results = await provider.SearchAsync(query, cancellationToken).ConfigureAwait(false);

        return results
            .Select(r =>
            {
                double score = TitleMatchScorer.BestScore(knownTitles, r.Title);
                return new ScoredMetadataMatch(r, score, TitleMatchScorer.Tier(score));
            })
            .OrderByDescending(m => m.Confidence)
            .ToList();
    }

    public static void Link(PaperbunkrDbContext context, int seriesId, TrackingService service, string externalId)
    {
        if (!context.Series.Any(s => s.Id == seriesId))
        {
            return;
        }

        var existing = context.TrackingLinks.FirstOrDefault(t => t.SeriesId == seriesId && t.Service == service);
        if (existing is null)
        {
            context.TrackingLinks.Add(new TrackingLink
            {
                SeriesId = seriesId,
                Service = service,
                ExternalId = externalId,
            });
        }
        else
        {
            if (!string.Equals(existing.ExternalId, externalId, StringComparison.Ordinal))
            {
                var staleRetry = context.TrackerPushRetries.SingleOrDefault(x => x.TrackingLinkId == existing.Id);
                if (staleRetry is not null) context.TrackerPushRetries.Remove(staleRetry);
            }
            existing.ExternalId = externalId;
        }

        context.SaveChanges();
    }

    public static void Unlink(PaperbunkrDbContext context, int seriesId, TrackingService service)
    {
        var existing = context.TrackingLinks.FirstOrDefault(t => t.SeriesId == seriesId && t.Service == service);
        if (existing is not null)
        {
            context.TrackingLinks.Remove(existing);
            context.SaveChanges();
        }
    }
}
