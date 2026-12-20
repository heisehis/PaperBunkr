using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public enum EntityProfileOutcome
{
    NotDue,

    NoSource,

    Checked,

    Failed,
}

public sealed class EntityProfileCompletion
{
    public static readonly TimeSpan RecheckAfter = TimeSpan.FromDays(30);

    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Func<PaperbunkrDbContext, ComicProvider, IEntityProfileSource?> _sourceFor;
    private readonly Func<string, CancellationToken, Task<bool>> _download;
    private readonly Func<DateTime> _utcNow;
    private readonly IMangaStaffSource _mangaStaff;

    public const int MangaSeriesPerProvider = 3;

    public const int IdDiscoveryIssues = 2;

    public EntityProfileCompletion(
        Func<PaperbunkrDbContext>? contextFactory = null,
        Func<PaperbunkrDbContext, ComicProvider, IEntityProfileSource?>? sourceFor = null,
        Func<string, CancellationToken, Task<bool>>? download = null,
        Func<DateTime>? utcNow = null,
        IMangaStaffSource? mangaStaff = null,
        ComicVineRequestPriority priority = ComicVineRequestPriority.Low)
    {
        _contextFactory = contextFactory ?? (() => PaperbunkrDb.CreateContext());
        _sourceFor = sourceFor ?? ((context, provider) => ComicProviderFactory.Create(context, provider, priority) as IEntityProfileSource);
        _download = download ?? EntityImageCache.DownloadAndCacheAsync;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _mangaStaff = mangaStaff ?? new MangaStaffProfiles();
    }

    public static bool Supports(ComicMetadataEntityKind kind) =>
        kind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Creator or ComicMetadataEntityKind.Location;

    private sealed record Attempt(EntityImageSource Source, ComicProvider? Provider, Func<Task<EntityProfile?>> Fetch);

    public static bool IsDue(IHasEntityProfile entity, DateTime utcNow) =>
        entity.ImageCheckedAt is not DateTime checkedAt || checkedAt < utcNow - RecheckAfter;

    private static DateTime FactsCheckedAtForFreshUntil(DateTime freshUntil, DateTime now)
    {
        DateTime latestFresh = now + RecheckAfter;
        DateTime effectiveUntil = freshUntil < latestFresh ? freshUntil : latestFresh;
        return effectiveUntil - RecheckAfter;
    }

    public async Task<EntityProfileOutcome> CompleteAsync(ComicMetadataEntityKind kind, int entityId, CancellationToken cancellationToken)
    {
        if (!Supports(kind))
        {
            return EntityProfileOutcome.NotDue;
        }

        using var context = _contextFactory();
        var entity = Find(context, kind, entityId);
        DateTime now = _utcNow();
        if (entity is null)
        {
            return EntityProfileOutcome.NotDue;
        }

        var state = context.EntityPageStates.AsNoTracking().FirstOrDefault(s => s.Kind == kind && s.EntityId == entityId);
        bool hasLinkedProvider = context.ComicMetadataExternalIds.Any(e => e.EntityKind == kind && e.EntityId == entityId);
        bool factsMissing = entity.ImageCheckedAt is not null && state?.FactsCheckedAt is null && hasLinkedProvider;
        bool verseDbFactsDue = context.ComicMetadataExternalIds.Any(e => e.EntityKind == kind && e.EntityId == entityId
                && e.Provider == ComicProvider.VerseDB)
            && (state?.FactsCheckedAt is not DateTime factsCheckedAt || factsCheckedAt < now - RecheckAfter);
        factsMissing |= context.EntityFacts.Any(f => f.Kind == kind && f.EntityId == entityId && f.FactKind == EntityFactKind.Debut && f.Detail == null);
        if (!IsDue(entity, now) && !factsMissing && !verseDbFactsDue)
        {
            return EntityProfileOutcome.NotDue;
        }

        var edited = state?.Edited ?? EntityEditedFields.None;
        var ids = context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == kind && e.EntityId == entityId)
            .Select(e => new { e.Provider, e.ExternalId })
            .ToList();

        bool discoveryFailed = false;
        if (ids.Count == 0)
        {
            var discovery = await DiscoverIdsAsync(context, kind, entityId, cancellationToken).ConfigureAwait(false);
            discoveryFailed = discovery == IdDiscovery.Failed;
            if (discovery == IdDiscovery.Found)
            {
                ids = context.ComicMetadataExternalIds
                    .Where(e => e.EntityKind == kind && e.EntityId == entityId)
                    .Select(e => new { e.Provider, e.ExternalId })
                    .ToList();
            }
        }

        IEnumerable<Attempt> Attempts()
        {
            foreach (var provider in new[] { ComicProvider.Metron, ComicProvider.ComicVine })
            {
                string? externalId = ids.FirstOrDefault(i => i.Provider == provider)?.ExternalId;
                if (string.IsNullOrWhiteSpace(externalId) || _sourceFor(context, provider) is not { } source)
                {
                    continue;
                }

                yield return new Attempt(provider == ComicProvider.Metron ? EntityImageSource.Metron : EntityImageSource.ComicVine,
                    provider, () => source.GetEntityProfileAsync(kind, externalId, cancellationToken));
            }

            string? verseDbId = ids.FirstOrDefault(i => i.Provider == ComicProvider.VerseDB)?.ExternalId;
            if (SupportsVerseDb(kind) && !string.IsNullOrWhiteSpace(verseDbId)
                && VerseDbClient.FromContext(context) is { } verseDbClient)
            {
                var source = new VerseDbEntityProfileSource(verseDbClient);
                yield return new Attempt(EntityImageSource.VerseDB, ComicProvider.VerseDB,
                    () => source.GetEntityProfileAsync(kind, verseDbId, cancellationToken));
            }

            if (kind == ComicMetadataEntityKind.Creator)
            {
                foreach (var attempt in MangaAttempts(context, entityId, entity.Name, cancellationToken))
                {
                    yield return attempt;
                }
            }
        }

        bool answered = false;
        bool asked = false;
        bool changed = false;
        bool failed = false;
        bool transientOnly = false;
        bool verseDbNeedsRevalidation = false;
        DateTime? verseDbFreshUntil = null;
        bool descriptionFilled = false, aliasesFilled = false, imageFilled = false;
        foreach (var attempt in Attempts())
        {
            asked = true;
            EntityProfile? profile;
            try
            {
                profile = await attempt.Fetch().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                failed = true;
                continue;
            }

            if (profile is null)
            {
                answered = true;
                continue;
            }

            var cachePolicy = profile.EffectiveCachePolicy;
            if (attempt.Provider == ComicProvider.VerseDB)
            {
                if (cachePolicy.NoStore || !cachePolicy.ShouldPersist)
                {
                    verseDbNeedsRevalidation = true;
                    transientOnly = true;
                    continue;
                }

                if (cachePolicy.NoCache || cachePolicy.FreshUntil is null)
                {
                    verseDbNeedsRevalidation = true;
                }
                else if (cachePolicy.FreshUntil is { } freshUntil)
                {
                    DateTime freshUntilUtc = freshUntil.UtcDateTime;
                    verseDbFreshUntil = verseDbFreshUntil is null || freshUntilUtc < verseDbFreshUntil.Value
                        ? freshUntilUtc
                        : verseDbFreshUntil;
                }
            }
            if (!cachePolicy.ShouldPersist) continue;

            if (attempt.Provider is { } provider && profile.Facts is { } providerFacts
                && EntityFactStore.ReplaceProviderFacts(context, kind, entityId, provider, providerFacts))
                changed = true;
            if (profile.ComicVineId is int comicVineId && !ids.Any(i => i.Provider == ComicProvider.ComicVine))
            {
                ComicMetadataExternalIdSync.AttachEntityId(context, kind, ComicProvider.ComicVine, entityId, comicVineId);
                ids.Add(new { Provider = ComicProvider.ComicVine, ExternalId = comicVineId.ToString(System.Globalization.CultureInfo.InvariantCulture) });
                changed = true;
            }

            if (!descriptionFilled && profile.Description is { } description)
            {
                descriptionFilled = true;
                if (!edited.HasFlag(EntityEditedFields.Description) && entity.Description != description) { entity.Description = description; changed = true; }
            }

            if (!aliasesFilled && profile.Aliases.Count > 0)
            {
                aliasesFilled = true;
                string aliases = string.Join(", ", profile.Aliases);
                if (!edited.HasFlag(EntityEditedFields.Aliases) && entity.Aliases != aliases)
                {
                    entity.Aliases = aliases;
                    changed = true;
                }
            }

            if (imageFilled || profile.ImageUrl is not { } url)
            {
                answered = true;
                continue;
            }

            bool downloaded;
            try
            {
                downloaded = await _download(url, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                downloaded = false;
            }

            if (!downloaded)
            {
                cancellationToken.ThrowIfCancellationRequested();
                failed = true;
                continue;
            }

            answered = true;
            imageFilled = true;
            failed = false;
            entity.ImageUrl = url;
            entity.ImageSource = entity.CustomImagePath is not null ? EntityImageSource.Custom : attempt.Source;
            changed = true;
        }

        if (answered && !failed)
        {
            entity.ImageCheckedAt = now;
            var pageState = EntityIdentity.State(context, kind, entityId);
            pageState.FactsCheckedAt = verseDbNeedsRevalidation ? null
                : verseDbFreshUntil is { } freshUntil
                    ? FactsCheckedAtForFreshUntil(freshUntil, now)
                    : now;
            changed = true;
        }

        if (changed)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (imageFilled)
            {
                EntityChipImages.RaiseChanged();
            }
        }

        return failed ? EntityProfileOutcome.Failed : answered || transientOnly ? EntityProfileOutcome.Checked
            : asked || discoveryFailed ? EntityProfileOutcome.Failed : EntityProfileOutcome.NoSource;
    }

    public static IHasEntityProfile? Find(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int entityId) => kind switch
    {
        ComicMetadataEntityKind.Character => context.Characters.FirstOrDefault(c => c.Id == entityId),
        ComicMetadataEntityKind.Team => context.Teams.FirstOrDefault(t => t.Id == entityId),
        ComicMetadataEntityKind.Creator => context.Creators.FirstOrDefault(c => c.Id == entityId),
        ComicMetadataEntityKind.Location => context.Locations.FirstOrDefault(l => l.Id == entityId),
        _ => null,
    };

    public Task<IReadOnlyList<VerseDbEntityMatch>> SearchVerseDbEntitiesAsync(ComicMetadataEntityKind kind, string query, CancellationToken cancellationToken)
    {
        if (!SupportsVerseDb(kind)) return Task.FromResult<IReadOnlyList<VerseDbEntityMatch>>(Array.Empty<VerseDbEntityMatch>());
        using var context = _contextFactory();
        var client = VerseDbClient.FromContext(context)
            ?? throw new InvalidOperationException("Connect VerseDB in Preferences → Connections before searching entity profiles.");
        return new VerseDbEntityProfileSource(client).SearchAsync(kind, query, cancellationToken);
    }

    public Task<VerseDbEntityProfile?> GetVerseDbEntityAsync(ComicMetadataEntityKind kind, string externalId, CancellationToken cancellationToken)
    {
        if (!SupportsVerseDb(kind)) return Task.FromResult<VerseDbEntityProfile?>(null);
        using var context = _contextFactory();
        var client = VerseDbClient.FromContext(context)
            ?? throw new InvalidOperationException("Connect VerseDB in Preferences → Connections before loading this entity profile.");
        return new VerseDbEntityProfileSource(client).GetAsync(kind, externalId, cancellationToken);
    }

    public static bool SupportsVerseDb(ComicMetadataEntityKind kind) =>
        kind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Creator or ComicMetadataEntityKind.Publisher;

    public async Task<bool> ApplyReviewedVerseDbProfileAsync(ComicMetadataEntityKind kind, int entityId, VerseDbEntityProfile profile,
        bool applyDescription, bool applyAliases, bool applyImage, IReadOnlyList<ProfileFact> acceptedFacts, CancellationToken cancellationToken)
    {
        if (!SupportsVerseDb(kind) || profile.Kind != kind || string.IsNullOrWhiteSpace(profile.Id))
            throw new InvalidOperationException("The selected VerseDB record does not match this entity type.");

        using var context = _contextFactory();
        if (!EntityExists(context, kind, entityId)) throw new InvalidOperationException("This Paperbunkr entity no longer exists.");
        string? linkedId = context.ComicMetadataExternalIds.AsNoTracking().Where(link => link.EntityKind == kind
                && link.EntityId == entityId && link.Provider == ComicProvider.VerseDB)
            .Select(link => link.ExternalId).FirstOrDefault();
        if (linkedId is not null && !string.Equals(linkedId, profile.Id, StringComparison.Ordinal))
            throw new InvalidOperationException("This entity is already linked to a different VerseDB record.");
        if (context.ComicMetadataExternalIds.AsNoTracking().Any(link => link.EntityKind == kind
            && link.Provider == ComicProvider.VerseDB && link.ExternalId == profile.Id && link.EntityId != entityId))
            throw new InvalidOperationException("That VerseDB record is already linked to another Paperbunkr entity.");
        var imageEntity = Find(context, kind, entityId);
        bool useImage = profile.CanPersist && applyImage && imageEntity is not null && imageEntity.CustomImagePath is null
            && profile.Profile.ImageUrl is { Length: > 0 } candidateImage
            && !string.Equals(imageEntity.ImageUrl, candidateImage, StringComparison.Ordinal);
        if (useImage && !await _download(profile.Profile.ImageUrl!, cancellationToken).ConfigureAwait(false))
            throw new InvalidOperationException("The VerseDB profile image could not be cached. No selected profile fields were saved; retry or leave the image unchecked.");

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var existing = context.ComicMetadataExternalIds.FirstOrDefault(link => link.EntityKind == kind
            && link.EntityId == entityId && link.Provider == ComicProvider.VerseDB);
        if (existing is not null && !string.Equals(existing.ExternalId, profile.Id, StringComparison.Ordinal))
            throw new InvalidOperationException("This entity is already linked to a different VerseDB record.");
        bool usedByAnotherEntity = context.ComicMetadataExternalIds.Any(link => link.EntityKind == kind
            && link.Provider == ComicProvider.VerseDB && link.ExternalId == profile.Id && link.EntityId != entityId);
        if (usedByAnotherEntity) throw new InvalidOperationException("That VerseDB record is already linked to another Paperbunkr entity.");

        bool addedLink = existing is null;
        if (existing is null)
        {
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = kind,
                EntityId = entityId,
                Provider = ComicProvider.VerseDB,
                ExternalId = profile.Id,
            });
        }

        var reviewedFacts = profile.CanPersist
            ? acceptedFacts.Where(fact => !string.IsNullOrWhiteSpace(fact.Value)).ToList()
            : new List<ProfileFact>();
        if (profile.CanPersist && applyDescription && !string.IsNullOrWhiteSpace(profile.Profile.Description))
        {
            reviewedFacts.Add(new ProfileFact(EntityFactKind.Description, profile.Profile.Description.Trim()));
        }
        if (profile.CanPersist && applyAliases)
        {
            reviewedFacts.AddRange(profile.Profile.Aliases.Where(alias => !string.IsNullOrWhiteSpace(alias))
                .Select(alias => new ProfileFact(EntityFactKind.Alias, alias.Trim())));
        }

        bool imageApplied = false;
        bool applied = false;
        if (reviewedFacts.Count > 0 && EntityFactStore.ApplyReviewedVerseDbFacts(context, kind, entityId, reviewedFacts))
        {
            applied = true;
        }

        var acceptedAliases = profile.Profile.Aliases.Where(alias => !string.IsNullOrWhiteSpace(alias))
            .Select(alias => alias.Trim()).ToList();
        bool appliesDescription = applyDescription && !string.IsNullOrWhiteSpace(profile.Profile.Description);
        bool appliesAliases = applyAliases && acceptedAliases.Count > 0;
        EntityPageState? selectedState = null;
        if (profile.CanPersist && imageEntity is not null && (appliesDescription || appliesAliases))
        {
            selectedState = EntityIdentity.State(context, kind, entityId);
            if (appliesDescription)
            {
                imageEntity.Description = profile.Profile.Description!.Trim();
                selectedState!.Edited |= EntityEditedFields.Description;
                applied = true;
            }
            if (appliesAliases)
            {
                imageEntity.Aliases = string.Join(", ", acceptedAliases);
                selectedState.Edited |= EntityEditedFields.Aliases;
                applied = true;
            }
        }

        if (useImage && imageEntity is not null && profile.Profile.ImageUrl is { } imageUrl)
        {
            imageEntity.ImageUrl = imageUrl;
            imageEntity.ImageSource = EntityImageSource.VerseDB;
            imageEntity.ImageCheckedAt = _utcNow();
            imageApplied = true;
            applied = true;
        }

        if (profile.CanPersist)
        {
            var policy = profile.Profile.EffectiveCachePolicy;
            selectedState ??= EntityIdentity.State(context, kind, entityId);
            selectedState.FactsCheckedAt = policy.NoCache || policy.NoStore
                || policy.FreshUntil is null
                ? null
                : FactsCheckedAtForFreshUntil(policy.FreshUntil.Value.UtcDateTime, _utcNow());
        }
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        if (imageApplied) EntityChipImages.RaiseChanged();
        return applied || addedLink;
    }

    private static bool EntityExists(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int entityId) => kind switch
    {
        ComicMetadataEntityKind.Character => context.Characters.Any(entity => entity.Id == entityId),
        ComicMetadataEntityKind.Team => context.Teams.Any(entity => entity.Id == entityId),
        ComicMetadataEntityKind.Creator => context.Creators.Any(entity => entity.Id == entityId),
        ComicMetadataEntityKind.Publisher => context.Publishers.Any(entity => entity.Id == entityId),
        _ => false,
    };

    private enum IdDiscovery { NotFound, Found, Failed }

    private async Task<IdDiscovery> DiscoverIdsAsync(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int entityId, CancellationToken cancellationToken)
    {
        IQueryable<int>? issueIds = kind switch
        {
            ComicMetadataEntityKind.Character => context.CharacterAppearances.Where(a => a.CharacterId == entityId).Select(a => a.IssueId),
            ComicMetadataEntityKind.Team => context.TeamAppearances.Where(a => a.TeamId == entityId).Select(a => a.IssueId),
            ComicMetadataEntityKind.Location => context.LocationAppearances.Where(a => a.LocationId == entityId).Select(a => a.IssueId),
            ComicMetadataEntityKind.Creator => context.CreatorCredits.Where(c => c.CreatorId == entityId).Select(c => c.IssueId),
            _ => null,
        };
        if (issueIds is null)
        {
            return IdDiscovery.NotFound;
        }

        bool failed = false;
        var providers = kind == ComicMetadataEntityKind.Location ? new[] { ComicProvider.ComicVine } : new[] { ComicProvider.Metron, ComicProvider.ComicVine };
        foreach (var provider in providers)
        {
            var candidates = context.ComicMetadataExternalIds
                .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.Provider == provider && issueIds.Contains(e.EntityId))
                .OrderByDescending(e => e.EntityId)
                .Select(e => new { e.EntityId, e.ExternalId })
                .Take(IdDiscoveryIssues)
                .ToList();
            if (candidates.Count == 0 || _sourceFor(context, provider) is not IComicVineIssueDetailsSource source)
            {
                continue;
            }

            foreach (var candidate in candidates)
            {
                if (!int.TryParse(candidate.ExternalId, out int providerIssueId))
                {
                    continue;
                }

                ComicVineIssueDetails? details;
                try
                {
                    details = await source.GetIssueDetailsAsync(providerIssueId, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    failed = true;
                    continue;
                }

                if (details is null)
                {
                    continue;
                }

                ComicMetadataExternalIdSync.SyncFromIssueDetails(context, candidate.EntityId, provider, details);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                if (context.ComicMetadataExternalIds.Any(e => e.EntityKind == kind && e.EntityId == entityId))
                {
                    return IdDiscovery.Found;
                }
            }
        }

        return failed ? IdDiscovery.Failed : IdDiscovery.NotFound;
    }

    private IEnumerable<Attempt> MangaAttempts(PaperbunkrDbContext context, int creatorId, string name, CancellationToken cancellationToken)
    {
        var seriesIds = context.CreatorCredits
            .Where(c => c.CreatorId == creatorId)
            .GroupBy(c => c.Issue!.SeriesId)
            .Select(g => new { SeriesId = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .Select(g => g.SeriesId)
            .Take(20)
            .ToList();
        if (seriesIds.Count == 0)
        {
            return Array.Empty<Attempt>();
        }

        var links = context.ExternalMediaIds
            .Where(e => seriesIds.Contains(e.SeriesId) && (e.Provider == ExternalMetadataProvider.AniList || e.Provider == ExternalMetadataProvider.MangaDex))
            .Select(e => new { e.SeriesId, e.Provider, e.ExternalId })
            .ToList();

        var attempts = new List<Attempt>();
        foreach (var provider in new[] { ExternalMetadataProvider.AniList, ExternalMetadataProvider.MangaDex })
        {
            foreach (var link in links.Where(l => l.Provider == provider && !string.IsNullOrWhiteSpace(l.ExternalId))
                         .OrderBy(l => seriesIds.IndexOf(l.SeriesId)).Take(MangaSeriesPerProvider))
            {
                string externalId = link.ExternalId;
                attempts.Add(new Attempt(provider == ExternalMetadataProvider.AniList ? EntityImageSource.AniList : EntityImageSource.MangaDex,
                    null, () => _mangaStaff.FindAsync(provider, externalId, name, cancellationToken)));
            }
        }

        return attempts;
    }
}
