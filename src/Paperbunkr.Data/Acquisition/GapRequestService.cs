using System.Globalization;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed record GapRequestPlan(int SeriesId, string SeriesName, ComicProvider? Provider, int? VolumeId, int? WatchedSeriesId,
    IReadOnlyList<string> ToAdd, int AlreadyWanted)
{
    public bool CanMatch => Provider is not null && VolumeId is not null;

    public RequestPreviewGroup ToPreviewGroup() => CanMatch
        ? new RequestPreviewGroup(SeriesName, ToAdd, AlreadyWanted, 0)
        : new RequestPreviewGroup(SeriesName, ToAdd, AlreadyWanted, 0, GapRequestService.CantMatchText);
}

public sealed record GapRequestResult(int Requested, int NotInCatalog);

public static class GapRequestService
{
    public const string CantMatchText = "not linked to Metron or ComicVine yet; track the series first";

    public static GapRequestPlan Plan(PaperbunkrDbContext context, int seriesId, string seriesName, IReadOnlyList<int> missingNumbers)
    {
        var numbers = missingNumbers.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList();
        var watched = context.WatchedSeries.FirstOrDefault(w => w.SeriesId == seriesId);
        ComicProvider? provider = watched?.Provider;
        int? volumeId = watched?.ExternalVolumeId;
        if (watched is null)
        {
            foreach (var candidate in new[] { ComicProvider.Metron, ComicProvider.ComicVine })
            {
                string? external = context.ComicMetadataExternalIds
                    .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == seriesId && e.Provider == candidate)
                    .Select(e => e.ExternalId).FirstOrDefault();
                if (int.TryParse(external, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id > 0 && ComicProviderFactory.IsAvailable(context, candidate))
                {
                    provider = candidate;
                    volumeId = id;
                    break;
                }
            }
        }

        var wanted = watched is null
            ? new List<string>()
            : context.WantedIssues.Where(w => w.WatchedSeriesId == watched.Id && w.Status != WantedIssueStatus.Ignored)
                .Select(w => w.IssueNumber).ToList();
        var toAdd = numbers.Where(n => !wanted.Any(w => IssueNumbers.Equal(w, n))).ToList();
        return new GapRequestPlan(seriesId, seriesName, provider, volumeId, watched?.Id, toAdd, numbers.Count - toAdd.Count);
    }

    public static async Task<GapRequestResult> RequestAsync(PaperbunkrDbContext context, GapRequestPlan plan, Func<ComicProvider, IComicVineClient?> createClient,
        CancellationToken cancellationToken)
    {
        if (!plan.CanMatch || plan.ToAdd.Count == 0 || createClient(plan.Provider!.Value) is not { } client)
        {
            return new GapRequestResult(0, 0);
        }

        var watched = plan.WatchedSeriesId is int id ? context.WatchedSeries.FirstOrDefault(w => w.Id == id) : null;
        watched ??= WantedService.TrackVolume(context, new ComicVineVolume(plan.VolumeId!.Value, plan.SeriesName, null, null, 0, null), plan.SeriesId,
            watchFutureReleases: false, plan.Provider!.Value);

        var issues = await client.GetVolumeIssuesAsync(watched.ExternalVolumeId, cancellationToken).ConfigureAwait(false);
        WantedService.RefreshCatalog(context, watched, issues);

        int requested = 0, missing = 0;
        var catalog = context.CatalogIssues.Where(c => c.WatchedSeriesId == watched.Id).ToList();
        foreach (var number in plan.ToAdd)
        {
            if (catalog.FirstOrDefault(c => IssueNumbers.Equal(c.IssueNumber, number)) is { } issue)
            {
                WantedService.Request(context, watched, issue);
                requested++;
            }
            else
            {
                missing++;
            }
        }

        return new GapRequestResult(requested, missing);
    }
}
