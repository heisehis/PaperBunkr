using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum EntityCatalogOutcome
{
    Unsupported,
    NoSource,
    Fresh,
    Loaded,
    Failed,
}

public sealed record EntityCatalogEntry(EntityCatalogIssue Issue, int? OwnedIssueId, bool IsWanted)
{
    public bool IsOwned => OwnedIssueId is not null;
}

public sealed class EntityCatalog
{
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(7);

    private const int MaxPages = 40;

    private readonly Func<PaperbunkrDbContext> _contexts;
    private readonly Func<PaperbunkrDbContext, ComicProvider, IEntityCatalogSource?> _sourceFor;
    private readonly Func<DateTime> _utcNow;
    private readonly Func<PaperbunkrDbContext, ComicProvider, IEntityCatalogSource?> _laterPages;

    public EntityCatalog(Func<PaperbunkrDbContext> contexts,
        Func<PaperbunkrDbContext, ComicProvider, IEntityCatalogSource?>? sourceFor = null, Func<DateTime>? utcNow = null)
    {
        _laterPages = sourceFor ?? ((context, provider) => ComicProviderFactory.Create(context, provider, ComicVineRequestPriority.Low) as IEntityCatalogSource);
        _contexts = contexts;
        _sourceFor = sourceFor ?? ((context, provider) => ComicProviderFactory.Create(context, provider) as IEntityCatalogSource);
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public static ComicProvider? ProviderFor(ComicMetadataEntityKind kind) => kind switch
    {
        ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Creator => ComicProvider.Metron,
        ComicMetadataEntityKind.Location => ComicProvider.ComicVine,
        _ => null,
    };

    public async Task<EntityCatalogOutcome> RefreshAsync(ComicMetadataEntityKind kind, int id, bool force, Func<Task>? onPage, CancellationToken cancellationToken)
    {
        if (ProviderFor(kind) is not ComicProvider provider) return EntityCatalogOutcome.Unsupported;
        using var context = _contexts();
        string? externalId = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == kind && e.EntityId == id && e.Provider == provider).Select(e => e.ExternalId).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(externalId) || _sourceFor(context, provider) is not { } source) return EntityCatalogOutcome.NoSource;

        var state = EntityIdentity.State(context, kind, id);
        DateTime now = _utcNow();
        bool stale = force || state.CatalogCheckedAt is not DateTime checkedAt || checkedAt < now - KeepFor;
        string? next = stale ? null : state.CatalogNextPage;
        if (!stale && next is null) return EntityCatalogOutcome.Fresh;

        var seen = new HashSet<int>();
        bool first = stale;
        IEntityCatalogSource? background = null;
        try
        {
            for (int pageNumber = 0; pageNumber < MaxPages; pageNumber++)
            {
                var reader = pageNumber == 0 ? source : background ??= _laterPages(context, provider) ?? source;
                var page = await reader.GetEntityIssuesAsync(kind, externalId, next, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (first)
                {
                    context.EntityCatalogIssues.Where(c => c.Kind == kind && c.EntityId == id && c.Provider == provider).ExecuteDelete();
                    first = false;
                }

                var known = context.EntityCatalogIssues.Where(c => c.Kind == kind && c.EntityId == id && c.Provider == provider)
                    .Select(c => c.ExternalIssueId).ToHashSet();
                foreach (var item in page.Items.Where(i => !known.Contains(i.IssueId) && seen.Add(i.IssueId)))
                {
                    context.EntityCatalogIssues.Add(new EntityCatalogIssue
                    {
                        Kind = kind, EntityId = id, Provider = provider, ExternalIssueId = item.IssueId, ExternalSeriesId = item.SeriesId,
                        SeriesName = item.SeriesName, SeriesStartYear = item.SeriesStartYear, Number = item.Number,
                        CoverDate = item.CoverDate, StoreDate = item.StoreDate, ImageUrl = item.ImageUrl,
                    });
                }

                next = page.Next;
                state.CatalogCheckedAt = now;
                state.CatalogTotal = page.Total;
                state.CatalogNextPage = next;
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                if (onPage is not null) await onPage().ConfigureAwait(false);
                if (next is null) break;
            }

            return EntityCatalogOutcome.Loaded;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return EntityCatalogOutcome.Failed;
        }
    }

    public static IReadOnlyList<EntityCatalogEntry> Load(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id)
    {
        var rows = context.EntityCatalogIssues.AsNoTracking().Where(c => c.Kind == kind && c.EntityId == id).ToList();
        if (rows.Count == 0) return Array.Empty<EntityCatalogEntry>();
        var matcher = new LibraryMatcher(context);
        var bySeries = new Dictionary<(int, string), int?>();
        var numbers = new Dictionary<int, List<(int Id, string? Number)>>();
        var wanted = context.WantedIssues.AsNoTracking().Where(w => w.Status != WantedIssueStatus.Ignored)
            .Select(w => new { w.Provider, w.ExternalIssueId }).ToList().Select(w => (w.Provider, w.ExternalIssueId)).ToHashSet();

        int? Owned(EntityCatalogIssue row)
        {
            if (matcher.OwnedIssueByExternalId(row.Provider, row.ExternalIssueId) is int direct) return direct;
            var key = (row.ExternalSeriesId ?? 0, row.SeriesName);
            if (!bySeries.TryGetValue(key, out int? local))
            {
                local = matcher.ResolveSeries(row.Provider, row.ExternalSeriesId ?? 0, row.SeriesName, row.SeriesStartYear, null);
                bySeries[key] = local;
            }

            if (local is not int seriesId) return null;
            if (!numbers.TryGetValue(seriesId, out var owned))
            {
                owned = context.Issues.AsNoTracking().Include(i => i.MetadataProposals)
                    .Where(i => i.SeriesId == seriesId && !i.IsPlaceholder && !i.FileIsMissing).ToList()
                    .Select(i => (i.Id, i.EffectiveNumber())).ToList();
                numbers[seriesId] = owned;
            }

            return owned.Where(o => IssueNumbers.Equal(o.Number, row.Number)).Select(o => (int?)o.Id).FirstOrDefault();
        }

        return rows.OrderBy(r => r.CoverDate ?? r.StoreDate ?? DateTime.MaxValue).ThenBy(r => r.SeriesName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => float.TryParse(r.Number, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : float.MaxValue)
            .Select(r => new EntityCatalogEntry(r, Owned(r), wanted.Contains((r.Provider, r.ExternalIssueId)))).ToList();
    }

    public static bool Want(PaperbunkrDbContext context, EntityCatalogIssue row, int? externalSeriesId = null)
    {
        if ((externalSeriesId ?? row.ExternalSeriesId) is not int seriesId) return false;
        var matcher = new LibraryMatcher(context);
        int? local = matcher.ResolveSeries(row.Provider, seriesId, row.SeriesName, row.SeriesStartYear, null);
        var watched = context.WatchedSeries.FirstOrDefault(w => w.Provider == row.Provider && w.ExternalVolumeId == seriesId)
            ?? WantedService.TrackVolume(context, new ComicVineVolume(seriesId, row.SeriesName, null, row.SeriesStartYear, 0, row.ImageUrl), local, false, row.Provider);
        WantedService.Request(context, watched, new ComicVineIssue(row.ExternalIssueId, row.Number, null, row.StoreDate, row.CoverDate, row.ImageUrl, seriesId));
        return true;
    }

    public static bool Unwant(PaperbunkrDbContext context, EntityCatalogIssue row)
    {
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Provider == row.Provider && w.ExternalIssueId == row.ExternalIssueId);
        if (wanted is null || wanted.Status is not (WantedIssueStatus.Wanted or WantedIssueStatus.Failed)) return false;
        context.WantedIssues.Remove(wanted);
        context.SaveChanges();
        return true;
    }
}
