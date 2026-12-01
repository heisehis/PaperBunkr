using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;

namespace Paperbunkr.App.Services;

public record LibraryHealthVerifyResult(int Checked, int MissingNow, int ConfirmedMissingCount, int ContentEmptyNow);

public class LibraryHealthService
{
    public int ConfirmedMissingThreshold { get; set; } = 2;

    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly LibraryEvents _events;

    public LibraryHealthService(Func<PaperbunkrDbContext>? contextFactory = null, LibraryEvents? events = null)
    {
        _contextFactory = contextFactory ?? PaperbunkrDb.CreateContext;
        _events = events ?? LibraryEvents.Default;
    }

    public async Task<LibraryHealthVerifyResult> VerifyAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(() => Verify(progress, ct, issueIds: null, presenceSnapshot: null), ct);
    }

    public async Task<LibraryHealthVerifyResult> VerifyMissingAsync(
        LibraryScanPresenceSnapshot presenceSnapshot,
        IProgress<(int Done, int Total)> progress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(presenceSnapshot);
        return await Task.Run(() => Verify(progress, ct, issueIds: null, presenceSnapshot), ct);
    }

    public async Task<LibraryHealthVerifyResult> VerifyAsync(IReadOnlyCollection<int> issueIds, IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(() => Verify(progress, ct, issueIds, presenceSnapshot: null), ct);
    }

    internal int PageSize { get; set; } = SweepPaging.DefaultPageSize;

    private static IQueryable<Issue> Candidates(PaperbunkrDbContext context, IReadOnlyCollection<int>? issueIds)
    {
        var query = context.Issues.Where(i => !i.IsPlaceholder && i.FilePath != null);
        return issueIds is null ? query : query.Where(i => issueIds.Contains(i.Id));
    }

    private LibraryHealthVerifyResult Verify(
        IProgress<(int Done, int Total)> progress,
        CancellationToken ct,
        IReadOnlyCollection<int>? issueIds,
        LibraryScanPresenceSnapshot? presenceSnapshot)
    {
        int total;
        using (var counting = _contextFactory())
        {
            total = Candidates(counting, issueIds).Count();
        }

        int done = 0;
        progress.Report((0, total));

        int missingNow = 0;
        int confirmedMissing = 0;
        int contentEmptyNow = 0;
        int lastId = 0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var newlyConfirmed = new List<MissingFileConfirmedEvent>();
            int pageCount;
            using (var context = _contextFactory())
            {
                int cursor = lastId;
                var issues = Candidates(context, issueIds).Where(i => i.Id > cursor).OrderBy(i => i.Id).Take(PageSize).ToList();
                pageCount = issues.Count;
                if (pageCount == 0)
                {
                    break;
                }

                foreach (var issue in issues)
                {
                    ct.ThrowIfCancellationRequested();
                    VerifyOne(issue, newlyConfirmed, ref missingNow, ref confirmedMissing, ref contentEmptyNow, presenceSnapshot);
                    progress.Report((++done, total));
                }

                lastId = issues[^1].Id;
                context.SaveChanges();
            }

            foreach (var confirmed in newlyConfirmed)
            {
                _events.Raise(confirmed);
            }

            if (pageCount < PageSize)
            {
                break;
            }

            SweepPaging.PauseBetweenPages(ct);
        }

        if (issueIds is null && presenceSnapshot is null)
        {
            using var context = _contextFactory();
            foreach (var series in context.Series.Where(s => s.EmptyRowAcknowledged && s.Issues.Any()))
            {
                series.EmptyRowAcknowledged = false;
            }

            context.SaveChanges();
        }

        return new LibraryHealthVerifyResult(done, missingNow, confirmedMissing, contentEmptyNow);
    }

    private void VerifyOne(
        Issue issue,
        List<MissingFileConfirmedEvent> newlyConfirmed,
        ref int missingNow,
        ref int confirmedMissing,
        ref int contentEmptyNow,
        LibraryScanPresenceSnapshot? presenceSnapshot)
    {
        int previousCount = issue.MissingVerificationCount;
        bool exists = presenceSnapshot is not null && presenceSnapshot.TryGetExists(issue.FilePath, out bool snapshotExists)
            ? snapshotExists
            : File.Exists(issue.FilePath);
        issue.FileIsMissing = !exists;
        issue.MissingVerificationCount = exists ? 0 : issue.MissingVerificationCount + 1;

        if (exists)
        {
            issue.MissingAcknowledged = false;
        }

        if (!exists)
        {
            missingNow++;
            if (issue.MissingVerificationCount >= ConfirmedMissingThreshold && !issue.MissingAcknowledged)
            {
                confirmedMissing++;

                if (previousCount < ConfirmedMissingThreshold)
                {
                    newlyConfirmed.Add(new MissingFileConfirmedEvent(
                        ReadingItemType.Comic,
                        issue.Id,
                        issue.FilePath!,
                        issue.Title ?? Path.GetFileNameWithoutExtension(issue.FilePath!)));
                }
            }

            issue.IsContentEmpty = false;
        }
        else if (presenceSnapshot is null)
        {
            var provider = PageDecodeCore.TryOpenProvider(issue.FilePath!);
            provider?.Dispose();
            issue.IsContentEmpty = provider is null;
            if (issue.IsContentEmpty)
            {
                contentEmptyNow++;
            }
            else
            {
                issue.EmptyRowAcknowledged = false;
            }
        }

    }

    public static bool IsPathRootReachable(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        try
        {
            string? root = Path.GetPathRoot(path);
            return !string.IsNullOrEmpty(root) && Directory.Exists(root);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
