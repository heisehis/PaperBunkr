using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed partial class MetadataEntityDetailScreenViewModel
{
    private readonly Dictionary<(ComicMetadataEntityKind Kind, int Id, EntityRelationKind Relation), VerseDbRelationSection> _verseDbRelationSections = new();
    private string? _verseDbRelationOwner;

    [ObservableProperty] private IReadOnlyList<VerseDbRelationSection> _verseDbRelationSectionsForTab = Array.Empty<VerseDbRelationSection>();

    private void EnsureVerseDbRelationsForTab()
    {
        string owner = $"{Kind}:{EntityId}:{_verseDbLinkedId}";
        if (!string.Equals(owner, _verseDbRelationOwner, StringComparison.Ordinal))
        {
            _verseDbRelationSections.Clear();
            _verseDbRelationOwner = owner;
        }

        if (!EntityProfileCompletion.SupportsVerseDb(Kind) || string.IsNullOrWhiteSpace(_verseDbLinkedId))
        {
            VerseDbRelationSectionsForTab = Array.Empty<VerseDbRelationSection>();
            return;
        }

        var canonicalRelations = EntityProfileFactResolver.Resolve(Kind, _facts);
        var sections = RelationsForTab(Kind, SelectedTabId)
            .Where(spec => !((Kind == ComicMetadataEntityKind.Character && spec.Relation == EntityRelationKind.Teams && canonicalRelations.Any(fact => fact.FactKind == EntityFactKind.Team))
                || (Kind == ComicMetadataEntityKind.Team && spec.Relation == EntityRelationKind.Characters && canonicalRelations.Any(fact => fact.FactKind == EntityFactKind.Member))))
            .Select(GetOrCreateRelationSection)
            .ToList();
        VerseDbRelationSectionsForTab = sections;
        foreach (var section in sections)
        {
            bool needsRefresh = LoadStoredVerseDbRelations(section);
            if ((!section.HasLoaded || needsRefresh) && !section.IsLoading && !section.CanRetry)
                _ = LoadVerseDbRelationPage(section, firstPage: true);
        }
    }

    private VerseDbRelationSection GetOrCreateRelationSection(RelationSpec spec)
    {
        var key = (Kind, EntityId, spec.Relation);
        if (_verseDbRelationSections.TryGetValue(key, out var existing)) return existing;
        var section = new VerseDbRelationSection(spec.SectionId, spec.Title, spec.Relation, async retry =>
            await LoadVerseDbRelationPage(retry, firstPage: false));
        _verseDbRelationSections[key] = section;
        return section;
    }

    private bool LoadStoredVerseDbRelations(VerseDbRelationSection section)
    {
        using var context = _contexts();
        var stored = EntityRelatedListStore.Load(context, Kind, EntityId, ComicProvider.VerseDB,
            section.Relation, _verseDbLinkedId!);
        if (stored is null) return false;
        section.Generation = stored.PendingGeneration ?? stored.CurrentGeneration;
        section.SetStored(BuildRelationRowsForSection(context, section, stored.Items), stored.Total, stored.NextPage, stored.Status,
            stored.Status == EntityRelatedListStatus.Failed ? stored.LastError : null);
        if (stored.Status == EntityRelatedListStatus.Failed) return false;
        if (stored.Status == EntityRelatedListStatus.Loading || stored.Pages.Count == 0) return true;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return stored.Pages.Any(page => page.NoCache || page.MustRevalidate
            || page.FreshUntil is { } freshUntil && freshUntil <= now
            || page.ExpiresAt is { } expiresAt && expiresAt <= now);
    }

    private async Task LoadVerseDbRelationPage(VerseDbRelationSection section, bool firstPage)
    {
        string? externalId = _verseDbLinkedId;
        if (string.IsNullOrWhiteSpace(externalId) || section.IsLoading) return;
        bool retrying = section.CanRetry;
        int pageNumber = firstPage ? 1 : retrying ? section.FailedPageNumber
            : int.TryParse(section.NextPage, NumberStyles.Integer, CultureInfo.InvariantCulture, out int next) ? next : 0;
        if (pageNumber < 1 || (!firstPage && !section.HasMore && !section.CanRetry)) return;
        bool startsGeneration = firstPage || retrying && pageNumber == 1;

        ComicMetadataEntityKind ownerKind = Kind;
        int ownerId = EntityId;
        section.SetLoading(true);
        try
        {
            VerseDbClient client;
            using (var context = _contexts())
            {
                client = VerseDbClient.FromContext(context)
                    ?? throw new InvalidOperationException("Connect VerseDB in Preferences → Connections to load this list.");
            }
            var source = new VerseDbEntityProfileSource(client);
            VerseDbRelatedPage? result = await source.GetRelatedPageAsync(ownerKind, externalId,
                ToVerseDbRelationKind(section.Relation), pageNumber, CancellationToken.None).ConfigureAwait(false);
            if (result is null) throw new InvalidOperationException("VerseDB did not return this related list.");
            if (!IsCurrentVerseDbRelation(ownerKind, ownerId, externalId, section)) return;
            IReadOnlyList<EntityRelatedItem> dataItems = result.Items.Select((item, index) => new EntityRelatedItem
            {
                ExternalId = item.Id,
                RelatedEntityKind = item.Kind,
                Position = index,
                Name = item.Name,
                Detail = item.Detail,
                ImageUrl = item.ImageUrl,
                Url = item.Url,
                Role = item.Role,
            }).ToList();

            if (section.SessionOnly || !result.CanPersist)
            {
                IReadOnlyList<VerseDbRelationRow> rows;
                using (var context = _contexts()) rows = BuildRelationRowsForSection(context, section, dataItems);
                await _dispatch(() => section.SetSessionPage(rows, result.Total,
                    result.NextPage?.ToString(CultureInfo.InvariantCulture), result.CacheMetadata.NoStore, pageNumber)).ConfigureAwait(false);
                return;
            }

            using (var context = _contexts())
            {
                var page = new EntityRelatedPage
                {
                    PageNumber = result.Page,
                    RequestPage = result.Page.ToString(CultureInfo.InvariantCulture),
                    NextPage = result.NextPage?.ToString(CultureInfo.InvariantCulture),
                    Total = result.Total,
                    ETag = result.CacheMetadata.ETag,
                    FetchedAt = result.CacheMetadata.FetchedAt,
                    FreshUntil = result.CacheMetadata.FreshUntil,
                    ExpiresAt = result.CacheMetadata.ExpiresAt,
                    NoCache = result.CacheMetadata.NoCache,
                    MustRevalidate = result.CacheMetadata.MustRevalidate,
                    Items = dataItems,
                };
                int? generation = EntityRelatedListStore.AppendPage(context, ownerKind, ownerId, ComicProvider.VerseDB,
                    section.Relation, externalId, page, startsGeneration ? null : section.Generation);
                if (generation is not null)
                {
                    section.Generation = generation;
                    await context.SaveChangesAsync().ConfigureAwait(false);
                    if (result.NextPage is null && EntityRelatedListStore.PromoteCompleteRefresh(context, ownerKind,
                        ownerId, ComicProvider.VerseDB, section.Relation, externalId, generation.Value))
                        await context.SaveChangesAsync().ConfigureAwait(false);
                }
            }

            if (IsCurrentVerseDbRelation(ownerKind, ownerId, externalId, section))
            {
                await _dispatch(() =>
                {
                    LoadStoredVerseDbRelations(section);
                    section.SetCacheStatus(result.CacheMetadata);
                }).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            if (!section.SessionOnly && section.Generation is int generation)
            {
                using var context = _contexts();
                if (EntityRelatedListStore.FailRefresh(context, ownerKind, ownerId, ComicProvider.VerseDB,
                    section.Relation, externalId, generation, ex.Message, DateTimeOffset.UtcNow))
                    await context.SaveChangesAsync().ConfigureAwait(false);
            }
            if (IsCurrentVerseDbRelation(ownerKind, ownerId, externalId, section))
                await _dispatch(() => section.SetFailure(ex.Message, pageNumber)).ConfigureAwait(false);
        }
        finally
        {
            if (IsCurrentVerseDbRelation(ownerKind, ownerId, externalId, section))
                await _dispatch(() => section.SetLoading(false)).ConfigureAwait(false);
        }
    }

    private static VerseDbRelationKind ToVerseDbRelationKind(EntityRelationKind relation) => relation switch
    {
        EntityRelationKind.Teams => VerseDbRelationKind.Teams,
        EntityRelationKind.Characters => VerseDbRelationKind.Characters,
        EntityRelationKind.Series => VerseDbRelationKind.Series,
        EntityRelationKind.Credits => VerseDbRelationKind.Credits,
        _ => throw new ArgumentOutOfRangeException(nameof(relation)),
    };

    private bool IsCurrentVerseDbRelation(ComicMetadataEntityKind kind, int id, string externalId,
        VerseDbRelationSection section) => Kind == kind && EntityId == id
        && string.Equals(_verseDbLinkedId, externalId, StringComparison.Ordinal)
        && VerseDbRelationSectionsForTab.Contains(section);

    internal IReadOnlyList<VerseDbRelationRow> BuildRelationRows(PaperbunkrDbContext context,
        IReadOnlyList<EntityRelatedItem> items)
    {
        var linksByKind = new Dictionary<ComicMetadataEntityKind, Dictionary<string, int[]>>();
        var linkedIssueExternalIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in items.GroupBy(item => item.RelatedEntityKind))
        {
            string[] externalIds = group.Select(item => item.ExternalId).Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).ToArray();
            if (externalIds.Length == 0) continue;
            var externalLinks = context.ComicMetadataExternalIds.AsNoTracking()
                .Where(link => link.EntityKind == group.Key && link.Provider == ComicProvider.VerseDB
                    && externalIds.Contains(link.ExternalId))
                .Select(link => new { link.ExternalId, link.EntityId })
                .ToList();
            if (group.Key == ComicMetadataEntityKind.Issue)
                linkedIssueExternalIds.UnionWith(externalLinks.Select(link => link.ExternalId));
            int[] localIds = externalLinks.Select(link => link.EntityId).Distinct().ToArray();
            HashSet<int> existingIds = ExistingLocalIds(context, group.Key, localIds);
            linksByKind[group.Key] = externalLinks.Where(link => existingIds.Contains(link.EntityId))
                .GroupBy(link => link.ExternalId, StringComparer.Ordinal)
                .ToDictionary(link => link.Key, link => link.Select(row => row.EntityId).Distinct().ToArray(), StringComparer.Ordinal);
        }

        var unresolvedIssues = new List<(int Index, IssueReference Reference)>();
        for (int index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item.RelatedEntityKind != ComicMetadataEntityKind.Issue || linkedIssueExternalIds.Contains(item.ExternalId)) continue;
            if (TryIssueReference(item.Name, out IssueReference reference)) unresolvedIssues.Add((index, reference));
        }
        Dictionary<IssueReference, int[]> fallbackIssues = ResolveIssueFallbacks(context, unresolvedIssues);
        var localIdsByItem = new int?[items.Count];
        for (int index = 0; index < items.Count; index++)
        {
            var item = items[index];
            int[] matches = linksByKind.TryGetValue(item.RelatedEntityKind, out var byExternalId)
                && byExternalId.TryGetValue(item.ExternalId, out var found) ? found : Array.Empty<int>();
            if (matches.Length == 1)
            {
                localIdsByItem[index] = matches[0];
                continue;
            }
            if (matches.Length > 1 || item.RelatedEntityKind != ComicMetadataEntityKind.Issue
                || linkedIssueExternalIds.Contains(item.ExternalId) || !TryIssueReference(item.Name, out IssueReference reference)) continue;
            if (fallbackIssues.TryGetValue(reference, out int[]? candidates) && candidates.Length == 1)
                localIdsByItem[index] = candidates[0];
        }

        var issueStatus = new Dictionary<int, bool>();
        var ownedIssueIds = new HashSet<int>();
        int[] issueIds = items.Select((item, index) => (item, index))
            .Where(entry => entry.item.RelatedEntityKind == ComicMetadataEntityKind.Issue && localIdsByItem[entry.index] is not null)
            .Select(entry => localIdsByItem[entry.index]!.Value).Distinct().ToArray();
        if (issueIds.Length > 0)
        {
            var issues = context.Issues.AsNoTracking().Where(issue => issueIds.Contains(issue.Id))
                .Select(issue => new { issue.Id, issue.PageCount, issue.LastPageRead, issue.IsPlaceholder, issue.FileIsMissing }).ToList();
            foreach (var issue in issues)
            {
                if (issue.IsPlaceholder || issue.FileIsMissing) continue;
                ownedIssueIds.Add(issue.Id);
                issueStatus[issue.Id] = new Issue { PageCount = issue.PageCount, LastPageRead = issue.LastPageRead }.HasBeenRead();
            }
        }

        return items.Select((item, index) =>
        {
            int? localId = localIdsByItem[index];
            string? localStatus = localId is null ? null : item.RelatedEntityKind switch
            {
                ComicMetadataEntityKind.Issue => issueStatus.TryGetValue(localId.Value, out bool isRead)
                    ? $"In library · {(isRead ? "Read" : "Unread")}" : null,
                ComicMetadataEntityKind.Series => "Local series",
                _ => "Local profile",
            };
            ICommand? command = localId is int id
                && (item.RelatedEntityKind != ComicMetadataEntityKind.Issue || ownedIssueIds.Contains(id))
                    ? OpenRelatedLocalItem(item.RelatedEntityKind, id)
                    : null;
            return new VerseDbRelationRow(item.ExternalId, item.RelatedEntityKind, item.Name,
                item.Detail, item.ImageUrl, item.Role, localStatus, command);
        }).ToList();
    }

    internal IReadOnlyList<VerseDbRelationRow> BuildRelationRowsForSection(PaperbunkrDbContext context,
        VerseDbRelationSection section, IReadOnlyList<EntityRelatedItem> items)
    {
        var rows = BuildRelationRows(context, items);
        if (Kind != ComicMetadataEntityKind.Creator || section.Relation != EntityRelationKind.Credits || _page is null)
            return rows;

        HashSet<int> localIssueIds = _page.Appearances.Select(issue => issue.Id).ToHashSet();
        if (localIssueIds.Count == 0) return rows;

        HashSet<string> duplicateExternalIds = FindCreatorCreditDuplicates(context, items, localIssueIds);
        return duplicateExternalIds.Count == 0
            ? rows
            : rows.Where(row => row.Kind != ComicMetadataEntityKind.Issue || !duplicateExternalIds.Contains(row.ExternalId)).ToList();
    }

    private static HashSet<string> FindCreatorCreditDuplicates(PaperbunkrDbContext context,
        IReadOnlyList<EntityRelatedItem> items, HashSet<int> localIssueIds)
    {
        var issueItems = items.Select((item, index) => (item, index))
            .Where(entry => entry.item.RelatedEntityKind == ComicMetadataEntityKind.Issue).ToList();
        string[] externalIds = issueItems.Select(entry => entry.item.ExternalId)
            .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        var links = externalIds.Length == 0
            ? new List<(string ExternalId, int EntityId)>()
            : context.ComicMetadataExternalIds.AsNoTracking()
                .Where(link => link.EntityKind == ComicMetadataEntityKind.Issue
                    && link.Provider == ComicProvider.VerseDB && externalIds.Contains(link.ExternalId))
                .Select(link => new { link.ExternalId, link.EntityId }).ToList()
                .Select(link => (link.ExternalId, link.EntityId)).ToList();
        var issueIdsByExternalId = links.GroupBy(link => link.ExternalId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(link => link.EntityId).Distinct().ToArray(), StringComparer.Ordinal);
        var linkedExternalIds = issueIdsByExternalId.Keys.ToHashSet(StringComparer.Ordinal);
        var duplicates = new HashSet<string>(StringComparer.Ordinal);
        var unresolvedIssues = new List<(int Index, IssueReference Reference)>();

        foreach (var entry in issueItems)
        {
            var item = entry.item;
            if (issueIdsByExternalId.TryGetValue(item.ExternalId, out int[]? linkedIssueIds))
            {
                if (linkedIssueIds.Length == 1 && localIssueIds.Contains(linkedIssueIds[0]))
                    duplicates.Add(item.ExternalId);
                continue;
            }

            if (!linkedExternalIds.Contains(item.ExternalId) && TryIssueReference(item.Name, out IssueReference reference))
                unresolvedIssues.Add((entry.index, reference));
        }

        Dictionary<IssueReference, int[]> fallbacks = ResolveIssueFallbacks(context, unresolvedIssues);
        foreach (var entry in issueItems)
        {
            if (linkedExternalIds.Contains(entry.item.ExternalId)
                || !TryIssueReference(entry.item.Name, out IssueReference reference)
                || !fallbacks.TryGetValue(reference, out int[]? candidates)
                || candidates.Length != 1 || !localIssueIds.Contains(candidates[0])) continue;
            duplicates.Add(entry.item.ExternalId);
        }

        return duplicates;
    }

    private static Dictionary<IssueReference, int[]> ResolveIssueFallbacks(PaperbunkrDbContext context,
        IReadOnlyList<(int Index, IssueReference Reference)> unresolvedIssues)
    {
        if (unresolvedIssues.Count == 0) return new Dictionary<IssueReference, int[]>();
        IssueReference[] references = unresolvedIssues.Select(entry => entry.Reference).Distinct().ToArray();
        string[] seriesNames = references.Select(reference => reference.SeriesName).ToArray();
        string[] issueNumbers = references.Select(reference => reference.Number).ToArray();
        var series = context.Series.AsNoTracking().Where(candidate => seriesNames.Contains(candidate.Name.ToUpper()))
            .Select(candidate => new { candidate.Id, candidate.Name }).ToList();
        var seriesNamesById = series.ToDictionary(candidate => candidate.Id, candidate => candidate.Name.ToUpperInvariant());
        HashSet<string> uniqueSeriesNames = seriesNamesById.Values.GroupBy(name => name, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        int[] seriesIds = seriesNamesById.Where(entry => uniqueSeriesNames.Contains(entry.Value)).Select(entry => entry.Key).ToArray();
        if (seriesIds.Length == 0) return new Dictionary<IssueReference, int[]>();
        var localIssues = context.Issues.AsNoTracking()
            .Where(issue => seriesIds.Contains(issue.SeriesId)
                && issue.Number != null
                && issueNumbers.Contains(issue.Number.ToUpper()))
            .Select(issue => new { issue.Id, issue.SeriesId, Number = issue.Number! }).ToList();
        return localIssues.GroupBy(issue => new IssueReference(seriesNamesById[issue.SeriesId], issue.Number.ToUpperInvariant()))
            .ToDictionary(group => group.Key, group => group.Select(issue => issue.Id).Distinct().ToArray());
    }

    private static bool TryIssueReference(string name, out IssueReference reference)
    {
        int separator = name.LastIndexOf(" · #", StringComparison.Ordinal);
        if (separator <= 0 || separator + 4 >= name.Length)
        {
            reference = default;
            return false;
        }
        string seriesName = name[..separator].Trim().ToUpperInvariant();
        string number = name[(separator + 4)..].Trim().ToUpperInvariant();
        if (seriesName.Length == 0 || number.Length == 0)
        {
            reference = default;
            return false;
        }
        reference = new IssueReference(seriesName, number);
        return true;
    }

    private readonly record struct IssueReference(string SeriesName, string Number);

    private static HashSet<int> ExistingLocalIds(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int[] ids) => kind switch
    {
        ComicMetadataEntityKind.Character => context.Characters.AsNoTracking().Where(entity => ids.Contains(entity.Id)).Select(entity => entity.Id).ToHashSet(),
        ComicMetadataEntityKind.Team => context.Teams.AsNoTracking().Where(entity => ids.Contains(entity.Id)).Select(entity => entity.Id).ToHashSet(),
        ComicMetadataEntityKind.Creator => context.Creators.AsNoTracking().Where(entity => ids.Contains(entity.Id)).Select(entity => entity.Id).ToHashSet(),
        ComicMetadataEntityKind.Publisher => context.Publishers.AsNoTracking().Where(entity => ids.Contains(entity.Id)).Select(entity => entity.Id).ToHashSet(),
        ComicMetadataEntityKind.Series => context.Series.AsNoTracking().Where(entity => ids.Contains(entity.Id)).Select(entity => entity.Id).ToHashSet(),
        ComicMetadataEntityKind.Issue => context.Issues.AsNoTracking().Where(entity => ids.Contains(entity.Id)).Select(entity => entity.Id).ToHashSet(),
        _ => new HashSet<int>(),
    };

    private ICommand? OpenRelatedLocalItem(ComicMetadataEntityKind kind, int id) => kind switch
    {
        ComicMetadataEntityKind.Issue => new RelayCommand(() => _goIssue(id)),
        ComicMetadataEntityKind.Series => new RelayCommand(() => _goSeries(id)),
        ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Creator or ComicMetadataEntityKind.Publisher
            => OpenEntity is null ? null : new RelayCommand(() => OpenEntity?.Invoke(kind, id, _continuityId)),
        _ => null,
    };

    private static IReadOnlyList<RelationSpec> RelationsForTab(ComicMetadataEntityKind kind, string tabId) =>
        (kind, tabId) switch
        {
            (ComicMetadataEntityKind.Character, EntityTabIds.Connections) => new[]
            {
                new RelationSpec(EntitySectionIds.ConnectionsRelated, "VerseDB teams", EntityRelationKind.Teams),
            },
            (ComicMetadataEntityKind.Team, EntityTabIds.Connections) => new[]
            {
                new RelationSpec(EntitySectionIds.ConnectionsRelated, "VerseDB roster", EntityRelationKind.Characters),
            },
            (ComicMetadataEntityKind.Team, EntityTabIds.Series) => new[]
            {
                new RelationSpec(EntitySectionIds.Series, "VerseDB series", EntityRelationKind.Series),
            },
            (ComicMetadataEntityKind.Creator, EntityTabIds.Credits) => new[]
            {
                new RelationSpec(EntitySectionIds.CreatorCredits, "VerseDB credits", EntityRelationKind.Credits),
            },
            (ComicMetadataEntityKind.Creator, EntityTabIds.Series) => new[]
            {
                new RelationSpec(EntitySectionIds.Series, "VerseDB series", EntityRelationKind.Series),
            },
            (ComicMetadataEntityKind.Publisher, EntityTabIds.Series) => new[]
            {
                new RelationSpec(EntitySectionIds.Series, "VerseDB series", EntityRelationKind.Series),
            },
            (ComicMetadataEntityKind.Publisher, EntityTabIds.Characters) => new[]
            {
                new RelationSpec(EntitySectionIds.Characters, "VerseDB characters", EntityRelationKind.Characters),
            },
            _ => Array.Empty<RelationSpec>(),
        };

    private sealed record RelationSpec(string SectionId, string Title, EntityRelationKind Relation);
}

public sealed record VerseDbRelationRow(
    string ExternalId,
    ComicMetadataEntityKind Kind,
    string Name,
    string? Detail,
    string? ImageUrl,
    string? Role,
    string? LocalStatus,
    ICommand? OpenCommand);

public sealed partial class VerseDbRelationSection : ObservableObject
{
    private readonly AsyncRelayCommand _loadMoreCommand;
    private readonly AsyncRelayCommand _retryCommand;

    public VerseDbRelationSection(string sectionId, string title, EntityRelationKind relation,
        Func<VerseDbRelationSection, Task> load)
    {
        SectionId = sectionId;
        Title = title;
        Relation = relation;
        _loadMoreCommand = new AsyncRelayCommand(() => load(this), () => CanLoadMore);
        _retryCommand = new AsyncRelayCommand(() => load(this), () => CanRetry);
    }

    public string SectionId { get; }
    public string Title { get; }
    public string SourceLabel => "VerseDB";
    public EntityRelationKind Relation { get; }
    public ICommand LoadMoreCommand => _loadMoreCommand;
    public ICommand RetryCommand => _retryCommand;
    public int LoadedCount => Items.Count;
    public bool HasItems => Items.Count > 0;
    public bool HasMore => !string.IsNullOrWhiteSpace(NextPage);
    public bool CanLoadMore => HasMore && !IsLoading;
    public bool CanRetry => !IsLoading && Status.StartsWith("Couldn't load", StringComparison.Ordinal);
    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);
    public string PersistenceNote => SessionOnly ? "This response is available for this session only." : string.Empty;
    public bool HasPersistenceNote => PersistenceNote.Length > 0;
    public bool HasLoaded => _hasLoaded;
    public int? Generation { get; set; }
    public bool SessionOnly { get; private set; }
    public int FailedPageNumber { get; private set; } = 1;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(LoadedCount), nameof(HasItems))]
    private IReadOnlyList<VerseDbRelationRow> _items = Array.Empty<VerseDbRelationRow>();

    [ObservableProperty] private int? _total;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMore), nameof(CanLoadMore))]
    private string? _nextPage;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanLoadMore), nameof(CanRetry))]
    private bool _isLoading;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStatus), nameof(CanRetry))]
    private string _status = string.Empty;

    private bool _hasLoaded;

    public void SetLoading(bool value)
    {
        IsLoading = value;
        _loadMoreCommand.NotifyCanExecuteChanged();
        _retryCommand.NotifyCanExecuteChanged();
    }

    public void SetStored(IReadOnlyList<VerseDbRelationRow> items, int? total, string? nextPage,
        EntityRelatedListStatus state, string? error)
    {
        Items = items;
        Total = total;
        NextPage = nextPage;
        _hasLoaded = true;
        SessionOnly = false;
        Status = state == EntityRelatedListStatus.Failed && !string.IsNullOrWhiteSpace(error)
            ? $"Couldn't load the latest VerseDB page. {error}"
            : state switch
            {
                EntityRelatedListStatus.Complete => "All listed",
                EntityRelatedListStatus.Partial => "More available",
                EntityRelatedListStatus.Loading => "Loading",
                _ => string.Empty,
            };
        NotifySectionState();
    }

    public void SetSessionPage(IReadOnlyList<VerseDbRelationRow> page, int? total, string? nextPage, bool noStore, int pageNumber)
    {
        var combined = Items.Concat(page).GroupBy(item => item.ExternalId, StringComparer.Ordinal)
            .Select(group => group.First()).ToList();
        Items = combined;
        Total = total ?? Total;
        NextPage = nextPage;
        _hasLoaded = true;
        SessionOnly = SessionOnly || noStore;
        FailedPageNumber = 1;
        Status = HasMore ? "More available" : "All listed";
        NotifySectionState();
    }

    public void SetCacheStatus(VerseDbResponseCacheMetadata metadata)
    {
        Status = HasMore ? "More available" : "All listed";
        SessionOnly = SessionOnly || metadata.NoStore;
        NotifySectionState();
    }

    public void SetFailure(string error, int failedPageNumber)
    {
        FailedPageNumber = failedPageNumber;
        Status = $"Couldn't load the latest VerseDB page. {error}";
        NotifySectionState();
    }

    private void NotifySectionState()
    {
        OnPropertyChanged(nameof(LoadedCount));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(HasMore));
        OnPropertyChanged(nameof(CanLoadMore));
        OnPropertyChanged(nameof(CanRetry));
        OnPropertyChanged(nameof(HasStatus));
        OnPropertyChanged(nameof(PersistenceNote));
        OnPropertyChanged(nameof(HasPersistenceNote));
        _loadMoreCommand.NotifyCanExecuteChanged();
        _retryCommand.NotifyCanExecuteChanged();
    }
}
