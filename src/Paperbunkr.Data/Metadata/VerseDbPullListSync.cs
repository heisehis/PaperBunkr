using System.Net;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record VerseDbPullListReport(
    int AddedRemotely,
    int RemovedRemotely,
    int FollowedLocally,
    int UnfollowedLocally,
    bool RateLimited,
    bool Unauthorized,
    bool SwitchedOff,
    IReadOnlyList<string> MissingScopes,
    IReadOnlyList<string> UnfollowedNames)
{
    public string Summary
    {
        get
        {
            if (SwitchedOff) return "VerseDB pull list sync is off.";
            if (Unauthorized) return "VerseDB rejected the token. Reconnect under Preferences → Connections.";
            var parts = new List<string>();
            if (AddedRemotely > 0) parts.Add($"{AddedRemotely} series added to your VerseDB pull list");
            if (RemovedRemotely > 0) parts.Add($"{RemovedRemotely} removed from it");
            if (FollowedLocally > 0) parts.Add($"{FollowedLocally} followed here from VerseDB");
            if (UnfollowedLocally > 0) parts.Add($"{UnfollowedLocally} unfollowed here because you removed them on VerseDB");
            if (MissingScopes.Count > 0) parts.Add($"token needs {string.Join(", ", MissingScopes)}");
            if (RateLimited) parts.Add("paused for VerseDB's rate limit");
            return parts.Count == 0 ? "Your VerseDB pull list is already in step." : string.Join("; ", parts) + ".";
        }
    }
}

public sealed class VerseDbPullListSync(Func<PaperbunkrDbContext> createContext, IVerseDbPullListApi api)
{
    private const int MaxPages = 20;

    public const int WriteBudget = 60;

    public async Task<VerseDbPullListReport> RunAsync(CancellationToken cancellationToken)
    {
        using var context = createContext();
        var settings = context.GetOrCreateAppSettings();
        if (!settings.VerseDbSyncEnabled || !settings.VerseDbSyncPullList)
        {
            return new VerseDbPullListReport(0, 0, 0, 0, false, false, true, Array.Empty<string>(), Array.Empty<string>());
        }

        var missing = new List<string>();
        var unfollowedNames = new List<string>();
        int added = 0, removed = 0, followed = 0, unfollowed = 0, writes = 0;
        bool rateLimited = false, unauthorized = false;

        var remote = new Dictionary<int, VerseDbPullEntry>();
        for (int page = 1; page <= MaxPages; page++)
        {
            var result = await api.ListPullListAsync(page, cancellationToken).ConfigureAwait(false);
            if (!result.Result.Succeeded)
            {
                if (result.Result.Status == HttpStatusCode.Unauthorized) unauthorized = true;
                else if (result.Result.Status == HttpStatusCode.TooManyRequests) rateLimited = true;
                else if (result.Result.Status == HttpStatusCode.Forbidden) missing.Add("read:user");
                return new VerseDbPullListReport(0, 0, 0, 0, rateLimited, unauthorized, false, missing, unfollowedNames);
            }

            foreach (var entry in result.Items.Where(e => !string.Equals(e.Status, "canceled", StringComparison.OrdinalIgnoreCase)))
            {
                remote[entry.SeriesId] = entry;
            }

            if (!result.HasNext) break;
        }

        var links = context.AccountSyncLinks
            .Where(l => l.Provider == ComicProvider.VerseDB && l.Kind == AccountSyncKind.PullListSeries).ToList();
        var watched = context.WatchedSeries.Where(w => w.Provider == ComicProvider.VerseDB).ToList();

        foreach (var series in watched)
        {
            if (writes >= WriteBudget || rateLimited || unauthorized) break;
            var link = links.FirstOrDefault(l => l.LocalId == series.Id);
            bool onRemote = remote.ContainsKey(series.ExternalVolumeId);

            if (series.WatchFutureReleases && link is null)
            {
                if (onRemote)
                {
                    SaveLink(context, series, null);
                    continue;
                }

                var result = await api.AddToPullListAsync(series.ExternalVolumeId, cancellationToken).ConfigureAwait(false);
                writes++;
                if (result.Succeeded)
                {
                    SaveLink(context, series, null);
                    added++;
                }
                else if (!Handle(result, "write:pull-list", missing, ref rateLimited, ref unauthorized))
                {
                    break;
                }
            }
            else if (!series.WatchFutureReleases && link is not null)
            {
                var result = await api.RemoveFromPullListAsync(series.ExternalVolumeId, cancellationToken).ConfigureAwait(false);
                writes++;
                if (result.Succeeded)
                {
                    context.AccountSyncLinks.Remove(link);
                    context.SaveChanges();
                    removed++;
                }
                else if (!Handle(result, "write:pull-list", missing, ref rateLimited, ref unauthorized))
                {
                    break;
                }
            }
            else if (series.WatchFutureReleases && link is not null && !onRemote)
            {
                series.WatchFutureReleases = false;
                context.AccountSyncLinks.Remove(link);
                context.SaveChanges();
                unfollowed++;
                unfollowedNames.Add(series.Name);
            }
        }

        if (!rateLimited && !unauthorized)
        {
            var knownIds = context.WatchedSeries.Where(w => w.Provider == ComicProvider.VerseDB).Select(w => w.ExternalVolumeId).ToHashSet();
            foreach (var entry in remote.Values.Where(e => !knownIds.Contains(e.SeriesId)))
            {
                var volume = new ComicVineVolume(entry.SeriesId, entry.Name, entry.Publisher, entry.StartYear, 0, entry.ImageUrl);
                int? localSeriesId = LocalSeriesFor(context, entry.SeriesId);
                var created = WantedService.TrackVolume(context, volume, localSeriesId, watchFutureReleases: true, ComicProvider.VerseDB);
                SaveLink(context, created, null);
                followed++;
            }
        }

        return new VerseDbPullListReport(added, removed, followed, unfollowed, rateLimited, unauthorized, false, missing, unfollowedNames);
    }

    private static bool Handle(VerseDbWriteResult result, string scope, List<string> missing, ref bool rateLimited, ref bool unauthorized)
    {
        switch (result.Status)
        {
            case HttpStatusCode.Unauthorized:
                unauthorized = true;
                return false;
            case HttpStatusCode.TooManyRequests:
                rateLimited = true;
                return false;
            case HttpStatusCode.Forbidden:
                if (!missing.Contains(scope)) missing.Add(scope);
                return false;
            case HttpStatusCode.NotFound:
            case HttpStatusCode.UnprocessableEntity:
                return true;
            default:
                return false;
        }
    }

    private static void SaveLink(PaperbunkrDbContext context, WatchedSeries series, float? rating)
    {
        context.AccountSyncLinks.Add(new AccountSyncLink
        {
            Provider = ComicProvider.VerseDB,
            Kind = AccountSyncKind.PullListSeries,
            LocalId = series.Id,
            RemoteId = series.ExternalVolumeId.ToString(),
            State = AccountSyncState.Synced,
            PushedRating = rating,
            SyncedAt = DateTime.UtcNow,
        });
        context.SaveChanges();
    }

    private static int? LocalSeriesFor(PaperbunkrDbContext context, int verseDbSeriesId)
    {
        string text = verseDbSeriesId.ToString();
        return context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.Provider == ComicProvider.VerseDB && e.ExternalId == text)
            .Select(e => (int?)e.EntityId)
            .FirstOrDefault();
    }
}
