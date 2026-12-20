using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record VerseDbSyncReport(
    int ReadsSent,
    int CopiesAdded,
    int RatingsUpdated,
    int WishListAdded,
    int ReadsImported,
    int RatingsImported,
    int Rejected,
    bool RateLimited,
    bool Unauthorized,
    bool AlreadyRunning,
    bool SwitchedOff,
    IReadOnlyList<string> MissingScopes,
    string? PullListSummary = null)
{
    public bool Failed => Unauthorized;

    public string Summary
    {
        get
        {
            if (SwitchedOff) return "VerseDB sync is off. Turn it on under Preferences → Connections.";
            if (AlreadyRunning) return "A VerseDB sync is already running.";
            if (Unauthorized) return "VerseDB rejected the token. Reconnect under Preferences → Connections.";

            var parts = new List<string>();
            if (ReadsSent > 0) parts.Add($"{ReadsSent} read{(ReadsSent == 1 ? string.Empty : "s")} sent");
            if (CopiesAdded > 0) parts.Add($"{CopiesAdded} {(CopiesAdded == 1 ? "copy" : "copies")} added");
            if (RatingsUpdated > 0) parts.Add($"{RatingsUpdated} rating{(RatingsUpdated == 1 ? string.Empty : "s")} updated");
            if (WishListAdded > 0) parts.Add($"{WishListAdded} added to the wish list");
            if (ReadsImported > 0) parts.Add($"{ReadsImported} read{(ReadsImported == 1 ? string.Empty : "s")} imported");
            if (RatingsImported > 0) parts.Add($"{RatingsImported} rating{(RatingsImported == 1 ? string.Empty : "s")} imported");
            if (Rejected > 0) parts.Add($"{Rejected} not accepted by VerseDB");
            if (MissingScopes.Count > 0) parts.Add($"token needs {string.Join(", ", MissingScopes)}");
            if (RateLimited) parts.Add("paused for VerseDB's rate limit, continuing next run");
            if (!string.IsNullOrEmpty(PullListSummary)) parts.Add(PullListSummary.TrimEnd('.'));
            return parts.Count == 0 ? "VerseDB is already up to date." : string.Join("; ", parts) + ".";
        }
    }
}

public sealed class VerseDbAccountSync(Func<PaperbunkrDbContext> createContext, IVerseDbAccountApi api, Func<DateTime>? now = null, IVerseDbPullListApi? pullListApi = null)
{
    public const int WriteBudget = 120;

    public const int MinimumRemaining = 20;

    private const int MaxImportPages = 50;

    private static int _running;

    private readonly Func<DateTime> _now = now ?? (() => DateTime.UtcNow);

    private enum Outcome
    {
        Ok,
        Rejected,
        StopPhase,
        StopRun,
    }

    private sealed class State
    {
        public int Writes;
        public int ReadsSent;
        public int CopiesAdded;
        public int RatingsUpdated;
        public int WishListAdded;
        public int ReadsImported;
        public int RatingsImported;
        public int Rejected;
        public bool RateLimited;
        public bool Unauthorized;
        public bool StopRun;
        public string? PullListSummary;
        public List<string> MissingScopes { get; } = new();

        public VerseDbSyncReport ToReport(bool alreadyRunning = false, bool switchedOff = false) => new(
            ReadsSent, CopiesAdded, RatingsUpdated, WishListAdded, ReadsImported, RatingsImported, Rejected,
            RateLimited, Unauthorized, alreadyRunning, switchedOff, MissingScopes, PullListSummary);
    }

    public async Task<VerseDbSyncReport> RunAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            return new State().ToReport(alreadyRunning: true);
        }

        try
        {
            using var context = createContext();
            var settings = context.GetOrCreateAppSettings();
            if (!settings.VerseDbSyncEnabled) return new State().ToReport(switchedOff: true);

            var state = new State();
            if (settings.VerseDbSyncReading && !state.StopRun) await PushReadsAsync(context, state, cancellationToken).ConfigureAwait(false);
            if (settings.VerseDbSyncCollection && !state.StopRun) await PushCollectionAsync(context, state, cancellationToken).ConfigureAwait(false);
            if (settings.VerseDbSyncWishList && !state.StopRun) await PushWishListAsync(context, state, cancellationToken).ConfigureAwait(false);
            if (settings.VerseDbSyncPullList && pullListApi is not null && !state.StopRun)
            {
                var pull = await new VerseDbPullListSync(createContext, pullListApi).RunAsync(cancellationToken).ConfigureAwait(false);
                if (pull.Unauthorized) state.Unauthorized = true;
                if (pull.RateLimited) state.RateLimited = true;
                foreach (string scope in pull.MissingScopes.Where(scope => !state.MissingScopes.Contains(scope))) state.MissingScopes.Add(scope);
                state.PullListSummary = pull.Summary.StartsWith("Your VerseDB pull list is already", StringComparison.Ordinal) ? null : pull.Summary;
            }

            return state.ToReport();
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    public async Task<VerseDbSyncReport> ImportAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            return new State().ToReport(alreadyRunning: true);
        }

        try
        {
            using var context = createContext();
            var state = new State();
            await ImportReadsAsync(context, state, cancellationToken).ConfigureAwait(false);
            if (!state.StopRun) await ImportRatingsAsync(context, state, cancellationToken).ConfigureAwait(false);
            return state.ToReport();
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    public static float? HalfStars(float? rating)
    {
        if (rating is not { } value || value <= 0) return null;
        float rounded = MathF.Round(value * 2, MidpointRounding.AwayFromZero) / 2;
        return Math.Clamp(rounded, 0.5f, 5f);
    }

    public static Guid CopyKey(int localIssueId)
    {
        byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes($"paperbunkr-versedb-copy-{localIssueId}"));
        return new Guid(hash);
    }

    private Outcome Classify(VerseDbWriteResult result, State state, string scope, bool countsAsWrite)
    {
        if (countsAsWrite) state.Writes++;

        if (result.RateLimitRemaining is int remaining && remaining < MinimumRemaining && result.Succeeded)
        {
            state.RateLimited = true;
            state.StopRun = true;
        }

        if (state.Writes >= WriteBudget) state.StopRun = true;
        if (result.Succeeded) return state.StopRun ? Outcome.StopRun : Outcome.Ok;

        switch (result.Status)
        {
            case HttpStatusCode.Unauthorized:
                state.Unauthorized = true;
                state.StopRun = true;
                return Outcome.StopRun;
            case HttpStatusCode.Forbidden:
                if (!state.MissingScopes.Contains(scope)) state.MissingScopes.Add(scope);
                return Outcome.StopPhase;
            case HttpStatusCode.TooManyRequests:
                state.RateLimited = true;
                state.StopRun = true;
                return Outcome.StopRun;
            case HttpStatusCode.NotFound:
            case HttpStatusCode.Conflict:
            case HttpStatusCode.UnprocessableEntity:
            case HttpStatusCode.BadRequest:
                return Outcome.Rejected;
            default:
                return Outcome.StopPhase;
        }
    }

    private void AddLink(PaperbunkrDbContext context, AccountSyncKind kind, int localId, string remoteId, AccountSyncState syncState, float? pushedRating = null)
    {
        var existing = context.AccountSyncLinks.FirstOrDefault(l => l.Provider == ComicProvider.VerseDB && l.Kind == kind && l.LocalId == localId);
        if (existing is null)
        {
            context.AccountSyncLinks.Add(new AccountSyncLink
            {
                Provider = ComicProvider.VerseDB,
                Kind = kind,
                LocalId = localId,
                RemoteId = remoteId,
                State = syncState,
                PushedRating = pushedRating,
                SyncedAt = _now(),
            });
        }
        else
        {
            existing.RemoteId = remoteId;
            existing.State = syncState;
            existing.PushedRating = pushedRating;
            existing.SyncedAt = _now();
        }

        context.SaveChanges();
    }

    private static Dictionary<int, int> VerseDbIssueIds(PaperbunkrDbContext context, IReadOnlyCollection<int> localIds)
    {
        var map = new Dictionary<int, int>();
        foreach (var chunk in localIds.Chunk(500))
        {
            var rows = context.ComicMetadataExternalIds.AsNoTracking()
                .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.Provider == ComicProvider.VerseDB && chunk.Contains(e.EntityId))
                .Select(e => new { e.EntityId, e.ExternalId })
                .ToList();
            foreach (var row in rows)
            {
                if (int.TryParse(row.ExternalId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id) && id > 0)
                {
                    map[row.EntityId] = id;
                }
            }
        }

        return map;
    }

    private static IQueryable<Issue> EligibleIssues(PaperbunkrDbContext context) =>
        context.Issues.Where(i => !i.IsPlaceholder && !i.FileIsMissing && i.FilePath != null);

    private async Task PushReadsAsync(PaperbunkrDbContext context, State state, CancellationToken cancellationToken)
    {
        var linked = context.AccountSyncLinks.Where(l => l.Provider == ComicProvider.VerseDB && l.Kind == AccountSyncKind.ReadIssue)
            .Select(l => l.LocalId).ToHashSet();
        var candidates = EligibleIssues(context).Where(i => i.LastPageRead > 0).AsNoTracking().ToList()
            .Where(i => !linked.Contains(i.Id) && i.HasBeenRead()).ToList();
        if (candidates.Count == 0) return;

        var ids = candidates.Select(i => i.Id).ToList();
        var verseDbIds = VerseDbIssueIds(context, ids);
        var finished = new Dictionary<int, DateTime>();
        foreach (var chunk in ids.Chunk(500))
        {
            foreach (var row in context.ReadingEvents.AsNoTracking()
                         .Where(e => e.ItemType == ReadingItemType.Comic && e.Kind == ReadingEventKind.Finished && chunk.Contains(e.ItemId))
                         .GroupBy(e => e.ItemId).Select(g => new { Id = g.Key, At = g.Max(e => e.TimestampUtc) }).ToList())
            {
                finished[row.Id] = row.At;
            }
        }

        DateOnly today = DateOnly.FromDateTime(_now());
        foreach (var issue in candidates.Where(i => verseDbIds.ContainsKey(i.Id))
                     .OrderByDescending(i => finished.GetValueOrDefault(i.Id, DateTime.MinValue)))
        {
            if (state.StopRun) return;
            DateOnly? readAt = finished.TryGetValue(issue.Id, out var at) ? Min(DateOnly.FromDateTime(at), today) : null;
            var result = await api.MarkReadAsync(verseDbIds[issue.Id], readAt, null, cancellationToken).ConfigureAwait(false);
            var outcome = Classify(result, state, "write:read-status", countsAsWrite: true);
            if (outcome == Outcome.Rejected && readAt is not null && state.Writes < WriteBudget)
            {
                result = await api.MarkReadAsync(verseDbIds[issue.Id], null, null, cancellationToken).ConfigureAwait(false);
                outcome = Classify(result, state, "write:read-status", countsAsWrite: true);
            }

            if (result.Succeeded)
            {
                AddLink(context, AccountSyncKind.ReadIssue, issue.Id, verseDbIds[issue.Id].ToString(), AccountSyncState.Synced);
                state.ReadsSent++;
            }
            else if (outcome == Outcome.Rejected)
            {
                AddLink(context, AccountSyncKind.ReadIssue, issue.Id, verseDbIds[issue.Id].ToString(), AccountSyncState.Rejected);
                state.Rejected++;
            }

            if (outcome == Outcome.StopPhase) return;
        }
    }

    private async Task PushCollectionAsync(PaperbunkrDbContext context, State state, CancellationToken cancellationToken)
    {
        var copyLinks = context.AccountSyncLinks.Where(l => l.Provider == ComicProvider.VerseDB && l.Kind == AccountSyncKind.CollectionCopy).ToList();
        var linkedIds = copyLinks.Select(l => l.LocalId).ToHashSet();
        var issues = EligibleIssues(context).AsNoTracking().ToList();
        var verseDbIds = VerseDbIssueIds(context, issues.Select(i => i.Id).ToList());
        var unlinked = issues.Where(i => !linkedIds.Contains(i.Id) && verseDbIds.ContainsKey(i.Id)).ToList();

        if (unlinked.Count > 0)
        {
            var remote = await ListRemoteCopiesAsync(state, cancellationToken).ConfigureAwait(false);
            if (state.StopRun) return;

            foreach (var issue in unlinked.OrderByDescending(i => i.Id))
            {
                if (state.StopRun) return;
                int remoteIssueId = verseDbIds[issue.Id];
                float? rating = HalfStars(issue.Rating);
                if (remote.TryGetValue(remoteIssueId, out var existing))
                {
                    AddLink(context, AccountSyncKind.CollectionCopy, issue.Id, existing.CopyId.ToString(), AccountSyncState.Synced, rating);
                    continue;
                }

                var result = await api.AddCopyAsync(remoteIssueId, rating, null, CopyKey(issue.Id), cancellationToken).ConfigureAwait(false);
                var outcome = Classify(result, state, "write:collection", countsAsWrite: true);
                if (result.Succeeded)
                {
                    string copyId = result.Body?["data"]?["id"]?.ToString() is { Length: > 0 } id ? id : "0";
                    AddLink(context, AccountSyncKind.CollectionCopy, issue.Id, copyId, AccountSyncState.Synced, rating);
                    state.CopiesAdded++;
                }
                else if (outcome == Outcome.Rejected)
                {
                    AddLink(context, AccountSyncKind.CollectionCopy, issue.Id, "0", AccountSyncState.Rejected);
                    state.Rejected++;
                }

                if (outcome == Outcome.StopPhase) return;
            }
        }

        var byId = issues.ToDictionary(i => i.Id);
        foreach (var link in context.AccountSyncLinks.Where(l => l.Provider == ComicProvider.VerseDB
                     && l.Kind == AccountSyncKind.CollectionCopy && l.State == AccountSyncState.Synced && l.RemoteId != "0").ToList())
        {
            if (state.StopRun) return;
            if (!byId.TryGetValue(link.LocalId, out var issue) || !verseDbIds.TryGetValue(issue.Id, out int remoteIssueId)) continue;
            float? rating = HalfStars(issue.Rating);
            if (rating is null || rating == link.PushedRating || !long.TryParse(link.RemoteId, out long copyId)) continue;

            var result = await api.UpdateCopyRatingAsync(remoteIssueId, copyId, rating.Value, cancellationToken).ConfigureAwait(false);
            var outcome = Classify(result, state, "write:collection", countsAsWrite: true);
            if (result.Succeeded)
            {
                link.PushedRating = rating;
                link.SyncedAt = _now();
                context.SaveChanges();
                state.RatingsUpdated++;
            }
            else if (outcome == Outcome.Rejected)
            {
                state.Rejected++;
            }

            if (outcome == Outcome.StopPhase) return;
        }
    }

    private async Task<Dictionary<int, VerseDbCopyEntry>> ListRemoteCopiesAsync(State state, CancellationToken cancellationToken)
    {
        var map = new Dictionary<int, VerseDbCopyEntry>();
        for (int page = 1; page <= MaxImportPages; page++)
        {
            var result = await api.ListCollectionAsync(page, cancellationToken).ConfigureAwait(false);
            var outcome = Classify(result.Result, state, "read:user", countsAsWrite: false);
            if (!result.Result.Succeeded)
            {
                if (outcome != Outcome.Rejected) state.StopRun = true;
                break;
            }

            foreach (var item in result.Items)
            {
                map.TryAdd(item.IssueId, item);
            }

            if (!result.HasNext) break;
        }

        return map;
    }

    private async Task PushWishListAsync(PaperbunkrDbContext context, State state, CancellationToken cancellationToken)
    {
        var linked = context.AccountSyncLinks.Where(l => l.Provider == ComicProvider.VerseDB && l.Kind == AccountSyncKind.WishListIssue)
            .Select(l => l.LocalId).ToHashSet();
        var wanted = context.WantedIssues.AsNoTracking()
            .Where(w => w.Provider == ComicProvider.VerseDB && w.Status == WantedIssueStatus.Wanted).ToList()
            .Where(w => !linked.Contains(w.Id)).ToList();

        foreach (var item in wanted)
        {
            if (state.StopRun) return;
            int remoteIssueId = item.ExternalIssueId;
            if (remoteIssueId <= 0) continue;

            var result = await api.AddToWishListAsync(remoteIssueId, null, cancellationToken).ConfigureAwait(false);
            var outcome = Classify(result, state, "write:wishlist", countsAsWrite: true);
            if (result.Succeeded)
            {
                AddLink(context, AccountSyncKind.WishListIssue, item.Id, remoteIssueId.ToString(), AccountSyncState.Synced);
                state.WishListAdded++;
            }
            else if (outcome == Outcome.Rejected)
            {
                AddLink(context, AccountSyncKind.WishListIssue, item.Id, remoteIssueId.ToString(), AccountSyncState.Rejected);
                state.Rejected++;
            }

            if (outcome == Outcome.StopPhase) return;
        }
    }

    private async Task ImportReadsAsync(PaperbunkrDbContext context, State state, CancellationToken cancellationToken)
    {
        var localByRemote = LocalByRemoteIssue(context);
        for (int page = 1; page <= MaxImportPages; page++)
        {
            var result = await api.ListReadStatusAsync(page, cancellationToken).ConfigureAwait(false);
            Classify(result.Result, state, "read:user", countsAsWrite: false);
            if (!result.Result.Succeeded)
            {
                state.StopRun = true;
                return;
            }

            foreach (var entry in result.Items)
            {
                if (!localByRemote.TryGetValue(entry.IssueId, out int localId)) continue;
                var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == localId);
                if (issue is null) continue;

                bool hadLink = context.AccountSyncLinks.Any(l => l.Provider == ComicProvider.VerseDB
                    && l.Kind == AccountSyncKind.ReadIssue && l.LocalId == issue.Id);
                if (!issue.HasBeenRead())
                {
                    IssueReadStateResolver.MarkAsRead(issue);
                    if (issue.HasBeenRead())
                    {
                        if (entry.ReadAt is { } at)
                        {
                            context.ReadingEvents.Add(new ReadingEvent
                            {
                                ItemType = ReadingItemType.Comic,
                                ItemId = issue.Id,
                                Kind = ReadingEventKind.Finished,
                                TimestampUtc = at,
                                SeriesId = issue.SeriesId,
                                Publisher = issue.Publisher,
                                SeriesTitle = issue.Series?.Name,
                            });
                        }

                        state.ReadsImported++;
                    }
                }

                context.SaveChanges();
                if (!hadLink && issue.HasBeenRead())
                {
                    AddLink(context, AccountSyncKind.ReadIssue, issue.Id, entry.IssueId.ToString(), AccountSyncState.Synced);
                }
            }

            if (!result.HasNext) break;
        }
    }

    private async Task ImportRatingsAsync(PaperbunkrDbContext context, State state, CancellationToken cancellationToken)
    {
        var localByRemote = LocalByRemoteIssue(context);
        for (int page = 1; page <= MaxImportPages; page++)
        {
            var result = await api.ListCollectionAsync(page, cancellationToken).ConfigureAwait(false);
            Classify(result.Result, state, "read:user", countsAsWrite: false);
            if (!result.Result.Succeeded)
            {
                state.StopRun = true;
                return;
            }

            foreach (var copy in result.Items)
            {
                if (!localByRemote.TryGetValue(copy.IssueId, out int localId)) continue;
                var issue = context.Issues.FirstOrDefault(i => i.Id == localId);
                if (issue is null) continue;

                if (issue.Rating is null && copy.PersonalRating is > 0)
                {
                    issue.Rating = copy.PersonalRating;
                    state.RatingsImported++;
                }

                bool hasLink = context.AccountSyncLinks.Any(l => l.Provider == ComicProvider.VerseDB
                    && l.Kind == AccountSyncKind.CollectionCopy && l.LocalId == issue.Id);
                context.SaveChanges();
                if (!hasLink)
                {
                    AddLink(context, AccountSyncKind.CollectionCopy, issue.Id, copy.CopyId.ToString(), AccountSyncState.Synced, HalfStars(issue.Rating));
                }
            }

            if (!result.HasNext) break;
        }
    }

    private static Dictionary<int, int> LocalByRemoteIssue(PaperbunkrDbContext context)
    {
        var map = new Dictionary<int, int>();
        foreach (var row in context.ComicMetadataExternalIds.AsNoTracking()
                     .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.Provider == ComicProvider.VerseDB)
                     .Select(e => new { e.EntityId, e.ExternalId }).ToList())
        {
            if (int.TryParse(row.ExternalId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int remote) && remote > 0)
            {
                map.TryAdd(remote, row.EntityId);
            }
        }

        return map;
    }

    private static DateOnly Min(DateOnly a, DateOnly b) => a <= b ? a : b;
}
