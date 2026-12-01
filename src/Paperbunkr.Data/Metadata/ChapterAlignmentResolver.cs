using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum AlignmentUnit
{
    Chapters,
    Volumes,
}

public sealed record AlignmentEntry(string Number, string? Volume);

public sealed record AlignmentVolumeConflict(string Number, string? LocalVolume, string? RemoteVolume, int IssueId);

public sealed record AlignmentReport(
    AlignmentUnit Unit,
    int RemoteCount,
    int LocalCount,
    IReadOnlyList<AlignmentEntry> Missing,
    IReadOnlyList<string> ExtraLocally,
    IReadOnlyList<AlignmentVolumeConflict> VolumeConflicts)
{
    public int MatchedCount => RemoteCount - Missing.Count;

    public int MismatchCount => Missing.Count + ExtraLocally.Count + VolumeConflicts.Count;

    public bool HasMismatches => MismatchCount > 0;

    public static AlignmentReport Empty { get; } = new(AlignmentUnit.Chapters, 0, 0, Array.Empty<AlignmentEntry>(), Array.Empty<string>(), Array.Empty<AlignmentVolumeConflict>());
}

public static class ChapterAlignmentResolver
{
    public const string SnapshotSchemaVersion = "aggregate-1";

    public static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(24);

    public static string? FindMangaDexId(PaperbunkrDbContext context, int seriesId) =>
        context.ExternalMediaIds
            .Where(e => e.SeriesId == seriesId && e.Provider == ExternalMetadataProvider.MangaDex)
            .Select(e => e.ExternalId)
            .FirstOrDefault();

    public static IReadOnlyDictionary<int, IReadOnlyList<CollectionContent>> LoadContents(PaperbunkrDbContext context, IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<int, IReadOnlyList<CollectionContent>>();
        }

        return context.CollectionContents
            .Where(c => ids.Contains(c.IssueId))
            .OrderBy(c => c.FromKey)
            .ToList()
            .GroupBy(c => c.IssueId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<CollectionContent>)g.ToList());
    }

    public static string PreferredLanguage(IEnumerable<Issue> issues) =>
        issues.Select(i => i.LanguageISO?.Trim().ToLowerInvariant())
            .Where(l => !string.IsNullOrEmpty(l))
            .GroupBy(l => l!)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault() ?? "en";

    public static AlignmentReport Compare(
        IEnumerable<Issue> localIssues,
        MangaDexAggregate remote,
        IReadOnlyDictionary<int, IReadOnlyList<CollectionContent>>? contents = null)
    {
        var all = localIssues.ToList();
        var mappedIssues = all.Where(i => contents is not null && contents.TryGetValue(i.Id, out var rows) && rows.Count > 0).ToList();
        var locals = all
            .Except(mappedIssues)
            .Select(issue => (Issue: issue, Key: issue.NumberSortKey()))
            .Where(x => x.Key is not null)
            .ToList();

        var chapterNumbers = new Dictionary<float, AlignmentEntry>();
        foreach (var chapter in remote.Chapters)
        {
            if (MangaDexAggregateClient.TryParseNumber(chapter.Chapter, out float number) && !chapterNumbers.ContainsKey(number))
            {
                chapterNumbers[number] = new AlignmentEntry(chapter.Chapter, chapter.Volume);
            }
        }

        var volumeNumbers = new Dictionary<float, AlignmentEntry>();
        foreach (string volume in remote.Volumes)
        {
            if (MangaDexAggregateClient.TryParseNumber(volume, out float number) && !volumeNumbers.ContainsKey(number))
            {
                volumeNumbers[number] = new AlignmentEntry(volume, volume);
            }
        }

        bool anyChapterMatch = locals.Any(x => chapterNumbers.ContainsKey(x.Key!.Value));
        bool volumesOnly = !anyChapterMatch
            && mappedIssues.Count == 0
            && locals.Count > 0
            && volumeNumbers.Count > 0
            && locals.All(x => volumeNumbers.ContainsKey(x.Key!.Value));

        var unit = volumesOnly ? AlignmentUnit.Volumes : AlignmentUnit.Chapters;
        var remoteMap = volumesOnly ? volumeNumbers : chapterNumbers;
        var localKeys = new HashSet<float>(locals.Select(x => x.Key!.Value));
        foreach (var issue in mappedIssues)
        {
            foreach (var range in contents![issue.Id])
            {
                localKeys.Add(range.FromKey);
                localKeys.Add(range.ToKey);
                foreach (float chapter in chapterNumbers.Keys.Where(c => c >= range.FromKey && c <= range.ToKey))
                {
                    localKeys.Add(chapter);
                }
            }
        }

        var missing = remoteMap
            .Where(pair => !localKeys.Contains(pair.Key))
            .OrderBy(pair => pair.Key)
            .Select(pair => pair.Value)
            .ToList();

        var extra = locals
            .Where(x => !remoteMap.ContainsKey(x.Key!.Value))
            .Select(x => x.Issue.EffectiveNumber()!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => MangaDexAggregateClient.TryParseNumber(n, out float f) ? f : float.MaxValue)
            .ToList();

        var conflicts = new List<AlignmentVolumeConflict>();
        if (!volumesOnly)
        {
            foreach (var (issue, key) in locals)
            {
                if (!chapterNumbers.TryGetValue(key!.Value, out var entry))
                {
                    continue;
                }

                string? localVolume = issue.EffectiveVolume();
                if (string.IsNullOrWhiteSpace(localVolume) || entry.Volume is null || SameVolume(localVolume, entry.Volume))
                {
                    continue;
                }

                conflicts.Add(new AlignmentVolumeConflict(entry.Number, localVolume, entry.Volume, issue.Id));
            }
        }

        return new AlignmentReport(unit, remoteMap.Count, locals.Count + mappedIssues.Count, missing, extra, conflicts);
    }

    public static async Task<AlignmentReport?> BuildAsync(
        PaperbunkrDbContext context,
        int seriesId,
        MangaDexAggregateClient client,
        DateTime nowUtc,
        CancellationToken cancellationToken = default,
        bool forceRefresh = false)
    {
        string? mangaId = FindMangaDexId(context, seriesId);
        if (mangaId is null)
        {
            return null;
        }

        var issues = await context.Issues
            .Include(i => i.MetadataProposals)
            .Where(i => i.SeriesId == seriesId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var aggregate = await GetAggregateAsync(context, seriesId, mangaId, PreferredLanguage(issues), client, nowUtc, cancellationToken, forceRefresh).ConfigureAwait(false);
        return Compare(issues, aggregate, LoadContents(context, issues.Select(i => i.Id)));
    }

    public static AlignmentReport? ReadCached(PaperbunkrDbContext context, int seriesId)
    {
        string? mangaId = FindMangaDexId(context, seriesId);
        if (mangaId is null)
        {
            return null;
        }

        var snapshot = context.ExternalMetadataSnapshots
            .Where(s => s.SeriesId == seriesId
                && s.Provider == ExternalMetadataProvider.MangaDex
                && s.SchemaVersion == SnapshotSchemaVersion
                && s.ExternalId == mangaId)
            .OrderByDescending(s => s.RetrievedAt)
            .FirstOrDefault();
        if (snapshot is null || MangaDexAggregateClient.Parse(snapshot.Payload) is not { } aggregate)
        {
            return null;
        }

        var issues = context.Issues.Include(i => i.MetadataProposals).Where(i => i.SeriesId == seriesId).ToList();
        return Compare(issues, aggregate, LoadContents(context, issues.Select(i => i.Id)));
    }

    public static async Task<MangaDexAggregate> GetAggregateAsync(
        PaperbunkrDbContext context,
        int seriesId,
        string mangaId,
        string language,
        MangaDexAggregateClient client,
        DateTime nowUtc,
        CancellationToken cancellationToken = default,
        bool forceRefresh = false)
    {
        var snapshot = await context.ExternalMetadataSnapshots
            .Where(s => s.SeriesId == seriesId
                && s.Provider == ExternalMetadataProvider.MangaDex
                && s.SchemaVersion == SnapshotSchemaVersion)
            .OrderByDescending(s => s.RetrievedAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!forceRefresh && snapshot is not null && snapshot.ExternalId == mangaId && nowUtc - snapshot.RetrievedAt < CacheLifetime
            && MangaDexAggregateClient.Parse(snapshot.Payload) is { } cached)
        {
            return cached;
        }

        MangaDexAggregate fresh;
        string raw;
        try
        {
            (fresh, raw) = await FetchWithPayloadAsync(client, mangaId, language, cancellationToken).ConfigureAwait(false);
        }
        catch (MetadataProviderUnavailableException) when (snapshot is not null && snapshot.ExternalId == mangaId
            && MangaDexAggregateClient.Parse(snapshot.Payload) is not null)
        {
            return MangaDexAggregateClient.Parse(snapshot.Payload)!;
        }

        if (snapshot is null)
        {
            snapshot = new ExternalMetadataSnapshot
            {
                SeriesId = seriesId,
                Provider = ExternalMetadataProvider.MangaDex,
                SchemaVersion = SnapshotSchemaVersion,
            };
            context.ExternalMetadataSnapshots.Add(snapshot);
        }

        snapshot.ExternalId = mangaId;
        snapshot.RetrievedAt = nowUtc;
        snapshot.Payload = raw;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return fresh;
    }

    private static async Task<(MangaDexAggregate Aggregate, string Raw)> FetchWithPayloadAsync(
        MangaDexAggregateClient client, string mangaId, string language, CancellationToken cancellationToken)
    {
        var aggregate = await client.FetchAsync(mangaId, language, cancellationToken).ConfigureAwait(false);
        return (aggregate, Serialize(aggregate));
    }

    internal static string Serialize(MangaDexAggregate aggregate)
    {
        var volumes = new Dictionary<string, Dictionary<string, object>>();
        foreach (var group in aggregate.Chapters.GroupBy(c => c.Volume ?? "none"))
        {
            volumes[group.Key] = new Dictionary<string, object>
            {
                ["volume"] = group.Key,
                ["chapters"] = group.GroupBy(c => c.Chapter).ToDictionary(
                    g => g.Key,
                    g => (object)new Dictionary<string, object> { ["chapter"] = g.Key }),
            };
        }

        return System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["result"] = "ok", ["volumes"] = volumes });
    }

    private static bool SameVolume(string local, string remote)
    {
        if (MangaDexAggregateClient.TryParseNumber(local, out float a) && MangaDexAggregateClient.TryParseNumber(remote, out float b))
        {
            return a == b;
        }

        return string.Equals(local.Trim(), remote.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
