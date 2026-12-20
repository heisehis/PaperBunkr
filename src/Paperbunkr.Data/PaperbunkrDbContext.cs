using System.Linq;
using System.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data;

public partial class PaperbunkrDbContext : DbContext
{
    public DbSet<Series> Series => Set<Series>();

    public DbSet<Issue> Issues => Set<Issue>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<CollectionItem> CollectionItems => Set<CollectionItem>();

    public DbSet<CollectionRelation> CollectionRelations => Set<CollectionRelation>();

    public DbSet<TrackingLink> TrackingLinks => Set<TrackingLink>();
    public DbSet<TrackerPushRetry> TrackerPushRetries => Set<TrackerPushRetry>();

    public DbSet<IssueCustomValue> IssueCustomValues => Set<IssueCustomValue>();

    public DbSet<IssueBookmark> IssueBookmarks => Set<IssueBookmark>();

    public DbSet<IssuePage> IssuePages => Set<IssuePage>();

    public DbSet<PageReport> PageReports => Set<PageReport>();

    public DbSet<PageCropOverride> PageCropOverrides => Set<PageCropOverride>();

    public DbSet<PageNote> PageNotes => Set<PageNote>();

    public DbSet<PageClip> PageClips => Set<PageClip>();

    public DbSet<AdPageHash> AdPageHashes => Set<AdPageHash>();

    public DbSet<PageHash> PageHashes => Set<PageHash>();

    public DbSet<AdPageProposal> AdPageProposals => Set<AdPageProposal>();

    public DbSet<IssueTag> IssueTags => Set<IssueTag>();

    public DbSet<SeriesTitle> SeriesTitles => Set<SeriesTitle>();

    public DbSet<SmartList> SmartLists => Set<SmartList>();

    public DbSet<SmartListCondition> SmartListConditions => Set<SmartListCondition>();

    public DbSet<SmartListConditionGroup> SmartListConditionGroups => Set<SmartListConditionGroup>();

    public DbSet<ReadingList> ReadingLists => Set<ReadingList>();

    public DbSet<ReadingListItem> ReadingListItems => Set<ReadingListItem>();

    public DbSet<ReadingListItemSource> ReadingListItemSources => Set<ReadingListItemSource>();

    public DbSet<ReadingListReviewBatch> ReadingListReviewBatches => Set<ReadingListReviewBatch>();

    public DbSet<ReadingListTag> ReadingListTags => Set<ReadingListTag>();

    public DbSet<ReadingListFolder> ReadingListFolders => Set<ReadingListFolder>();

    public DbSet<ReadingListOverlapDismissal> ReadingListOverlapDismissals => Set<ReadingListOverlapDismissal>();

    public DbSet<HealthFindingDismissal> HealthFindingDismissals => Set<HealthFindingDismissal>();

    public DbSet<DismissedRecommendation> DismissedRecommendations => Set<DismissedRecommendation>();

    public DbSet<SeriesConflict> SeriesConflicts => Set<SeriesConflict>();

    public DbSet<MetadataProposal> MetadataProposals => Set<MetadataProposal>();

    public DbSet<SeriesCredit> SeriesCredits => Set<SeriesCredit>();

    public DbSet<SeriesTag> SeriesTagRows => Set<SeriesTag>();

    public DbSet<IssueFieldOverride> IssueFieldOverrides => Set<IssueFieldOverride>();

    public DbSet<IssueMetadataSnapshot> IssueMetadataSnapshots => Set<IssueMetadataSnapshot>();

    public DbSet<MediaRelation> MediaRelations => Set<MediaRelation>();

    public DbSet<RelationEvidence> RelationEvidence => Set<RelationEvidence>();

    public DbSet<Continuity> Continuities => Set<Continuity>();

    public DbSet<ContinuityMembership> ContinuityMemberships => Set<ContinuityMembership>();

    public DbSet<StoryEvent> StoryEvents => Set<StoryEvent>();
    public DbSet<StoryEventTag> StoryEventTags => Set<StoryEventTag>();
    public DbSet<StoryEventTypeAssignment> StoryEventTypeAssignments => Set<StoryEventTypeAssignment>();

    public DbSet<EventMembership> EventMemberships => Set<EventMembership>();

    public DbSet<EventRelation> EventRelations => Set<EventRelation>();

    public DbSet<EventRelationEvidence> EventRelationEvidence => Set<EventRelationEvidence>();

    public DbSet<EventSuggestionDismissal> EventSuggestionDismissals => Set<EventSuggestionDismissal>();

    public DbSet<StoryEventAlias> StoryEventAliases => Set<StoryEventAlias>();

    public DbSet<StoryEventDuplicateDismissal> StoryEventDuplicateDismissals => Set<StoryEventDuplicateDismissal>();

    public DbSet<EventRelationDismissal> EventRelationDismissals => Set<EventRelationDismissal>();

    public DbSet<EventOrderEvidence> EventOrderEvidence => Set<EventOrderEvidence>();

    public DbSet<EventOrderOverlapNote> EventOrderOverlapNotes => Set<EventOrderOverlapNote>();

    public DbSet<SeriesRelationDismissal> SeriesRelationDismissals => Set<SeriesRelationDismissal>();

    public DbSet<StoryEventCandidateDismissal> StoryEventCandidateDismissals => Set<StoryEventCandidateDismissal>();

    public DbSet<StoryEventVerificationNegativeCache> StoryEventVerificationNegativeCaches => Set<StoryEventVerificationNegativeCache>();

    public DbSet<ContinuitySuggestionDismissal> ContinuitySuggestionDismissals => Set<ContinuitySuggestionDismissal>();

    public DbSet<ContinuityFandomSuggestionDismissal> ContinuityFandomSuggestionDismissals => Set<ContinuityFandomSuggestionDismissal>();
    public DbSet<ContinuityMetronSuggestionDismissal> ContinuityMetronSuggestionDismissals => Set<ContinuityMetronSuggestionDismissal>();

    public DbSet<ContinuityCharacterLookupNegativeCache> ContinuityCharacterLookupNegativeCaches => Set<ContinuityCharacterLookupNegativeCache>();

    public DbSet<Character> Characters => Set<Character>();

    public DbSet<CharacterAppearance> CharacterAppearances => Set<CharacterAppearance>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<TeamAppearance> TeamAppearances => Set<TeamAppearance>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<LocationAppearance> LocationAppearances => Set<LocationAppearance>();

    public DbSet<Creator> Creators => Set<Creator>();

    public DbSet<CreatorCredit> CreatorCredits => Set<CreatorCredit>();

    public DbSet<Publisher> Publishers => Set<Publisher>();

    public DbSet<ComicMetadataExternalId> ComicMetadataExternalIds => Set<ComicMetadataExternalId>();
    public DbSet<IssueUniverseEvidence> IssueUniverseEvidence => Set<IssueUniverseEvidence>();
    public DbSet<IssueProviderStoryArcEvidence> IssueProviderStoryArcEvidence => Set<IssueProviderStoryArcEvidence>();
    public DbSet<ContinuityUniverseLinkDismissal> ContinuityUniverseLinkDismissals => Set<ContinuityUniverseLinkDismissal>();
    public DbSet<ContinuityUniverseAutoLink> ContinuityUniverseAutoLinks => Set<ContinuityUniverseAutoLink>();
    public DbSet<AccountSyncLink> AccountSyncLinks => Set<AccountSyncLink>();

    public DbSet<EntityPageState> EntityPageStates => Set<EntityPageState>();

    public DbSet<EntityAlias> EntityAliases => Set<EntityAlias>();

    public DbSet<EntityFact> EntityFacts => Set<EntityFact>();

    public DbSet<EntityRelatedList> EntityRelatedLists => Set<EntityRelatedList>();

    public DbSet<EntityRelatedPage> EntityRelatedPages => Set<EntityRelatedPage>();

    public DbSet<EntityRelatedItem> EntityRelatedItems => Set<EntityRelatedItem>();

    public DbSet<EntityCatalogIssue> EntityCatalogIssues => Set<EntityCatalogIssue>();

    public DbSet<MetronSyncLink> MetronSyncLinks => Set<MetronSyncLink>();

    public DbSet<SeriesAssociation> SeriesAssociations => Set<SeriesAssociation>();

    public DbSet<IssueVariantCover> IssueVariantCovers => Set<IssueVariantCover>();

    public DbSet<ExternalMediaId> ExternalMediaIds => Set<ExternalMediaId>();

    public DbSet<ExternalMediaRelation> ExternalMediaRelations => Set<ExternalMediaRelation>();

    public DbSet<RemoteSource> RemoteSources => Set<RemoteSource>();

    public bool IncludeRemote { get; set; }

    public DbSet<ExternalMetadataSnapshot> ExternalMetadataSnapshots => Set<ExternalMetadataSnapshot>();

    public DbSet<ExternalRating> ExternalRatings => Set<ExternalRating>();

    public DbSet<CollectionContent> CollectionContents => Set<CollectionContent>();

    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    public DbSet<ProviderCredential> ProviderCredentials => Set<ProviderCredential>();
    public DbSet<WatchedSeries> WatchedSeries => Set<WatchedSeries>();
    public DbSet<CatalogIssue> CatalogIssues => Set<CatalogIssue>();
    public DbSet<PullListRelease> PullListReleases => Set<PullListRelease>();
    public DbSet<ReleaseSeriesInfo> ReleaseSeries => Set<ReleaseSeriesInfo>();
    public DbSet<WantedIssue> WantedIssues => Set<WantedIssue>();
    public DbSet<ReleaseCandidate> ReleaseCandidates => Set<ReleaseCandidate>();
    public DbSet<AcquisitionSettings> AcquisitionSettings => Set<AcquisitionSettings>();
    public DbSet<ReleaseBlocklist> ReleaseBlocklist => Set<ReleaseBlocklist>();
    public DbSet<Paperbunkr.Data.Organizing.OrganizerProfile> OrganizerProfiles => Set<Paperbunkr.Data.Organizing.OrganizerProfile>();
    public DbSet<Paperbunkr.Data.Organizing.OrganizeBatch> OrganizeBatches => Set<Paperbunkr.Data.Organizing.OrganizeBatch>();
    public DbSet<Paperbunkr.Data.Organizing.OrganizeMove> OrganizeMoves => Set<Paperbunkr.Data.Organizing.OrganizeMove>();
    public DbSet<Paperbunkr.Data.ComicVine.Scraping.ScrapeSettingsRow> ScrapeSettingsRows => Set<Paperbunkr.Data.ComicVine.Scraping.ScrapeSettingsRow>();
    public DbSet<Paperbunkr.Data.ComicVine.Scraping.ComicVineMatchMemoryEntry> ComicVineMatchMemories => Set<Paperbunkr.Data.ComicVine.Scraping.ComicVineMatchMemoryEntry>();

    public DbSet<VirtualTagDefinition> VirtualTagDefinitions => Set<VirtualTagDefinition>();

    public DbSet<WatchedFolder> WatchedFolders => Set<WatchedFolder>();

    public DbSet<KeyBinding> KeyBindings => Set<KeyBinding>();

    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<ListLayout> ListLayouts => Set<ListLayout>();
    public DbSet<ListLayoutAssignment> ListLayoutAssignments => Set<ListLayoutAssignment>();

    public DbSet<BookSeries> BookSeries => Set<BookSeries>();

    public DbSet<Book> Books => Set<Book>();

    public DbSet<BookBookmark> BookBookmarks => Set<BookBookmark>();
    public DbSet<BookTag> BookTags => Set<BookTag>();
    public DbSet<BookFieldSource> BookFieldSources => Set<BookFieldSource>();

    public DbSet<BookHighlight> BookHighlights => Set<BookHighlight>();

    public DbSet<BookAnnotationImage> BookAnnotationImages => Set<BookAnnotationImage>();

    public DbSet<BookFolder> BookFolders => Set<BookFolder>();

    public DbSet<OpdsCatalog> OpdsCatalogs => Set<OpdsCatalog>();

    public DbSet<OpdsDownload> OpdsDownloads => Set<OpdsDownload>();

    public DbSet<OpdsDownloadJob> OpdsDownloadJobs => Set<OpdsDownloadJob>();

    public DbSet<OpdsStreamProgress> OpdsStreamProgresses => Set<OpdsStreamProgress>();

    public DbSet<PluginCommandState> PluginCommandStates => Set<PluginCommandState>();

    public DbSet<PluginSettingState> PluginSettingStates => Set<PluginSettingState>();

    public DbSet<ActivityRun> ActivityRuns => Set<ActivityRun>();

    public DbSet<ReadingEvent> ReadingEvents => Set<ReadingEvent>();

    public DbSet<LibrarySnapshot> LibrarySnapshots => Set<LibrarySnapshot>();

    public DbSet<ReadingGoal> ReadingGoals => Set<ReadingGoal>();

    public DbSet<ReadingGoalScope> ReadingGoalScopes => Set<ReadingGoalScope>();

    public DbSet<SeriesActivityEvent> SeriesActivityEvents => Set<SeriesActivityEvent>();

    public DbSet<ScheduledTaskState> ScheduledTaskStates => Set<ScheduledTaskState>();

    public DbSet<RemovedLibraryEntry> RemovedLibraryEntries => Set<RemovedLibraryEntry>();

    public DbSet<RemovedFilePath> RemovedFilePaths => Set<RemovedFilePath>();

    public PaperbunkrDbContext(DbContextOptions<PaperbunkrDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.AddInterceptors(DataChangeStamp.Interceptors);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareEventMetadataWrites();
        QueueReadingListTagRefresh();
        AnnounceUnmanagedReadingListWrites();
        AnnounceSeriesStatusChanges();
        StageMangaReclassifyRestores();
        QueueSeriesRatingRecompute();

        const int maxAttempts = 3;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                int written = base.SaveChanges(acceptAllChangesOnSuccess);
                RunAfterSaveActions();
                return written;
            }
            catch (DbUpdateException ex) when (attempt < maxAttempts && IsTransientLockError(ex))
            {
                Thread.Sleep(attempt * 150);
            }
        }
    }

    private void StageMangaReclassifyRestores()
    {
        var leaving = Metadata.Manga.MangaReclassify.FindLeavingManga(this);
        if (leaving.Count == 0)
        {
            return;
        }

        var creditIssueIds = Metadata.Manga.MangaReclassify.StageRestore(this, leaving);
        if (creditIssueIds.Count > 0)
        {
            RunAfterSave(() =>
            {
                foreach (int id in creditIssueIds)
                {
                    Metadata.CreatorResolver.SyncFromIssue(this, id);
                }
            });
        }
    }

    private void QueueSeriesRatingRecompute()
    {
        HashSet<int>? seriesIds = null;
        foreach (var entry in ChangeTracker.Entries<Issue>())
        {
            var rating = entry.Property(i => i.Rating);
            var series = entry.Property(i => i.SeriesId);
            switch (entry.State)
            {
                case EntityState.Added when entry.Entity.Rating is > 0:
                    (seriesIds ??= new()).Add(entry.Entity.SeriesId);
                    break;
                case EntityState.Deleted when rating.OriginalValue is > 0:
                    (seriesIds ??= new()).Add(series.OriginalValue);
                    break;
                case EntityState.Modified when (rating.IsModified && rating.OriginalValue != rating.CurrentValue)
                                               || (series.IsModified && series.OriginalValue != series.CurrentValue && (rating.CurrentValue is > 0 || rating.OriginalValue is > 0)):
                    (seriesIds ??= new()).Add(series.CurrentValue);
                    (seriesIds ??= new()).Add(series.OriginalValue);
                    break;
            }
        }

        if (seriesIds is null)
        {
            return;
        }

        var addedIssues = ChangeTracker.Entries<Issue>().Where(e => e.State == EntityState.Added && e.Entity.Rating is > 0).Select(e => e.Entity).ToList();
        RunAfterSave(() =>
        {
            seriesIds.UnionWith(addedIssues.Select(i => i.SeriesId));
            seriesIds.RemoveWhere(id => id <= 0);
            Metadata.SeriesRatingResolver.Apply(this, seriesIds);
        });
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareEventMetadataWrites();
        QueueReadingListTagRefresh();
        AnnounceUnmanagedReadingListWrites();
        AnnounceSeriesStatusChanges();
        StageMangaReclassifyRestores();
        QueueSeriesRatingRecompute();
        int written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        RunAfterSaveActions();
        return written;
    }

    private List<Action>? _afterSaveActions;

    private void QueueReadingListTagRefresh()
    {
        ChangeTracker.DetectChanges();
        var listIds = new HashSet<int>();
        var issueIds = new HashSet<int>();
        var newLists = new List<ReadingList>();
        bool metadataChanged = false;

        foreach (var entry in ChangeTracker.Entries<ReadingList>())
        {
            if (entry.State == EntityState.Added)
            {
                newLists.Add(entry.Entity);
            }
            else if (entry.State == EntityState.Modified &&
                     new[] { nameof(ReadingList.Source), nameof(ReadingList.Type), nameof(ReadingList.StoryEventId), nameof(ReadingList.ContinuityId) }
                         .Any(property => entry.Property(property).IsModified))
            {
                listIds.Add(entry.Entity.Id);
            }
        }

        foreach (var entry in ChangeTracker.Entries<ReadingListItem>())
        {
            bool membershipChanged = entry.State is EntityState.Added or EntityState.Deleted
                || (entry.State == EntityState.Modified &&
                    (entry.Property(item => item.ReadingListId).IsModified || entry.Property(item => item.IssueId).IsModified));
            if (membershipChanged)
            {
                if (entry.Entity.ReadingListId > 0)
                {
                    listIds.Add(entry.Entity.ReadingListId);
                }

                if (entry.State is EntityState.Deleted or EntityState.Modified && entry.Property(item => item.ReadingListId).OriginalValue > 0)
                {
                    listIds.Add(entry.Property(item => item.ReadingListId).OriginalValue);
                }

                if (entry.Entity.IssueId > 0)
                {
                    issueIds.Add(entry.Entity.IssueId);
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<IssueTag>())
        {
            bool tagIdentityChanged = entry.State is EntityState.Added or EntityState.Deleted
                || (entry.State == EntityState.Modified && new[] { nameof(IssueTag.Value), nameof(IssueTag.Category), nameof(IssueTag.Field) }
                    .Any(property => entry.Property(property).IsModified));
            if (!tagIdentityChanged)
            {
                continue;
            }

            issueIds.Add(entry.State == EntityState.Deleted ? entry.Property(tag => tag.IssueId).OriginalValue : entry.Entity.IssueId);
        }

        foreach (var entry in ChangeTracker.Entries<ReadingListTag>())
        {
            if (entry.Entity.Origin == ReadingListTagOrigin.User && entry.State is EntityState.Added or EntityState.Deleted)
            {
                int listId = entry.State == EntityState.Deleted
                    ? entry.Property(tag => tag.ReadingListId).OriginalValue
                    : entry.Entity.ReadingListId;
                if (listId > 0)
                {
                    listIds.Add(listId);
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<StoryEvent>())
        {
            if (entry.State == EntityState.Modified && entry.Property(eventRow => eventRow.Name).IsModified)
            {
                metadataChanged = true;
                listIds.UnionWith(ReadingLists.Where(list => list.StoryEventId == entry.Entity.Id).Select(list => list.Id));
            }
        }

        foreach (var entry in ChangeTracker.Entries<Continuity>())
        {
            if (entry.State == EntityState.Modified && entry.Property(continuity => continuity.Name).IsModified)
            {
                metadataChanged = true;
                listIds.UnionWith(ReadingLists.Where(list => list.ContinuityId == entry.Entity.Id).Select(list => list.Id));
            }
        }

        if (issueIds.Count > 0)
        {
            listIds.UnionWith(ReadingListItems.Where(item => issueIds.Contains(item.IssueId)).Select(item => item.ReadingListId));
        }

        if (listIds.Count == 0 && newLists.Count == 0 && !metadataChanged)
        {
            return;
        }

        RunAfterSave(() => global::Paperbunkr.Data.ReadingLists.ReadingListTagReconciler.Reconcile(this,
            listIds.Concat(newLists.Select(list => list.Id)).Where(id => id > 0).Distinct().ToArray()));
    }

    public void RunAfterSave(Action action) => (_afterSaveActions ??= new List<Action>()).Add(action);

    private void AnnounceSeriesStatusChanges()
    {
        List<(Series Series, SeriesStatus Old, SeriesStatus New)>? changes = null;
        foreach (var entry in ChangeTracker.Entries<Series>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            var status = entry.Property(s => s.Status);
            if (status.IsModified && status.OriginalValue != status.CurrentValue)
            {
                (changes ??= new()).Add((entry.Entity, status.OriginalValue, status.CurrentValue));
            }
        }

        if (changes is null)
        {
            return;
        }

        var hub = Events.LibraryEvents.Default;
        foreach (var (series, oldStatus, newStatus) in changes)
        {
            SeriesActivityLog.Record(this, series.Id, SeriesActivityEventKind.StatusChanged, $"Status changed from {oldStatus} to {newStatus}");
            RunAfterSave(() => hub.Raise(new Events.SeriesStatusChangedEvent(series.Id, series.Name, oldStatus, newStatus)));
        }
    }


    private HashSet<int>? _managedListIds;
    private HashSet<ReadingList>? _managedLists;

    internal void MarkReadingListManaged(ReadingList list)
    {
        (_managedLists ??= new HashSet<ReadingList>(ReferenceEqualityComparer.Instance)).Add(list);
        if (list.Id != 0)
        {
            (_managedListIds ??= new HashSet<int>()).Add(list.Id);
        }
    }

    internal void MarkReadingListManaged(int listId) => (_managedListIds ??= new HashSet<int>()).Add(listId);

    private void AnnounceUnmanagedReadingListWrites()
    {
        List<(ReadingList? List, int ListId, ReadingListItem Item, bool Added)>? changes = null;
        foreach (var entry in ChangeTracker.Entries<ReadingListItem>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Deleted))
            {
                continue;
            }

            ReadingListItem item = entry.Entity;
            ReadingList? list = item.ReadingList;
            int listId = list is { Id: not 0 } ? list.Id : item.ReadingListId;
            bool covered = (list is not null && _managedLists?.Contains(list) == true)
                           || (listId != 0 && _managedListIds?.Contains(listId) == true);
            if (!covered)
            {
                (changes ??= new()).Add((list, listId, item, entry.State == EntityState.Added));
            }
        }

        if (changes is null)
        {
            return;
        }

        var hub = Events.LibraryEvents.Default;
        foreach (var group in changes.GroupBy(c => (object)c.List! ?? c.ListId, ReferenceOrValueComparer.Instance))
        {
            ReadingList? list = group.First().List;
            int listId = group.First().ListId;
            var added = group.Where(c => c.Added).Select(c => c.Item.IssueId).ToList();
            var removed = group.Where(c => !c.Added).Select(c => c.Item.IssueId).ToList();
            var kind = (added.Count > 0 ? Events.ReadingListChangeKind.Added : Events.ReadingListChangeKind.None)
                       | (removed.Count > 0 ? Events.ReadingListChangeKind.Removed : Events.ReadingListChangeKind.None);

            string name = list?.Name
                          ?? ReadingLists.AsNoTracking().Where(l => l.Id == listId).Select(l => l.Name).FirstOrDefault()
                          ?? string.Empty;

            RunAfterSave(() =>
            {
                int finalId = list is { Id: not 0 } ? list.Id : listId;
                hub.Raise(new Events.ReadingListChangedEvent(finalId, list?.Name ?? name, kind, added, removed));
                hub.RaiseManagerBypassed(
                    $"Reading list '{list?.Name ?? name}' (id {finalId}) changed without going through ReadingListManager: "
                    + $"{added.Count} added, {removed.Count} removed. The context announced it; new code should call ReadingListManager.");
            });
        }
    }

    private sealed class ReferenceOrValueComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceOrValueComparer Instance = new();

        public new bool Equals(object? x, object? y) => x is int a && y is int b ? a == b : ReferenceEquals(x, y);

        public int GetHashCode(object obj) => obj is int i ? i : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }

    private void RunAfterSaveActions()
    {
        _managedListIds = null;
        _managedLists = null;

        if (_afterSaveActions is not { Count: > 0 } pending)
        {
            return;
        }

        _afterSaveActions = null;
        foreach (Action action in pending)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
            }
        }
    }

    public static bool IsTransientLockError(DbUpdateException ex) =>
        ex.InnerException is SqliteException { SqliteErrorCode: 5 or 6 };

    public AcquisitionSettings GetOrCreateAcquisitionSettings()
    {
        var settings = AcquisitionSettings.FirstOrDefault(a => a.Id == 1);
        if (settings is null)
        {
            settings = new AcquisitionSettings();
            AcquisitionSettings.Add(settings);
            SaveChanges();
        }

        return settings;
    }

    public AppSettings GetOrCreateAppSettings()
    {
        var settings = AppSettings.FirstOrDefault(a => a.Id == 1);
        if (settings is null)
        {
            settings = new AppSettings();
            AppSettings.Add(settings);
            SaveChanges();
        }

        return settings;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ConfigureEventMetadata(modelBuilder);
        ConfigureEventArcSnapshots(modelBuilder);

        modelBuilder.Entity<WatchedSeries>(builder =>
        {
            builder.HasKey(w => w.Id);
            builder.Property(w => w.Name).IsRequired().HasMaxLength(256);
            builder.Property(w => w.Publisher).HasMaxLength(256);
            builder.Property(w => w.StopAfterIssue).HasMaxLength(64);
            builder.Property(w => w.PausedReason).HasConversion<int>();
            builder.HasIndex(w => new { w.Provider, w.ExternalVolumeId }).IsUnique();
            builder.Property(w => w.Provider).HasConversion<int>().HasDefaultValue(ComicProvider.ComicVine);
            builder.HasOne(w => w.Series).WithMany().HasForeignKey(w => w.SeriesId).OnDelete(DeleteBehavior.SetNull);
            builder.HasMany(w => w.Catalog).WithOne(c => c.WatchedSeries).HasForeignKey(c => c.WatchedSeriesId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(w => w.WantedIssues).WithOne(i => i.WatchedSeries).HasForeignKey(i => i.WatchedSeriesId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CatalogIssue>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.IssueNumber).IsRequired().HasMaxLength(64);
            builder.HasIndex(c => new { c.Provider, c.ExternalIssueId }).IsUnique();
            builder.Property(c => c.Provider).HasConversion<int>().HasDefaultValue(ComicProvider.ComicVine);
            builder.HasIndex(c => c.WatchedSeriesId);
        });

        modelBuilder.Entity<PullListRelease>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.IssueNumber).IsRequired().HasMaxLength(64);
            builder.Property(r => r.SeriesName).IsRequired().HasMaxLength(300);
            builder.Property(r => r.Provider).HasConversion<int>();
            builder.HasIndex(r => new { r.Provider, r.ExternalIssueId }).IsUnique();
            builder.HasIndex(r => r.StoreDate);
            builder.Property(r => r.PriceCurrency).HasMaxLength(8);
        });

        modelBuilder.Entity<ReleaseSeriesInfo>(builder =>
        {
            builder.ToTable("ReleaseSeries");
            builder.HasKey(m => new { m.Provider, m.SeriesId });
            builder.Property(m => m.Provider).HasConversion<int>();
            builder.Property(m => m.SeriesId).ValueGeneratedNever();
            builder.Property(m => m.Name).IsRequired().HasMaxLength(300);
            builder.Property(m => m.SeriesType).HasMaxLength(64);
            builder.Property(m => m.Status).HasMaxLength(64);
        });

        modelBuilder.Entity<WantedIssue>(builder =>
        {
            builder.HasKey(i => i.Id);
            builder.Property(i => i.IssueNumber).IsRequired().HasMaxLength(64);
            builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.TorrentHash).HasMaxLength(64);
            builder.HasIndex(i => new { i.Provider, i.ExternalIssueId }).IsUnique();
            builder.Property(i => i.Provider).HasConversion<int>().HasDefaultValue(ComicProvider.ComicVine);
            builder.HasIndex(i => i.Status);
            builder.HasOne(i => i.Issue).WithMany().HasForeignKey(i => i.IssueId).OnDelete(DeleteBehavior.SetNull);
            builder.HasMany(i => i.Candidates).WithOne(c => c.WantedIssue).HasForeignKey(c => c.WantedIssueId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReleaseCandidate>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Title).IsRequired();
            builder.Property(c => c.DownloadUrl).IsRequired();
            builder.HasIndex(c => c.WantedIssueId);
        });

        modelBuilder.Entity<Paperbunkr.Data.Organizing.OrganizerProfile>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Mode).HasConversion<int>();
            builder.Property(p => p.AutomationCollisionPolicy).HasConversion<int>();
            builder.Ignore(p => p.MonthNames);
            builder.Ignore(p => p.EmptyData);
            builder.Ignore(p => p.FailedFields);
            builder.Ignore(p => p.ExcludeFolders);
        });

        modelBuilder.Entity<Paperbunkr.Data.Organizing.OrganizeBatch>(builder =>
        {
            builder.HasKey(b => b.Id);
            builder.HasMany(b => b.Moves).WithOne(m => m.Batch).HasForeignKey(m => m.BatchId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Paperbunkr.Data.Organizing.OrganizeMove>(builder =>
        {
            builder.HasKey(m => m.Id);
            builder.HasIndex(m => m.BatchId);
        });

        modelBuilder.Entity<Paperbunkr.Data.ComicVine.Scraping.ScrapeSettingsRow>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<Paperbunkr.Data.ComicVine.Scraping.ComicVineMatchMemoryEntry>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.HasIndex(e => new { e.Provider, e.SearchKey, e.ChosenVolumeId }).IsUnique();
            builder.Property(e => e.Provider).HasConversion<int>().HasDefaultValue(ComicProvider.ComicVine);
        });

        modelBuilder.Entity<AcquisitionSettings>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.Property(a => a.Id).ValueGeneratedNever();
            builder.Property(a => a.RenameTemplate).HasDefaultValue(Entities.AcquisitionSettings.LegacyDefaultRenameTemplate);
            builder.Property(a => a.RenameTemplateGrammar).HasConversion<int>().HasDefaultValue(TemplateGrammar.Import);
            builder.Property(a => a.ScrapeOnImport).HasDefaultValue(true);
            builder.Property(a => a.AutoGrabMinScore).HasDefaultValue(20);
            builder.Property(a => a.WriteComicInfo).HasDefaultValue(true);
        });

        modelBuilder.Entity<ReleaseBlocklist>(builder =>
        {
            builder.HasKey(b => b.Id);
            builder.Property(b => b.ReleaseName).IsRequired();
            builder.Property(b => b.TorrentHash).HasMaxLength(64);
            builder.Property(b => b.Reason).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(b => b.TorrentHash);
        });

        modelBuilder.Entity<Series>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Name).IsRequired();
            builder.Property(s => s.CustomCoverPath).HasMaxLength(128);
            builder.Property(s => s.GcdMatchSource).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(s => s.GcdSeriesId);
            builder.Property(s => s.ContentType).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.ReadingMode).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.ContentTypeSource).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(ContentTypeSource.Unset)
                .HasSentinel(ContentTypeSource.Unset);
            builder.Property(s => s.ContentTypeCheck).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(ContentTypeCheck.None)
                .HasSentinel(ContentTypeCheck.None);
            builder.Property(s => s.PreviousContentType).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.PreviousReadingMode).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.ContentTypeSuggestion).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.PageLayoutMode).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.PageFitModeOverride).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(SeriesStatus.Unknown)
                .HasSentinel(SeriesStatus.Unknown);

            builder.Property(s => s.ReadingStatus).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(ReadingStatus.Unknown)
                .HasSentinel(ReadingStatus.Unknown);
            builder.Ignore(s => s.IsComplete);

            builder.HasIndex(s => s.Name);

            builder.HasMany(s => s.Issues)
                .WithOne(i => i.Series)
                .HasForeignKey(i => i.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(s => s.TrackingLinks)
                .WithOne(t => t.Series)
                .HasForeignKey(t => t.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(s => s.Titles)
                .WithOne(t => t.Series)
                .HasForeignKey(t => t.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(s => s.CoverIssue)
                .WithMany()
                .HasForeignKey(s => s.CoverIssueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(s => s.CollectionItems)
                .WithOne(ci => ci.Series)
                .HasForeignKey(ci => ci.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);


            builder.HasMany(s => s.MetadataProposals)
                .WithOne(mp => mp.Series)
                .HasForeignKey(mp => mp.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Issue>(builder =>
        {
            builder.HasKey(i => i.Id);
            builder.Property(i => i.PreferredCoverPageNumber);
            builder.HasIndex(i => i.GcdIssueId);
            builder.Property(i => i.ReadingModeOverride).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.PageFitModeOverride).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.PageLayoutModeOverride).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.ColorMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(ColorMode.Unknown)
                .HasSentinel(ColorMode.Unknown);
            builder.HasIndex(i => i.SeriesId);
            builder.HasIndex(i => i.FilePath);

            builder.HasMany(i => i.CustomValues)
                .WithOne(cv => cv.Issue)
                .HasForeignKey(cv => cv.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(i => i.Bookmarks)
                .WithOne(bm => bm.Issue)
                .HasForeignKey(bm => bm.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(i => i.Tags)
                .WithOne(t => t.Issue)
                .HasForeignKey(t => t.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(i => i.MetadataProposals)
                .WithOne(mp => mp.Issue)
                .HasForeignKey(mp => mp.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IssueBookmark>(builder =>
        {
            builder.HasKey(bm => bm.Id);
            builder.HasIndex(bm => bm.IssueId);
        });

        modelBuilder.Entity<IssuePage>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.PageType).HasConversion<string>().HasMaxLength(32);
            builder.Property(p => p.SpreadPosition).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(p => new { p.IssueId, p.PageNumber }).IsUnique();
        });

        modelBuilder.Entity<PageReport>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Reason).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(r => new { r.IssueId, r.PageNumber }).IsUnique();
        });

        modelBuilder.Entity<PageNote>(builder =>
        {
            builder.HasKey(n => n.Id);
            builder.Property(n => n.Text).HasMaxLength(PageNote.MaxTextLength);
            builder.HasIndex(n => new { n.IssueId, n.PageNumber }).IsUnique();
        });

        modelBuilder.Entity<PageClip>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.ImagePath).HasMaxLength(1024);
            builder.Property(c => c.Caption).HasMaxLength(PageClip.MaxCaptionLength);
            builder.HasIndex(c => new { c.IssueId, c.PageNumber });
        });

        modelBuilder.Entity<PageCropOverride>(builder =>
        {
            builder.HasKey(o => o.Id);
            builder.Property(o => o.Mode).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(o => new { o.IssueId, o.PageNumber }).IsUnique();
        });

        modelBuilder.Entity<AdPageHash>(builder =>
        {
            builder.HasKey(h => h.Id);
            builder.HasIndex(h => new { h.SourceIssueId, h.SourcePageNumber });
        });

        modelBuilder.Entity<PageHash>(builder =>
        {
            builder.HasKey(h => h.Id);
            builder.Property(h => h.ContentStamp).HasMaxLength(64);
            builder.HasIndex(h => new { h.IssueId, h.PageNumber }).IsUnique();
        });

        modelBuilder.Entity<AdPageProposal>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(p => new { p.IssueId, p.PageNumber }).IsUnique();
            builder.HasIndex(p => p.Status);
            builder.HasOne(p => p.MatchedAdHash).WithMany().HasForeignKey(p => p.MatchedAdHashId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<IssueTag>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Field).HasConversion<string>().HasMaxLength(32);
            builder.Property(t => t.Weight).HasConversion<string>().HasMaxLength(32);
            builder.Property(t => t.Value).IsRequired();
            builder.HasIndex(t => t.IssueId);
        });

        modelBuilder.Entity<SeriesTitle>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Value).IsRequired();
            builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(t => t.SeriesId);
        });

        modelBuilder.Entity<Collection>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired();

            builder.HasOne(c => c.IssueSmartList)
                .WithMany()
                .HasForeignKey(c => c.IssueSmartListId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(c => c.SeriesSmartList)
                .WithMany()
                .HasForeignKey(c => c.SeriesSmartListId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(c => c.NovelSmartList)
                .WithMany()
                .HasForeignKey(c => c.NovelSmartListId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CollectionItem>(builder =>
        {
            builder.HasKey(ci => ci.Id);

            builder.HasOne(ci => ci.Collection)
                .WithMany(c => c.Items)
                .HasForeignKey(ci => ci.CollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(ci => ci.Issue)
                .WithMany(i => i.CollectionItems)
                .HasForeignKey(ci => ci.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(ci => ci.Book)
                .WithMany(b => b.CollectionItems)
                .HasForeignKey(ci => ci.BookId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_CollectionItem_OneTarget",
                "((\"SeriesId\" IS NOT NULL) + (\"IssueId\" IS NOT NULL) + (\"BookId\" IS NOT NULL)) = 1"));

            builder.HasIndex(ci => new { ci.CollectionId, ci.SeriesId })
                .IsUnique()
                .HasFilter("\"SeriesId\" IS NOT NULL");
            builder.HasIndex(ci => new { ci.CollectionId, ci.IssueId })
                .IsUnique()
                .HasFilter("\"IssueId\" IS NOT NULL");
            builder.HasIndex(ci => new { ci.CollectionId, ci.BookId })
                .IsUnique()
                .HasFilter("\"BookId\" IS NOT NULL");
        });

        modelBuilder.Entity<CollectionRelation>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.RelationType).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(r => r.SourceCollectionId);
            builder.HasIndex(r => r.TargetCollectionId);

            builder.HasOne(r => r.SourceCollection)
                .WithMany()
                .HasForeignKey(r => r.SourceCollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(r => r.TargetCollection)
                .WithMany()
                .HasForeignKey(r => r.TargetCollectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrackingLink>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Service).HasConversion<string>().HasMaxLength(32);
            builder.Property(t => t.ExternalId).IsRequired();
            builder.HasIndex(t => new { t.SeriesId, t.Service, t.ExternalId }).IsUnique();
        });

        modelBuilder.Entity<TrackerPushRetry>(builder =>
        {
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => x.TrackingLinkId).IsUnique();
            builder.Property(x => x.TargetExternalId).IsRequired();
            builder.Property(x => x.State).HasConversion<int>();
            builder.HasOne(x => x.TrackingLink).WithMany().HasForeignKey(x => x.TrackingLinkId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IssueCustomValue>(builder =>
        {
            builder.HasKey(cv => cv.Id);
            builder.Property(cv => cv.Name).IsRequired();
            builder.HasIndex(cv => new { cv.IssueId, cv.Name });
        });

        modelBuilder.Entity<SmartList>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Name).IsRequired();
            builder.Property(s => s.IsPinned).HasDefaultValue(false);
            builder.Property(s => s.TargetKind).HasConversion<string>().HasMaxLength(16).HasDefaultValue(SmartListTargetKind.Issue);

            builder.HasOne(s => s.RootGroup)
                .WithOne(g => g.SmartList)
                .HasForeignKey<SmartListConditionGroup>(g => g.SmartListId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SmartListConditionGroup>(builder =>
        {
            builder.HasKey(g => g.Id);
            builder.Property(g => g.Mode).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(g => g.SmartListId);
            builder.HasIndex(g => g.ParentGroupId);

            builder.HasMany(g => g.ChildGroups)
                .WithOne(g => g.ParentGroup)
                .HasForeignKey(g => g.ParentGroupId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(g => g.Conditions)
                .WithOne(c => c.Group)
                .HasForeignKey(c => c.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SmartListCondition>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Field).HasConversion<string>().HasMaxLength(32);
            builder.Property(c => c.Operator).HasConversion<string>().HasMaxLength(32);
            builder.Property(c => c.SearchMode).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(c => c.GroupId);
        });

        modelBuilder.Entity<ReadingList>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Name).IsRequired();
            builder.Property(r => r.Type).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(ReadingListType.User)
                .HasSentinel(ReadingListType.Official);
            builder.Property(r => r.CreatedAt).HasDefaultValue(DateTime.UnixEpoch);
            builder.Property(r => r.UpdatedAt).HasDefaultValue(DateTime.UnixEpoch);

            builder.HasMany(r => r.Items)
                .WithOne(i => i.ReadingList)
                .HasForeignKey(i => i.ReadingListId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(r => r.Tags)
                .WithOne(t => t.ReadingList)
                .HasForeignKey(t => t.ReadingListId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(r => r.StoryEvent)
                .WithMany()
                .HasForeignKey(r => r.StoryEventId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(r => r.Folder)
                .WithMany()
                .HasForeignKey(r => r.FolderId)
                .OnDelete(DeleteBehavior.SetNull);
            builder.HasIndex(r => r.FolderId);

            builder.HasOne(r => r.Continuity)
                .WithMany()
                .HasForeignKey(r => r.ContinuityId)
                .OnDelete(DeleteBehavior.SetNull);
            builder.Property(r => r.ContinuityOrderKind).HasConversion<string>().HasMaxLength(32);
        });

        modelBuilder.Entity<ReadingListFolder>(builder =>
        {
            builder.HasKey(f => f.Id);
            builder.Property(f => f.Name).IsRequired();
            builder.HasOne(f => f.ParentFolder)
                .WithMany()
                .HasForeignKey(f => f.ParentFolderId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(f => f.ParentFolderId);
        });

        modelBuilder.Entity<DismissedRecommendation>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => d.SeriesId).IsUnique();
            builder.HasOne<Series>().WithMany().HasForeignKey(d => d.SeriesId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReadingListOverlapDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.ListAId, d.ListBId }).IsUnique();
            builder.HasOne<ReadingList>().WithMany().HasForeignKey(d => d.ListAId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<ReadingList>().WithMany().HasForeignKey(d => d.ListBId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HealthFindingDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.Property(d => d.Kind).IsRequired().HasMaxLength(48);
            builder.Property(d => d.Key).IsRequired().HasMaxLength(512);
            builder.HasIndex(d => new { d.Kind, d.Key }).IsUnique();
        });

        modelBuilder.Entity<ReadingListItem>(builder =>
        {
            builder.HasKey(i => i.Id);
            builder.HasIndex(i => i.ReadingListId);
            builder.Property(i => i.Role).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.RoleSource).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.RoleReason).HasMaxLength(200);
            builder.Property(i => i.SuggestedRole).HasConversion<string>().HasMaxLength(32);
            builder.Property(i => i.SuggestedReason).HasMaxLength(200);

            builder.HasOne(i => i.Issue)
                .WithMany()
                .HasForeignKey(i => i.IssueId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReadingListItemSource>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.HasOne(s => s.Item)
                .WithOne(i => i.Source)
                .HasForeignKey<ReadingListItemSource>(s => s.ReadingListItemId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(s => s.ReadingListItemId).IsUnique();
            builder.Property(s => s.Method).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.State).HasConversion<string>().HasMaxLength(32);
            builder.Property(s => s.SourceKey).HasMaxLength(64);
            builder.Property(s => s.ComicVineIssueId).HasMaxLength(32);
            builder.Property(s => s.ComicVineSeriesId).HasMaxLength(32);
            builder.Property(s => s.MetronIssueId).HasMaxLength(32);
            builder.Property(s => s.MetronSeriesId).HasMaxLength(32);
            builder.HasIndex(s => s.ComicVineIssueId);
            builder.HasIndex(s => s.MetronIssueId);
            builder.HasIndex(s => new { s.SeriesKey, s.NumberKey });
        });

        modelBuilder.Entity<ReadingListTag>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Weight).HasConversion<string>().HasMaxLength(32);
            builder.Property(t => t.Origin).HasConversion<string>().HasMaxLength(16).HasDefaultValue(ReadingListTagOrigin.User).HasSentinel(ReadingListTagOrigin.User);
            builder.Property(t => t.Value).IsRequired();
            builder.HasIndex(t => t.ReadingListId);
            builder.HasIndex(t => new { t.ReadingListId, t.GeneratedKey }).IsUnique().HasFilter("\"GeneratedKey\" IS NOT NULL");
        });

        modelBuilder.Entity<SeriesConflict>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.IncomingName).IsRequired();
            builder.Property(c => c.MatchedName).IsRequired();
            builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(c => c.Status);

            builder.HasOne(c => c.ExistingSeries)
                .WithMany()
                .HasForeignKey(c => c.ExistingSeriesId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(c => c.SeriesA)
                .WithMany()
                .HasForeignKey(c => c.SeriesAId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(c => c.SeriesB)
                .WithMany()
                .HasForeignKey(c => c.SeriesBId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SeriesCredit>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Role).IsRequired().HasMaxLength(32);
            builder.Property(c => c.Name).IsRequired();
            builder.HasOne(c => c.Series).WithMany(s => s.Credits).HasForeignKey(c => c.SeriesId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(c => c.SeriesId);
        });

        modelBuilder.Entity<SeriesTag>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Field).HasConversion<string>().HasMaxLength(32);
            builder.Property(t => t.Weight).HasConversion<string>().HasMaxLength(32);
            builder.Property(t => t.Value).IsRequired();
            builder.HasOne(t => t.Series).WithMany(s => s.SeriesTags).HasForeignKey(t => t.SeriesId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(t => t.SeriesId);
        });

        modelBuilder.Entity<IssueFieldOverride>(builder =>
        {
            builder.HasKey(o => o.Id);
            builder.Property(o => o.FieldKey).IsRequired().HasMaxLength(32);
            builder.HasOne(o => o.Issue).WithMany(i => i.FieldOverrides).HasForeignKey(o => o.IssueId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(o => new { o.IssueId, o.FieldKey }).IsUnique();
        });

        modelBuilder.Entity<IssueMetadataSnapshot>(builder =>
        {
            builder.HasKey(s => s.IssueId);
            builder.Property(s => s.IssueId).ValueGeneratedNever();
            builder.Property(s => s.FieldsJson).IsRequired();
            builder.HasOne(s => s.Issue).WithOne().HasForeignKey<IssueMetadataSnapshot>(s => s.IssueId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Issue>(builder =>
        {
            builder.Property(i => i.EmbeddedSyncState).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(EmbeddedSyncState.None)
                .HasSentinel(EmbeddedSyncState.None);
            builder.HasIndex(i => i.EmbeddedDirty);
        });

        modelBuilder.Entity<Series>(builder =>
        {
            builder.Property(s => s.EmbeddedSyncEnabled).HasDefaultValue(true);
        });

        modelBuilder.Entity<MetadataProposal>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Field).HasConversion<string>().HasMaxLength(32);
            builder.Property(p => p.Source).HasConversion<string>().HasMaxLength(32);
            builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(32);
            builder.Property(p => p.ProviderKey).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(p => p.Status);
            builder.HasIndex(p => p.SeriesId);
        });

        modelBuilder.Entity<MediaRelation>(builder =>
        {
            builder.HasKey(m => m.Id);
            builder.Property(m => m.RelationType).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(m => m.SourceSeriesId);
            builder.HasIndex(m => m.TargetSeriesId);
            builder.HasIndex(m => m.SourceCollectionId);
            builder.HasIndex(m => m.TargetCollectionId);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_MediaRelation_OneSourceTarget",
                "((\"SourceSeriesId\" IS NOT NULL) + (\"SourceCollectionId\" IS NOT NULL)) = 1"));
            builder.ToTable(t => t.HasCheckConstraint(
                "CK_MediaRelation_OneTargetTarget",
                "((\"TargetSeriesId\" IS NOT NULL) + (\"TargetCollectionId\" IS NOT NULL)) = 1"));

            builder.HasOne(m => m.SourceSeries)
                .WithMany()
                .HasForeignKey(m => m.SourceSeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(m => m.TargetSeries)
                .WithMany()
                .HasForeignKey(m => m.TargetSeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(m => m.SourceCollection)
                .WithMany()
                .HasForeignKey(m => m.SourceCollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(m => m.TargetCollection)
                .WithMany()
                .HasForeignKey(m => m.TargetCollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(m => m.Evidence)
                .WithOne(e => e.MediaRelation)
                .HasForeignKey(e => e.MediaRelationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RelationEvidence>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32);
        });

        modelBuilder.Entity<Continuity>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired();
            builder.Property(c => c.Designation).HasMaxLength(100);
            builder.HasIndex(c => c.Name);
        });

        modelBuilder.Entity<ContinuityMembership>(builder =>
        {
            builder.HasKey(m => m.Id);
            builder.HasIndex(m => new { m.ContinuityId, m.SeriesId }).IsUnique();
            builder.HasIndex(m => m.SeriesId);

            builder.HasOne(m => m.Continuity)
                .WithMany(c => c.Memberships)
                .HasForeignKey(m => m.ContinuityId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(m => m.Series)
                .WithMany(s => s.ContinuityMemberships)
                .HasForeignKey(m => m.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoryEvent>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Name).IsRequired();
            builder.HasIndex(e => e.Name);
            builder.Property(e => e.IsPinned).HasDefaultValue(false);

            builder.Property(e => e.Origin).HasConversion<string>().HasMaxLength(16);
            builder.Property(e => e.IdentityMemberKey).HasMaxLength(64);
            builder.Property(e => e.IdentityConflict).HasMaxLength(200);
            builder.Property(e => e.WikidataQid).HasMaxLength(32);
            builder.Property(e => e.CoverSource).HasConversion<string>().HasMaxLength(16).HasDefaultValue(StoryEventCoverSource.None);

            builder.HasMany(e => e.Members)
                .WithOne(m => m.StoryEvent)
                .HasForeignKey(m => m.StoryEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(e => e.Aliases)
                .WithOne(a => a.StoryEvent)
                .HasForeignKey(a => a.StoryEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(e => e.Tags).WithOne(t => t.StoryEvent).HasForeignKey(t => t.StoryEventId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(e => e.TypeAssignments).WithOne(t => t.StoryEvent).HasForeignKey(t => t.StoryEventId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoryEventTypeAssignment>(builder =>
        {
            builder.HasKey(t => new { t.StoryEventId, t.Type });
            builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(t => t.Type);
        });

        modelBuilder.Entity<StoryEventTag>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Value).IsRequired().HasMaxLength(200);
            builder.Property(t => t.Category).IsRequired().HasMaxLength(64);
            builder.Property(t => t.Weight).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(t => new { t.StoryEventId, t.Category, t.Value }).IsUnique();
        });

        modelBuilder.Entity<StoryEventAlias>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.Property(a => a.Name).IsRequired().HasMaxLength(300);
            builder.Property(a => a.Key).IsRequired().HasMaxLength(300);
            builder.Property(a => a.Source).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(a => new { a.StoryEventId, a.Key }).IsUnique();
            builder.HasIndex(a => a.Key);
        });

        modelBuilder.Entity<EventOrderEvidence>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(16);
            builder.Property(e => e.SourceId).HasMaxLength(500);
            builder.Property(e => e.SourceName).HasMaxLength(300);
            builder.Property(e => e.ListKey).HasMaxLength(16);
            builder.Property(e => e.PreviousName).HasMaxLength(300);
            builder.Property(e => e.NextName).HasMaxLength(300);
            builder.HasIndex(e => new { e.StoryEventId, e.Provider }).IsUnique();

            builder.HasOne(e => e.StoryEvent)
                .WithMany()
                .HasForeignKey(e => e.StoryEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(e => e.CbroOverlapNotes).WithOne(n => n.EventOrderEvidence)
                .HasForeignKey(n => n.EventOrderEvidenceId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EventOrderOverlapNote>(builder =>
        {
            builder.HasKey(n => n.Id);
            builder.Property(n => n.OriginalText).IsRequired().HasMaxLength(500);
            builder.Property(n => n.TargetName).IsRequired().HasMaxLength(300);
            builder.HasIndex(n => n.EventOrderEvidenceId);
        });

        modelBuilder.Entity<EventRelationDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.LowerEventId, d.HigherEventId }).IsUnique();

            builder.HasOne(d => d.LowerEvent)
                .WithMany()
                .HasForeignKey(d => d.LowerEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(d => d.HigherEvent)
                .WithMany()
                .HasForeignKey(d => d.HigherEventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SeriesRelationDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.LowerSeriesId, d.HigherSeriesId }).IsUnique();

            builder.HasOne(d => d.LowerSeries)
                .WithMany()
                .HasForeignKey(d => d.LowerSeriesId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(d => d.HigherSeries)
                .WithMany()
                .HasForeignKey(d => d.HigherSeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoryEventDuplicateDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.LowerEventId, d.HigherEventId }).IsUnique();

            builder.HasOne(d => d.LowerEvent)
                .WithMany()
                .HasForeignKey(d => d.LowerEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(d => d.HigherEvent)
                .WithMany()
                .HasForeignKey(d => d.HigherEventId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EventMembership>(builder =>
        {
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Role).HasConversion<string>().HasMaxLength(32);
            builder.Property(m => m.RoleSource).HasConversion<string>().HasMaxLength(32);
            builder.Property(m => m.RoleReason).HasMaxLength(200);
            builder.Property(m => m.SuggestedRole).HasConversion<string>().HasMaxLength(32);
            builder.Property(m => m.SuggestedReason).HasMaxLength(200);
            builder.HasIndex(m => m.StoryEventId);

            builder.HasOne(m => m.Issue)
                .WithMany()
                .HasForeignKey(m => m.IssueId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EventRelation>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.RelationType).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(r => r.SourceEventId);
            builder.HasIndex(r => r.TargetEventId);

            builder.HasOne(r => r.SourceEvent)
                .WithMany()
                .HasForeignKey(r => r.SourceEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(r => r.TargetEvent)
                .WithMany()
                .HasForeignKey(r => r.TargetEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(r => r.Evidence)
                .WithOne(e => e.EventRelation)
                .HasForeignKey(e => e.EventRelationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EventRelationEvidence>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32);
        });

        modelBuilder.Entity<EventSuggestionDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.StoryEventId, d.IssueId }).IsUnique();

            builder.HasOne(d => d.StoryEvent)
                .WithMany()
                .HasForeignKey(d => d.StoryEventId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(d => d.Issue)
                .WithMany()
                .HasForeignKey(d => d.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoryEventCandidateDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.ArcName, d.Publisher }).IsUnique();
        });

        modelBuilder.Entity<StoryEventVerificationNegativeCache>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Source).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(c => new { c.ArcName, c.Publisher, c.Source }).IsUnique();
        });

        modelBuilder.Entity<Character>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired();
            builder.HasIndex(c => c.Name);
        });

        modelBuilder.Entity<CharacterAppearance>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.HasIndex(a => new { a.CharacterId, a.IssueId }).IsUnique();
            builder.HasIndex(a => a.IssueId);

            builder.HasOne(a => a.Character)
                .WithMany(c => c.Appearances)
                .HasForeignKey(a => a.CharacterId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(a => a.Issue)
                .WithMany()
                .HasForeignKey(a => a.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Team>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Name).IsRequired();
            builder.HasIndex(t => t.Name);
        });

        modelBuilder.Entity<TeamAppearance>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.HasIndex(a => new { a.TeamId, a.IssueId }).IsUnique();
            builder.HasIndex(a => a.IssueId);

            builder.HasOne(a => a.Team)
                .WithMany(t => t.Appearances)
                .HasForeignKey(a => a.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(a => a.Issue)
                .WithMany()
                .HasForeignKey(a => a.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Location>(builder =>
        {
            builder.HasKey(l => l.Id);
            builder.Property(l => l.Name).IsRequired();
            builder.HasIndex(l => l.Name);
        });

        modelBuilder.Entity<LocationAppearance>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.HasIndex(a => new { a.LocationId, a.IssueId }).IsUnique();
            builder.HasIndex(a => a.IssueId);

            builder.HasOne(a => a.Location)
                .WithMany(l => l.Appearances)
                .HasForeignKey(a => a.LocationId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(a => a.Issue)
                .WithMany()
                .HasForeignKey(a => a.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Creator>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired();
            builder.HasIndex(c => c.Name);
        });

        modelBuilder.Entity<CreatorCredit>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.HasIndex(c => new { c.CreatorId, c.IssueId, c.Role }).IsUnique();
            builder.HasIndex(c => c.IssueId);

            builder.HasOne(c => c.Creator)
                .WithMany(cr => cr.Credits)
                .HasForeignKey(c => c.CreatorId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(c => c.Issue)
                .WithMany()
                .HasForeignKey(c => c.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Publisher>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Name).IsRequired();
            builder.HasIndex(p => p.Name);
        });

        modelBuilder.Entity<Series>(builder =>
        {
            builder.HasOne(s => s.PublisherEntity)
                .WithMany()
                .HasForeignKey(s => s.PublisherEntityId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Issue>(builder =>
        {
            builder.HasOne(i => i.PublisherEntity)
                .WithMany()
                .HasForeignKey(i => i.PublisherEntityId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<EntityPageState>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.HasIndex(e => new { e.Kind, e.EntityId }).IsUnique();
        });

        modelBuilder.Entity<EntityAlias>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Name).IsRequired();
            builder.HasIndex(e => new { e.Kind, e.Name }).IsUnique();
            builder.HasIndex(e => new { e.Kind, e.EntityId });
        });

        modelBuilder.Entity<EntityFact>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.SourceKind).HasDefaultValue(EntityFactSourceKind.ExistingLegacy);
            builder.Property(e => e.IsOriginalLanguage).HasDefaultValue(false);
            builder.HasIndex(e => new { e.Kind, e.EntityId });
            builder.HasIndex(e => new { e.Kind, e.EntityId, e.FactKind, e.SourceKind, e.Position })
                .IsUnique()
                .HasFilter("\"SourceKind\" <> 1");
            builder.HasIndex(e => new { e.Kind, e.EntityId, e.FactKind, e.SourceKind, e.SourceProvider, e.Position })
                .IsUnique()
                .HasFilter("\"SourceKind\" = 1");
        });

        modelBuilder.Entity<EntityRelatedList>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.ExternalOwnerId).IsRequired();
            builder.Property(e => e.CurrentGeneration).HasDefaultValue(0);
            builder.Property(e => e.Status).HasDefaultValue(EntityRelatedListStatus.Idle);
            builder.HasIndex(e => new { e.OwnerKind, e.OwnerId, e.Provider, e.Relation, e.ExternalOwnerId }).IsUnique();
            builder.Ignore(e => e.Pages);
            builder.Ignore(e => e.PendingPages);
            builder.Ignore(e => e.Items);
            builder.HasMany(e => e.StoredPages)
                .WithOne(e => e.List)
                .HasForeignKey(e => e.EntityRelatedListId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EntityRelatedPage>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Ignore(e => e.NoStore);
            builder.Ignore(e => e.Items);
            builder.Property(e => e.NoCache).HasDefaultValue(false);
            builder.Property(e => e.MustRevalidate).HasDefaultValue(false);
            builder.HasAlternateKey(e => new { e.EntityRelatedListId, e.Generation, e.PageNumber });
        });

        modelBuilder.Entity<EntityRelatedItem>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.ExternalId).IsRequired();
            builder.Property(e => e.Name).IsRequired();
            builder.HasIndex(e => new { e.EntityRelatedListId, e.Generation, e.Position }).IsUnique();
            builder.HasOne(e => e.Page)
                .WithMany(e => e.StoredItems)
                .HasForeignKey(e => new { e.EntityRelatedListId, e.Generation, e.PageNumber })
                .HasPrincipalKey(e => new { e.EntityRelatedListId, e.Generation, e.PageNumber })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EntityCatalogIssue>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.HasIndex(e => new { e.Kind, e.EntityId, e.Provider, e.ExternalIssueId }).IsUnique();
        });

        modelBuilder.Entity<ComicMetadataExternalId>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.HasIndex(e => new { e.EntityKind, e.EntityId, e.Provider }).IsUnique();
            builder.HasIndex(e => new { e.EntityKind, e.Provider, e.ExternalId }).IsUnique();
        });

        modelBuilder.Entity<IssueUniverseEvidence>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.ExternalUniverseId).IsRequired().HasMaxLength(64);
            builder.Property(e => e.Name).IsRequired().HasMaxLength(256);
            builder.HasIndex(e => new { e.IssueId, e.Provider, e.ExternalUniverseId }).IsUnique();
            builder.HasIndex(e => new { e.Provider, e.ExternalUniverseId });
            builder.HasOne(e => e.Issue).WithMany(i => i.ProviderUniverseEvidence)
                .HasForeignKey(e => e.IssueId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IssueProviderStoryArcEvidence>(builder =>
        {
            builder.HasIndex(e => new { e.IssueId, e.Provider, e.ExternalStoryArcId }).IsUnique();
            builder.HasIndex(e => new { e.Provider, e.ExternalStoryArcId });
            builder.Property(e => e.ExternalStoryArcId).HasMaxLength(64).IsRequired();
            builder.Property(e => e.Name).HasMaxLength(256).IsRequired();
            builder.HasOne(e => e.Issue).WithMany(i => i.ProviderStoryArcEvidence)
                .HasForeignKey(e => e.IssueId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContinuityUniverseLinkDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.Property(d => d.MetronUniverseId).IsRequired().HasMaxLength(64);
            builder.Property(d => d.VerseDbUniverseId).IsRequired().HasMaxLength(64);
            builder.HasIndex(d => new { d.MetronUniverseId, d.VerseDbUniverseId }).IsUnique();
        });

        modelBuilder.Entity<ContinuityUniverseAutoLink>(builder =>
        {
            builder.HasKey(l => l.Id);
            builder.Property(l => l.MetronUniverseId).IsRequired().HasMaxLength(64);
            builder.Property(l => l.VerseDbUniverseId).IsRequired().HasMaxLength(64);
            builder.Property(l => l.AddedSeriesIds).IsRequired();
            builder.HasIndex(l => new { l.MetronUniverseId, l.VerseDbUniverseId }).IsUnique();
        });

        modelBuilder.Entity<AccountSyncLink>(builder =>
        {
            builder.HasKey(l => l.Id);
            builder.Property(l => l.RemoteId).IsRequired().HasMaxLength(64);
            builder.HasIndex(l => new { l.Provider, l.Kind, l.LocalId }).IsUnique();
        });

        modelBuilder.Entity<MetronSyncLink>(builder =>
        {
            builder.HasKey(l => l.Id);
            builder.HasIndex(l => new { l.Kind, l.LocalId }).IsUnique();
        });

        modelBuilder.Entity<SeriesAssociation>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.HasIndex(a => new { a.SeriesId, a.Provider, a.ExternalSeriesId }).IsUnique();

            builder.HasOne(a => a.Series)
                .WithMany()
                .HasForeignKey(a => a.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IssueVariantCover>(builder =>
        {
            builder.HasKey(v => v.Id);
            builder.HasIndex(v => new { v.IssueId, v.ImageUrl }).IsUnique();

            builder.HasOne(v => v.Issue)
                .WithMany()
                .HasForeignKey(v => v.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContinuitySuggestionDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.SeriesId, d.WikidataQid }).IsUnique();

            builder.HasOne(d => d.Series)
                .WithMany()
                .HasForeignKey(d => d.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContinuityFandomSuggestionDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.SeriesId, d.FandomKey }).IsUnique();

            builder.HasOne(d => d.Series)
                .WithMany()
                .HasForeignKey(d => d.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContinuityMetronSuggestionDismissal>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.HasIndex(d => new { d.SeriesId, d.MetronUniverseId }).IsUnique();
            builder.HasOne(d => d.Series).WithMany().HasForeignKey(d => d.SeriesId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContinuityCharacterLookupNegativeCache>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.HasIndex(c => c.CharacterId).IsUnique();

            builder.HasOne(c => c.Character)
                .WithMany()
                .HasForeignKey(c => c.CharacterId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalMediaId>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32);
            builder.Property(e => e.ExternalId).IsRequired();
            builder.HasIndex(e => e.SeriesId);

            builder.HasOne(e => e.Series)
                .WithMany()
                .HasForeignKey(e => e.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalMediaRelation>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32);
            builder.Property(e => e.RelationType).HasConversion<string>().HasMaxLength(32);
            builder.Property(e => e.TargetExternalId).IsRequired();
            builder.Property(e => e.TargetTitle).IsRequired();
            builder.HasIndex(e => e.SourceSeriesId);
            builder.HasIndex(e => new { e.Provider, e.TargetExternalId });

            builder.HasOne(e => e.SourceSeries)
                .WithMany()
                .HasForeignKey(e => e.SourceSeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RemoteSource>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.InstanceId).IsRequired();
            builder.Property(e => e.DisplayName).IsRequired();
            builder.Property(e => e.Host).IsRequired();
            builder.Property(e => e.CertFingerprint).IsRequired();
            builder.HasIndex(e => e.InstanceId).IsUnique();
        });

        modelBuilder.Entity<Issue>(builder =>
        {
            builder.HasQueryFilter(i => IncludeRemote || i.RemoteSourceId == null);
            builder.HasOne(i => i.RemoteSource)
                .WithMany()
                .HasForeignKey(i => i.RemoteSourceId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(i => new { i.RemoteSourceId, i.RemoteIssueId }).IsUnique();
        });

        modelBuilder.Entity<Series>(builder =>
        {
            builder.HasQueryFilter(s => IncludeRemote || s.RemoteSourceId == null);
            builder.HasOne(s => s.RemoteSource)
                .WithMany()
                .HasForeignKey(s => s.RemoteSourceId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(s => new { s.RemoteSourceId, s.RemoteSeriesId }).IsUnique();
        });

        modelBuilder.Entity<ExternalMetadataSnapshot>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32);
            builder.Property(e => e.ExternalId).IsRequired();
            builder.Property(e => e.SchemaVersion).IsRequired();
            builder.HasIndex(e => e.SeriesId);

            builder.HasOne(e => e.Series)
                .WithMany()
                .HasForeignKey(e => e.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalRating>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Provider).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(e => e.SeriesId);

            builder.HasOne(e => e.Series)
                .WithMany()
                .HasForeignKey(e => e.SeriesId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CollectionContent>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.FromNumber).IsRequired().HasMaxLength(32);
            builder.Property(e => e.ToNumber).IsRequired().HasMaxLength(32);
            builder.Property(e => e.Source).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(e => e.IssueId);

            builder.HasOne(e => e.Issue)
                .WithMany()
                .HasForeignKey(e => e.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AppSettings>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.Property(a => a.EventMapRelayPacked).HasDefaultValue(true);
            builder.Property(a => a.EventMapProgressLine).HasDefaultValue(true);
            builder.Property(a => a.EventMapShowMissing).HasDefaultValue(false);
            builder.Property(a => a.ActiveThemeKey).IsRequired().HasDefaultValue("default");
            builder.Property(a => a.TrueBlackDark).HasDefaultValue(false);
            builder.Property(a => a.ThemeAutoMode).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(ThemeAutoMode.Off)
                .HasSentinel(ThemeAutoMode.Off);
            builder.Property(a => a.ThemeScheduledDarkHour).HasDefaultValue(20);
            builder.Property(a => a.ThemeScheduledLightHour).HasDefaultValue(7);
            builder.Property(a => a.OpenLastPage).HasDefaultValue(true);
            builder.Property(a => a.CastShowFactsRow).HasDefaultValue(true).HasSentinel(true);
            builder.Property(a => a.CastShowMissing).HasDefaultValue(true).HasSentinel(true);
            builder.Property(a => a.AutoNavigateComics).HasDefaultValue(true);
            builder.Property(a => a.BackupsToKeep).HasDefaultValue(5);
            builder.Property(a => a.AutoBackupEnabled).HasDefaultValue(true);
            builder.Property(a => a.FindRelatedSeriesAutomatically).HasDefaultValue(true);
            builder.Property(a => a.AutoBackupMinIntervalHours).HasDefaultValue(4);
            builder.Property(a => a.ReverseRtlNavigation).HasDefaultValue(true);
            builder.Property(a => a.HighQualityPageDisplay).HasDefaultValue(true);
            builder.Property(a => a.ResetZoomOnPageChange).HasDefaultValue(false);
            builder.Property(a => a.SkipDeletedPages).HasDefaultValue(true);
            builder.Property(a => a.SkipAdvertisementPages).HasDefaultValue(false);
            builder.Property(a => a.PreOpenNextIssue).HasDefaultValue(true);
            builder.Property(a => a.PagedTapZoneLayout).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(TapZoneLayout.Default)
                .HasSentinel(TapZoneLayout.Default);
            builder.Property(a => a.PagedTapZoneInvert).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(TapZoneInvert.None)
                .HasSentinel(TapZoneInvert.None);
            builder.Property(a => a.ContinuousTapZoneLayout).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(TapZoneLayout.Disabled)
                .HasSentinel(TapZoneLayout.Disabled);
            builder.Property(a => a.ContinuousTapZoneInvert).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(TapZoneInvert.None)
                .HasSentinel(TapZoneInvert.None);
            builder.Property(a => a.TapZonesForMouse).HasDefaultValue(true);
            builder.Property(a => a.ExtraMouseButtonsTurnPages).HasDefaultValue(true);
            builder.Property(a => a.GamepadEnabled).HasDefaultValue(true);
            builder.Property(a => a.GuidedViewOnOpen).HasDefaultValue(false);
            builder.Property(a => a.DefaultAutoLevels).HasDefaultValue(false);
            builder.Property(a => a.DefaultSharpen).HasDefaultValue(0);
            builder.Property(a => a.AutoCropMargins).HasDefaultValue(false);
            builder.Property(a => a.InfoPanelShowSummary).HasDefaultValue(false);
            builder.Property(a => a.SmartDoubleClickZoom).HasDefaultValue(true);
            builder.Property(a => a.ShowSessionHud).HasDefaultValue(false);
            builder.Property(a => a.BreakNudgesEnabled).HasDefaultValue(false);
            builder.Property(a => a.BreakNudgeIntervalMinutes).HasDefaultValue(20);
            builder.Property(a => a.WarmShiftEnabled).HasDefaultValue(false);
            builder.Property(a => a.WarmShiftStartMinutes).HasDefaultValue(1260);
            builder.Property(a => a.WarmShiftEndMinutes).HasDefaultValue(420);
            builder.Property(a => a.WarmShiftStrength).HasDefaultValue(40);
            builder.Property(a => a.MouseWheelSpeed).HasDefaultValue(2.0);
            builder.Property(a => a.DefaultPageFitMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(ImageFitMode.FitWidth)
                .HasSentinel(ImageFitMode.Original);
            builder.Property(a => a.DefaultAutoRotate).HasDefaultValue(false);
            builder.Property(a => a.ScheduledTaskNotificationLevel).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(ScheduledTaskNotificationLevel.OnlyFailures)
                .HasSentinel(ScheduledTaskNotificationLevel.EveryRun);
            builder.Property(a => a.PageTransitionStyle).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(PageTransitionStyle.None)
                .HasSentinel(PageTransitionStyle.None);
            builder.Property(a => a.ReaderPageFrameStyle).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(ReaderPageFrameStyle.None)
                .HasSentinel(ReaderPageFrameStyle.None);
            builder.Property(a => a.MotionPreference).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(MotionPreferenceMode.System)
                .HasSentinel(MotionPreferenceMode.System);
            builder.Property(a => a.PageTransitionDurationMs).HasDefaultValue(250);
            builder.Property(a => a.DefaultPageLayoutMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(PageLayoutMode.Single)
                .HasSentinel(PageLayoutMode.Single);
            builder.Property(a => a.MagnifierZoom).HasDefaultValue(2.0);
            builder.Property(a => a.MagnifierOpacity).HasDefaultValue(1.0);
            builder.Property(a => a.MagnifierSizePixels).HasDefaultValue(200);
            builder.Property(a => a.DefaultBrightness).HasDefaultValue(0.0);
            builder.Property(a => a.DefaultContrast).HasDefaultValue(0.0);
            builder.Property(a => a.DefaultSaturation).HasDefaultValue(0.0);
            builder.Property(a => a.DefaultGamma).HasDefaultValue(0.0);
            builder.Property(a => a.ImageBackgroundMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(ImageBackgroundMode.Color)
                .HasSentinel(ImageBackgroundMode.Auto);
            builder.Property(a => a.BackgroundColor).IsRequired().HasDefaultValue("WhiteSmoke");
            builder.Property(a => a.BackgroundTexture).HasMaxLength(64);
            builder.Property(a => a.PageMarginEnabled).HasDefaultValue(false);
            builder.Property(a => a.PageMarginPercentWidth).HasDefaultValue(0.05);
            builder.Property(a => a.ShowScrubberOverlay).HasDefaultValue(true);
            builder.Property(a => a.CheckForUpdatesOnStartup).HasDefaultValue(true);

            builder.Property(a => a.LibraryViewMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(LibraryViewMode.PosterGrid)
                .HasSentinel(LibraryViewMode.PosterGrid);
            builder.Property(a => a.LibraryGridCoverFit).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(LibraryGridCoverFit.Poster)
                .HasSentinel(LibraryGridCoverFit.Poster);
            builder.Property(a => a.LibraryLens).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(LibraryLens.All)
                .HasSentinel(LibraryLens.All);
            builder.Property(a => a.IsLibraryPreviewPanelVisible).HasDefaultValue(true);
            builder.Property(a => a.LibraryPreviewPanelWidth).HasDefaultValue(320.0);
            builder.Property(a => a.LibraryPreviewCollapsedSections).HasMaxLength(128).HasDefaultValue("story,file,details");
            builder.Property(a => a.LibraryIssueListSortField).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(IssueListSortField.Added)
                .HasSentinel(IssueListSortField.Number);
            builder.Property(a => a.LibraryIssueListSortDirection).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(SortDirection.Descending)
                .HasSentinel(SortDirection.Ascending);
            builder.Property(a => a.LibraryIssueListGroupField).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(IssueListGroupField.None)
                .HasSentinel(IssueListGroupField.None);
            builder.Property(a => a.LibraryGranularity).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(LibraryContentGranularity.Issue)
                .HasSentinel(LibraryContentGranularity.Issue);
            builder.Property(a => a.LibrarySearchMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(SearchMode.All)
                .HasSentinel(SearchMode.All);
            builder.Property(a => a.LibraryGridDensity).HasDefaultValue(1.0);
            builder.Property(a => a.LibraryShowTileTitles).HasDefaultValue(true);
            builder.Property(a => a.LibraryShowUnreadBadge).HasDefaultValue(true);
            builder.Property(a => a.LibraryShowPublisherBadge).HasDefaultValue(false);
            builder.Property(a => a.LibraryShowLanguageBadge).HasDefaultValue(false);
            builder.Property(a => a.LibraryUseLanguageIcon).HasDefaultValue(false);
            builder.Property(a => a.LibraryShowContinueReadingButton).HasDefaultValue(false);
            builder.Property(a => a.LibraryActiveContentType).HasConversion<string>().HasMaxLength(32);
            builder.Property(a => a.LibraryFilterUnreadOnly).HasDefaultValue(false);
            builder.Property(a => a.LibraryFilterMissingIssues).HasDefaultValue(false);
            builder.Property(a => a.LibraryFilterTrackedOnly).HasDefaultValue(false);

            builder.Property(a => a.BooksSortField).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BooksSortField.Title)
                .HasSentinel(BooksSortField.Title);
            builder.Property(a => a.BooksSortDirection).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(SortDirection.Ascending)
                .HasSentinel(SortDirection.Ascending);
            builder.Property(a => a.BooksActiveStatusTab).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BooksStatusTab.All)
                .HasSentinel(BooksStatusTab.All);
            builder.Property(a => a.BooksViewMode).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BooksViewMode.Grid)
                .HasSentinel(BooksViewMode.Grid);
            builder.Property(a => a.BooksGroupField).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BooksGroupField.None)
                .HasSentinel(BooksGroupField.None);

            builder.Property(a => a.AutoApplyMinConfidence).HasDefaultValue(0m);
            builder.Property(a => a.RefreshProviderDataOnComplete).HasDefaultValue(true);
            builder.Property(a => a.MetadataResolutionPolicy).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(MetadataResolutionPolicy.Automatic)
                .HasSentinel(MetadataResolutionPolicy.Automatic);
            builder.Property(a => a.RenderingBackend).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(RenderBackend.Auto)
                .HasSentinel(RenderBackend.Auto);
            builder.Property(a => a.PreferNativeOpenGl).HasDefaultValue(false);

            builder.Property(a => a.BookReaderFontSize).HasDefaultValue(17.0);
            builder.Property(a => a.BookReaderFontFamily).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BookFontFamilyOption.Serif)
                .HasSentinel(BookFontFamilyOption.Serif);
            builder.Property(a => a.BookReaderLineSpacing).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BookLineSpacingOption.Normal)
                .HasSentinel(BookLineSpacingOption.Normal);
            builder.Property(a => a.BookReaderCharacterSpacing).HasDefaultValue(0.0);
            builder.Property(a => a.BookReaderWordSpacing).HasDefaultValue(0.0);
            builder.Property(a => a.BookReaderParagraphSpacing).HasDefaultValue(10.0);
            builder.Property(a => a.BookReaderPageMargin).HasDefaultValue(40.0);
            builder.Property(a => a.BookReaderTheme).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BookTheme.MatchAppSkin)
                .HasSentinel(BookTheme.MatchAppSkin);
            builder.Property(a => a.BookReaderAutoHideChrome).HasDefaultValue(true);
            builder.Property(a => a.BookReaderJustify).HasDefaultValue(false);
            builder.Property(a => a.BookReaderHyphenate).HasDefaultValue(false);
            builder.Property(a => a.BookReaderUsePublisherStyles).HasDefaultValue(false);
            builder.Property(a => a.BookReaderCustomFont).HasMaxLength(200);
            builder.Property(a => a.BookReaderLookUpOnline).HasDefaultValue(false);
            builder.Property(a => a.OpdsDownloadFolder).HasMaxLength(1000);
            builder.Property(a => a.OpdsComicDownloadFolder).HasMaxLength(1000);
            builder.Property(a => a.BookReaderSpeechRate).HasDefaultValue(0);
            builder.Property(a => a.BookReaderSpeechVoice).HasMaxLength(200);
            builder.Property(a => a.BookReaderRulerEnabled).HasDefaultValue(false);
            builder.Property(a => a.BookReaderAutoScrollSpeed).HasDefaultValue(3);
            builder.Property(a => a.BookReaderLayout).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(BookReaderLayout.Paged)
                .HasSentinel(BookReaderLayout.Paged);
            builder.Property(a => a.BookPageWordsMin).HasDefaultValue(250);
            builder.Property(a => a.BookPageWordsMax).HasDefaultValue(300);
            builder.Property(a => a.ReaderBookLook).HasDefaultValue(true);

            builder.Property(a => a.RestoreSessionOnStartup).HasDefaultValue(true);
            builder.Property(a => a.PromptReviewOnFinish).HasDefaultValue(false);
            builder.Property(a => a.TrackerAutoOpenLinkPanel).HasDefaultValue(true);
            builder.Property(a => a.TrackerUpdateAfterReading).HasDefaultValue(true);
            builder.Property(a => a.TrackerAutoSyncFromTrackers).HasDefaultValue(false);
            builder.Property(a => a.TrackerUseSourceMetadata).HasDefaultValue(true);
            builder.Property(a => a.TrackerUpdateOnMarkRead).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(TrackerAutoUpdateMode.Always)
                .HasSentinel(TrackerAutoUpdateMode.Always);
            builder.Property(a => a.EnableDragDropImport).HasDefaultValue(true);
            builder.Property(a => a.NavRailHoverExpandEnabled).HasDefaultValue(true);

            builder.Property(a => a.AutoRemoveMissingOnScan).HasDefaultValue(false);
            builder.Property(a => a.DontReimportRemovedFiles).HasDefaultValue(false);

            builder.Property(a => a.LibraryHealthConfirmedMissingThreshold).HasDefaultValue(2);

            builder.Property(a => a.FadeInThumbnails).HasDefaultValue(true);
            builder.Property(a => a.SmoothScrolling).HasDefaultValue(true);
            builder.Property(a => a.DogEarThumbnails).HasDefaultValue(true);
            builder.Property(a => a.ShowToolTips).HasDefaultValue(false);
            builder.Property(a => a.NumericRatingThumbnails).HasDefaultValue(true);
            builder.Property(a => a.ExportedListsContainFilenames).HasDefaultValue(false);

            builder.Property(a => a.BindingSpine).HasDefaultValue(true);
            builder.Property(a => a.ProgressRing).HasDefaultValue(true);
            builder.Property(a => a.GlowTier).HasDefaultValue(2);
            builder.Property(a => a.ReadingListMosaic).HasDefaultValue(true);
            builder.Property(a => a.SplashAmbientMotion).HasDefaultValue(true);
            builder.Property(a => a.ShowSelectionCheckbox).HasDefaultValue(false);
            builder.Property(a => a.HeroBackdrop).HasDefaultValue(true);
            builder.Property(a => a.SeriesAccentColor).HasDefaultValue(false);
            builder.Property(a => a.DensityPreset).HasDefaultValue(1);
        });

        modelBuilder.Entity<VirtualTagDefinition>(builder =>
        {
            builder.HasKey(v => v.Id);
            builder.Property(v => v.Name).IsRequired();
        });

        modelBuilder.Entity<WatchedFolder>(builder =>
        {
            builder.HasKey(w => w.Id);
            builder.Property(w => w.Path).IsRequired();
            builder.HasIndex(w => w.Path).IsUnique();
        });

        modelBuilder.Entity<KeyBinding>(builder =>
        {
            builder.HasKey(k => k.Id);
            builder.Property(k => k.CommandId).IsRequired();
            builder.Property(k => k.Key).IsRequired();
            builder.HasIndex(k => new { k.CommandId, k.Key }).IsUnique();
        });

        modelBuilder.Entity<Workspace>(builder =>
        {
            builder.HasKey(w => w.Id);
            builder.Property(w => w.Screen).HasConversion<string>().HasMaxLength(16);
            builder.Property(w => w.Name).IsRequired();
            builder.Property(w => w.StateJson).IsRequired();
            builder.HasIndex(w => new { w.Screen, w.SortOrder });
        });

        modelBuilder.Entity<ListLayout>(builder =>
        {
            builder.HasKey(l => l.Id);
            builder.Property(l => l.Screen).HasConversion<string>().HasMaxLength(16);
            builder.Property(l => l.Name).IsRequired();
            builder.Property(l => l.StateJson).IsRequired();
            builder.HasIndex(l => new { l.Screen, l.Name }).IsUnique();
        });

        modelBuilder.Entity<ListLayoutAssignment>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.Property(a => a.Screen).HasConversion<string>().HasMaxLength(16);
            builder.Property(a => a.SelectionKey).IsRequired().HasMaxLength(64);
            builder.Property(a => a.StateJson).IsRequired();
            builder.HasIndex(a => new { a.Screen, a.SelectionKey }).IsUnique();
        });

        modelBuilder.Entity<BookSeries>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Name).IsRequired();
            builder.HasIndex(s => s.Name);

            builder.HasMany(s => s.Books)
                .WithOne(b => b.BookSeries)
                .HasForeignKey(b => b.BookSeriesId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Book>(builder =>
        {
            builder.HasKey(b => b.Id);
            builder.Property(b => b.Title).IsRequired();
            builder.Property(b => b.FilePath).IsRequired();
            builder.Property(b => b.Format).HasConversion<string>().HasMaxLength(32);
            builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(32).HasDefaultValue(BookReadingStatus.Unread);
            builder.Property(b => b.Subtitle);
            builder.Property(b => b.Publisher);
            builder.Property(b => b.LanguageISO).HasMaxLength(16);
            builder.Property(b => b.ISBN).HasMaxLength(32);
            builder.Property(b => b.ChapterCount).HasDefaultValue(0);

            builder.HasMany(b => b.Tags)
                .WithOne(t => t.Book)
                .HasForeignKey(t => t.BookId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(b => b.FieldSources)
                .WithOne(s => s.Book)
                .HasForeignKey(s => s.BookId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Property(b => b.CharacterCount);
            builder.HasIndex(b => b.FilePath);
            builder.Property(b => b.LastBlockId).HasMaxLength(64);

            builder.Property(b => b.FontFamilyOverride).HasConversion<string>().HasMaxLength(32);
            builder.Property(b => b.LineSpacingOverride).HasConversion<string>().HasMaxLength(32);
            builder.Property(b => b.ThemeOverride).HasConversion<string>().HasMaxLength(32);

            builder.HasMany(b => b.Bookmarks)
                .WithOne(bm => bm.Book)
                .HasForeignKey(bm => bm.BookId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(b => b.Highlights)
                .WithOne(h => h.Book)
                .HasForeignKey(h => h.BookId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(b => b.AnnotationImages)
                .WithOne(a => a.Book)
                .HasForeignKey(a => a.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BookTag>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Field).HasConversion<string>().HasMaxLength(16);
            builder.Property(t => t.Value).IsRequired().UseCollation("NOCASE");
            builder.HasIndex(t => new { t.BookId, t.Field, t.Value }).IsUnique();
            builder.HasIndex(t => t.Value);
        });

        modelBuilder.Entity<BookFieldSource>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Field).IsRequired().HasMaxLength(64);
            builder.Property(s => s.Source).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(s => new { s.BookId, s.Field }).IsUnique();
        });

        modelBuilder.Entity<BookBookmark>(builder =>
        {
            builder.HasKey(bm => bm.Id);
            builder.HasIndex(bm => bm.BookId);
            builder.Property(bm => bm.BlockId).IsRequired().HasMaxLength(64);
        });

        modelBuilder.Entity<BookHighlight>(builder =>
        {
            builder.HasKey(h => h.Id);
            builder.HasIndex(h => h.BookId);
            builder.Property(h => h.BlockId).IsRequired().HasMaxLength(64);
            builder.Property(h => h.Color).HasConversion<string>().HasMaxLength(32)
                .HasDefaultValue(BookHighlightColor.Yellow)
                .HasSentinel(BookHighlightColor.Yellow);
        });

        modelBuilder.Entity<BookAnnotationImage>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.HasIndex(a => a.BookId);
        });

        modelBuilder.Entity<BookFolder>(builder =>
        {
            builder.HasKey(f => f.Id);
            builder.Property(f => f.Path).IsRequired();
            builder.HasIndex(f => f.Path).IsUnique();
        });

        modelBuilder.Entity<OpdsCatalog>(builder =>
        {
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
            builder.Property(c => c.Url).IsRequired().HasMaxLength(2000);
            builder.Property(c => c.Username).HasMaxLength(200);
        });

        modelBuilder.Entity<OpdsDownload>(builder =>
        {
            builder.HasKey(d => d.Id);
            builder.Property(d => d.EntryId).IsRequired().HasMaxLength(2000);
            builder.Property(d => d.Title).IsRequired().HasMaxLength(500);
            builder.HasIndex(d => new { d.CatalogId, d.EntryId });
        });

        modelBuilder.Entity<OpdsDownloadJob>(builder =>
        {
            builder.HasKey(j => j.Id);
            builder.Property(j => j.EntryId).IsRequired().HasMaxLength(2000);
            builder.Property(j => j.Title).IsRequired().HasMaxLength(500);
            builder.Property(j => j.EntryJson).IsRequired();
            builder.Property(j => j.LinkHref).IsRequired().HasMaxLength(4000);
            builder.Property(j => j.LinkType).HasMaxLength(200);
            builder.Property(j => j.Target).HasConversion<string>().HasMaxLength(16);
            builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
            builder.HasIndex(j => new { j.CatalogId, j.EntryId });
            builder.HasIndex(j => new { j.Status, j.SortOrder });
        });

        modelBuilder.Entity<OpdsStreamProgress>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.Property(p => p.EntryId).IsRequired().HasMaxLength(2000);
            builder.Property(p => p.Title).HasMaxLength(500);
            builder.HasIndex(p => new { p.CatalogId, p.EntryId }).IsUnique();
        });

        modelBuilder.Entity<ActivityRun>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Kind).HasConversion<string>().HasMaxLength(32);
            builder.Property(r => r.Trigger).HasConversion<string>().HasMaxLength(32);
            builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
            builder.Property(r => r.Title).IsRequired();
            builder.Property(r => r.ResultLinkKind).HasMaxLength(32);
            builder.HasIndex(r => r.StartedUtc);
        });

        modelBuilder.Entity<ReadingEvent>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.ItemType).HasConversion<string>().HasMaxLength(16);
            builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16);
            builder.Property(e => e.Publisher).HasMaxLength(256);
            builder.Property(e => e.PrimaryGenre).HasMaxLength(128);
            builder.Property(e => e.SeriesTitle).HasMaxLength(512);
            builder.Property(e => e.ItemLabel).HasMaxLength(512);
            builder.Property(e => e.HiddenFromHistory).HasDefaultValue(false);
            builder.HasIndex(e => e.TimestampUtc);
            builder.HasIndex(e => new { e.ItemType, e.ItemId });
        });

        modelBuilder.Entity<LibrarySnapshot>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.HasIndex(s => s.SnapshotDate).IsUnique();
        });

        modelBuilder.Entity<ReadingGoalScope>(builder =>
        {
            builder.HasKey(s => s.Id);
            builder.HasOne(s => s.ReadingGoal).WithMany(g => g.Scopes).HasForeignKey(s => s.ReadingGoalId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(s => s.ReadingGoalId);
        });

        modelBuilder.Entity<SeriesActivityEvent>(builder =>
        {
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(24);
            builder.Property(e => e.Detail).HasMaxLength(512);
            builder.HasIndex(e => e.TimestampUtc);
            builder.HasIndex(e => e.SeriesId);
        });

        modelBuilder.Entity<ScheduledTaskState>(builder =>
        {
            builder.HasKey(s => s.TaskId);
            builder.Property(s => s.TaskId).HasMaxLength(64);
            builder.Property(s => s.Mode).HasConversion<string>().HasMaxLength(16)
                .HasDefaultValue(ScheduleMode.Interval)
                .HasSentinel(ScheduleMode.Interval);
            builder.Property(s => s.LastRunStatus).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<RemovedLibraryEntry>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.SeriesName).IsRequired();
            builder.Property(r => r.Reason).HasConversion<string>().HasMaxLength(32);
            builder.HasIndex(r => r.RemovedAtUtc);
        });

        modelBuilder.Entity<RemovedFilePath>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.FilePath).IsRequired();
            builder.HasIndex(r => r.FilePath).IsUnique();
        });
    }

    public static string? DatabasePathOverride { get; set; } = Environment.GetEnvironmentVariable("PAPERBUNKR_DB_PATH");

    public static string GetDefaultDatabasePath()
    {
        if (DatabasePathOverride is not null)
        {
            return DatabasePathOverride;
        }

        string dir = AppDataPaths.Root;
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "paperbunkr.db");
    }
}
