using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed class EntityImageSweep
{
    public const int DefaultBatchSize = 100;

    public const int FailuresInARowBeforeStopping = 20;

    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly EntityProfileCompletion _completion;
    private readonly string? _retryListPath;
    private readonly Func<DateTime> _utcNow;

    public EntityImageSweep(Func<PaperbunkrDbContext>? contextFactory = null, EntityProfileCompletion? completion = null,
        string? retryListPath = null, Func<DateTime>? utcNow = null)
    {
        _contextFactory = contextFactory ?? (() => PaperbunkrDb.CreateContext());
        _completion = completion ?? new EntityProfileCompletion(_contextFactory);
        _retryListPath = retryListPath;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public sealed record SweepResult(int Checked, int Failed, int Remaining, bool StoppedOnFailure)
    {
        public string Describe()
        {
            if (StoppedOnFailure)
            {
                return $"Checked {Checked}; stopped after {FailuresInARowBeforeStopping} provider errors in a row, the rest wait for the next run";
            }

            if (Failed > 0)
            {
                return $"Checked {Checked} for images; {Failed} failed and will be tried again after a day";
            }

            return Checked == 0 ? "No new characters, teams or creators to look up" : $"Checked {Checked} for images";
        }
    }

    public static bool HasCandidates()
    {
        using var context = PaperbunkrDb.CreateContext();
        return Candidates(context, 1, EntityImageRetryList.Load(EntityImageRetryList.DefaultPath), DateTime.UtcNow).Count > 0;
    }

    public static IReadOnlyList<(ComicMetadataEntityKind Kind, int Id)> Candidates(PaperbunkrDbContext context, int take,
        EntityImageRetryList? failures = null, DateTime utcNow = default)
    {
        var withIds = context.ComicMetadataExternalIds
            .Where(e => e.Provider == ComicProvider.Metron || e.Provider == ComicProvider.ComicVine)
            .Select(e => new { e.EntityKind, e.EntityId })
            .Distinct()
            .ToList()
            .ToLookup(e => e.EntityKind, e => e.EntityId);

        var list = new List<(ComicMetadataEntityKind Kind, int Id, int Count)>();
        var characterIds = withIds[ComicMetadataEntityKind.Character].ToList();
        list.AddRange(context.Characters
            .Where(c => characterIds.Contains(c.Id) && c.ImageCheckedAt == null)
            .Select(c => new { c.Id, Count = c.Appearances.Count })
            .ToList().Select(c => (ComicMetadataEntityKind.Character, c.Id, c.Count)));
        var teamIds = withIds[ComicMetadataEntityKind.Team].ToList();
        list.AddRange(context.Teams
            .Where(t => teamIds.Contains(t.Id) && t.ImageCheckedAt == null)
            .Select(t => new { t.Id, Count = t.Appearances.Count })
            .ToList().Select(t => (ComicMetadataEntityKind.Team, t.Id, t.Count)));
        var creatorIds = withIds[ComicMetadataEntityKind.Creator].ToList();
        var mangaLinkedSeries = context.ExternalMediaIds
            .Where(e => e.Provider == ExternalMetadataProvider.AniList || e.Provider == ExternalMetadataProvider.MangaDex)
            .Select(e => e.SeriesId);
        list.AddRange(context.Creators
            .Where(c => (creatorIds.Contains(c.Id) || c.Credits.Any(cr => mangaLinkedSeries.Contains(cr.Issue!.SeriesId))) && c.ImageCheckedAt == null)
            .Select(c => new { c.Id, Count = c.Credits.Select(cr => cr.IssueId).Distinct().Count() })
            .ToList().Select(c => (ComicMetadataEntityKind.Creator, c.Id, c.Count)));
        var locationIds = withIds[ComicMetadataEntityKind.Location].ToList();
        list.AddRange(context.Locations
            .Where(l => locationIds.Contains(l.Id) && l.ImageCheckedAt == null)
            .Select(l => new { l.Id, Count = l.Appearances.Count })
            .ToList().Select(l => (ComicMetadataEntityKind.Location, l.Id, l.Count)));

        return list.Where(e => failures?.IsResting(e.Kind, e.Id, utcNow) != true)
            .OrderBy(e => failures?.HasFailed(e.Kind, e.Id) == true)
            .ThenByDescending(e => e.Count).ThenBy(e => e.Kind).ThenBy(e => e.Id)
            .Take(take).Select(e => (e.Kind, e.Id)).ToList();
    }

    public async Task<SweepResult> RunAsync(IProgress<string>? progress, CancellationToken cancellationToken, int batchSize = DefaultBatchSize)
    {
        var failures = EntityImageRetryList.Load(_retryListPath);
        try
        {
            return await RunBatchAsync(failures, progress, batchSize, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            failures.Save(_retryListPath);
        }
    }

    private async Task<SweepResult> RunBatchAsync(EntityImageRetryList failures, IProgress<string>? progress, int batchSize, CancellationToken cancellationToken)
    {
        IReadOnlyList<(ComicMetadataEntityKind Kind, int Id)> batch;
        using (var context = _contextFactory())
        {
            batch = Candidates(context, batchSize + 1, failures, _utcNow());
        }

        int total = Math.Min(batch.Count, batchSize);
        int attempted = 0;
        int checkedCount = 0;
        int failed = 0;
        int failedInARow = 0;
        foreach (var entry in batch.Take(batchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"Looking up {attempted + 1} of {total}…");
            var outcome = await _completion.CompleteAsync(entry.Kind, entry.Id, cancellationToken).ConfigureAwait(false);
            attempted++;

            if (outcome is EntityProfileOutcome.Failed or EntityProfileOutcome.NoSource)
            {
                failures.Record(entry.Kind, entry.Id, _utcNow());
            }
            else
            {
                failures.Forget(entry.Kind, entry.Id);
            }

            if (outcome == EntityProfileOutcome.Failed)
            {
                failed++;
                if (++failedInARow >= FailuresInARowBeforeStopping)
                {
                    return new SweepResult(checkedCount, failed, batch.Count - checkedCount, StoppedOnFailure: true);
                }

                continue;
            }

            failedInARow = 0;
            if (outcome == EntityProfileOutcome.Checked)
            {
                checkedCount++;
            }
        }

        return new SweepResult(checkedCount, failed, Math.Max(0, batch.Count - batchSize), StoppedOnFailure: false);
    }
}
