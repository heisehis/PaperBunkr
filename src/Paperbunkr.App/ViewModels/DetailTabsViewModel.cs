using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Tracking;
using Paperbunkr.Data.Tracking.Adapters;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.ViewModels;

public partial class DetailTabsViewModel : ViewModelBase, IContextMenuProvider, IListLayoutHost
{
    public Action<ComicMetadataEntityKind, string>? OpenEntity { get; set; }
    private Func<IReadOnlyList<TagPillViewModel>, Task>? _fillChipImages;

    public Func<IReadOnlyList<TagPillViewModel>, Task>? FillChipImages
    {
        get => _fillChipImages;
        set
        {
            if (_fillChipImages is null && value is not null)
            {
                Services.EntityChipImages.Changed += FillCreditChipImages;
            }

            _fillChipImages = value;
        }
    }

    private void FillCreditChipImages() => _ = _fillChipImages?.Invoke(CreditRoles.ToList().SelectMany(g => g.Chips).ToList());
    public Action<int>? OpenContinuity { get; set; }
    public Action<int, Services.Reader.ReadingQueue>? ReadQueue { get; set; }
    public Action<int>? OpenReadingList { get; set; }
    private void OpenCreator(string name) { if (OpenEntity is { } open) open(ComicMetadataEntityKind.Creator, name); else _goLibraryWithSearch(name); }
    [RelayCommand] private void OpenContinuityChip(ContinuityChip? chip) { if (chip is not null) OpenContinuity?.Invoke(chip.ContinuityId); }
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new DetailIssueContextMenuBuilder(this).Build(target) ?? new TagPillContextMenuBuilder().Build(target);

    private readonly ITrackerAutoSyncService _trackerAutoSync;
    private readonly Action<int> _goToProperties;
    private readonly Action<IReadOnlyList<int>> _goToBulkProperties;
    private readonly Action? _onSelectionChanged;
    private readonly Action<int> _onQuickRate;
    private readonly Action<int> _navigateToSeries;
    private readonly Action<int> _navigateToCollection;
    private readonly Action<int> _openInReader;
    private readonly Action<string> _goLibraryWithSearch;
    private readonly Action? _onSeriesCoverChanged;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly IMetadataProvider _metadataProvider;
    private int? _seriesId;
    private readonly TileSelectionController<IssueCardSample> _selection = new();

    public DetailTabsViewModel(Action<int> goToProperties, Action<IReadOnlyList<int>> goToBulkProperties, Action? onSelectionChanged = null, Action<int>? onQuickRate = null, Action<int>? navigateToSeries = null, Action<int>? openInReader = null, Action<int>? navigateToCollection = null, Action<string>? goLibraryWithSearch = null, ITrackerAutoSyncService? trackerAutoSync = null, Action? onSeriesCoverChanged = null)
        : this(goToProperties, goToBulkProperties, onSelectionChanged, PaperbunkrDb.CreateContext, new AniListMetadataProvider(AniListHttpClient.Shared), onQuickRate, navigateToSeries, openInReader, navigateToCollection, goLibraryWithSearch, trackerAutoSync, onSeriesCoverChanged)
    {
    }

    internal DetailTabsViewModel(Action<int> goToProperties, Action<IReadOnlyList<int>> goToBulkProperties, Action? onSelectionChanged, Func<PaperbunkrDbContext> contextFactory, IMetadataProvider? metadataProvider = null, Action<int>? onQuickRate = null, Action<int>? navigateToSeries = null, Action<int>? openInReader = null, Action<int>? navigateToCollection = null, Action<string>? goLibraryWithSearch = null, ITrackerAutoSyncService? trackerAutoSync = null, Action? onSeriesCoverChanged = null)
    {
        _trackerAutoSync = trackerAutoSync ?? NoOpTrackerAutoSyncService.Instance;
        _goToProperties = goToProperties;
        _goToBulkProperties = goToBulkProperties;
        _onSelectionChanged = onSelectionChanged;
        _onQuickRate = onQuickRate ?? (_ => { });
        _navigateToSeries = navigateToSeries ?? (_ => { });
        _navigateToCollection = navigateToCollection ?? (_ => { });
        _openInReader = openInReader ?? (_ => { });
        _goLibraryWithSearch = goLibraryWithSearch ?? (_ => { });
        _onSeriesCoverChanged = onSeriesCoverChanged;
        _contextFactory = contextFactory;
        Missing = new SeriesMissingIssuesViewModel(contextFactory);
        _metadataProvider = metadataProvider ?? new AniListMetadataProvider(AniListHttpClient.Shared);
        CreditRoles = new ObservableCollection<CreditRoleGroup>();
        AdditionalDetails = new ObservableCollection<DetailFieldRow>();
        Issues = new ObservableCollection<IssueCardSample>();
        IssueGroups = new ObservableCollection<IssueRunGroup>();
        Specials = new ObservableCollection<IssueCardSample>();
        Related = new ObservableCollection<RelatedSeriesSample>();
        ExternalRelationPlaceholders = new ObservableCollection<ExternalRelationPlaceholderSample>();
        SameContinuity = new ObservableCollection<RelatedGroupSeriesSample>();
        ContinuityChips = new ObservableCollection<ContinuityChip>();
        SameCollection = new ObservableCollection<RelatedGroupSeriesSample>();
        CollectionChips = new ObservableCollection<CollectionChip>();
        ExternalLinks = new ObservableCollection<ExternalLinkSample>();
        MetadataSearchResults = new ObservableCollection<AniListMatchSample>();
        RelatedRail = new ObservableCollection<PosterRailItem>();
        ContinuityRail = new ObservableCollection<PosterRailItem>();
        MoreLikeThisRail = new ObservableCollection<PosterRailItem>();
        Activity = new ObservableCollection<ActivitySample>();
    }

    public IReadOnlySet<int> SelectedIssueIds => _selection.SelectedIds;

    public bool ShowIssuesTab { get; set; } = true;

    public bool IsMangaDetailHost { get; set; }

    public WorkspaceScreen LayoutScreen => WorkspaceScreen.ComicDetail;
    public string LayoutSelectionKey => _seriesHasOwnLayout && _seriesId is int id ? ListLayoutsViewModel.SeriesKey(id) : ListLayoutAssignment.DefaultKey;
    public bool UsesSingleDefault => true;
    public string CaptureLayoutJson() => DetailListLayoutStateJson.Serialize(_detailLayoutState);
    public string BuiltInDefaultLayoutJson => DetailListLayoutStateJson.Serialize(DetailListLayoutState.ComicDefault);
    public ListLayoutsViewModel ListLayouts { get; private set; } = null!;
    private DetailListLayoutState _detailLayoutState = DetailListLayoutState.ComicDefault;
    private bool _seriesHasOwnLayout;

    private Dictionary<int, Issue> _issueEntities = new();
    private List<IssueCardSample> _issueCards = new();
    private List<IssueCardSample> _specialCards = new();
    private IReadOnlyList<VirtualTagDefinition> _virtualTags = Array.Empty<VirtualTagDefinition>();

    public ObservableCollection<DetailListHeaderCell> IssueHeaderCells { get; } = new();

    public void InitializeListLayouts(ListLayoutService? service)
    {
        ListLayouts = new ListLayoutsViewModel(this, service, post: action => Dispatcher.UIThread.Post(action));
        ListLayouts.AssignmentsChanged += ReapplyLayoutForSeries;
        if (ListLayouts.Initialize() is { } json)
            ListLayouts.ApplyWithoutTracking(() => ApplyLayoutJson(json));
        ListLayouts.MarkApplied();
    }

    private void ReapplyLayoutForSeries()
    {
        if (ListLayouts is null)
        {
            return;
        }

        _seriesHasOwnLayout = _seriesId is int id && ListLayouts.HasAssignment(ListLayoutsViewModel.SeriesKey(id));
        if (ListLayouts.ResolveForSelection() is { } json)
        {
            ListLayouts.ApplyWithoutTracking(() => ApplyLayoutJson(json));
        }
    }

    public DetailListOptionsViewModel CreateDetailListOptions(Action close) =>
        DetailListOptionsViewModel.ForComic(_detailLayoutState, _virtualTags, state =>
        {
            _detailLayoutState = state;
            IssueViewMode = state.ViewMode;
            RenderIssueLayout();
            ListLayouts.TrackChange();
        }, close, offerCreatorRuns: HasCreatorRuns);

    public void ApplyLayoutJson(string json)
    {
        _detailLayoutState = DetailListLayoutStateJson.Deserialize(json, manga: false);
        IssueViewMode = _detailLayoutState.ViewMode;
        RenderIssueLayout();
    }

    public void SetIssueColumnWidth(string field, double width)
    {
        var columns = (_detailLayoutState.ComicColumns ?? DetailListLayoutState.ComicDefault.ComicColumns!)
            .Select(c => c.Field == field ? c with { Width = width } : c).ToList();
        _detailLayoutState = DetailListLayoutStateJson.Normalize(_detailLayoutState with { ComicColumns = columns });
        RenderIssueLayout();
        ListLayouts?.TrackChange();
    }

    public void MoveIssueColumn(string field, string targetField)
    {
        _detailLayoutState = _detailLayoutState with
        {
            ComicColumns = DetailColumnMoves.Move(_detailLayoutState.ComicColumns ?? DetailListLayoutState.ComicDefault.ComicColumns!, field, targetField),
        };
        RenderIssueLayout();
        ListLayouts?.TrackChange();
    }

    private void RenderIssueLayout()
    {
        foreach (var card in _issueCards.Concat(_specialCards))
        {
            ConfigureIssueCard(card);
        }

        IssueHeaderCells.Clear();
        foreach (var cell in DetailLayoutRendering.HeaderCells(_detailLayoutState.ComicColumns ?? DetailListLayoutState.ComicDefault.ComicColumns!, manga: false))
        {
            IssueHeaderCells.Add(cell);
        }

        var comparer = DetailLayoutRendering.Comparer(_detailLayoutState.SortField, _detailLayoutState.SortVirtualTagId,
            _detailLayoutState.SortDirection, _virtualTags);

        Specials.Clear();
        foreach (var card in SortCards(_specialCards, comparer))
        {
            Specials.Add(card);
        }

        Issues.Clear();
        IssueGroups.Clear();
        foreach (var group in GroupCards(SortCards(_issueCards, comparer)))
        {
            IssueGroups.Add(group);
            foreach (var card in group.Items)
            {
                Issues.Add(card);
            }
        }

        ApplyNextUp();
        RaiseLayoutLabels();
    }

    private static List<IssueCardSample> SortCards(IEnumerable<IssueCardSample> cards, Comparison<IssueListRow> comparer)
    {
        var list = cards.ToList();
        if (list.All(c => c.Row is not null))
        {
            list.Sort((a, b) => comparer(a.Row!, b.Row!));
        }

        return list;
    }

    private IEnumerable<IssueRunGroup> GroupCards(List<IssueCardSample> sorted)
    {
        string groupBy = _detailLayoutState.GroupBy;
        if (groupBy == DetailGrouping.None || sorted.Count == 0)
        {
            var single = new IssueRunGroup();
            foreach (var card in sorted) single.Items.Add(card);
            yield return single;
            yield break;
        }

        if (groupBy is DetailGrouping.Arcs or DetailGrouping.CreatorRuns)
        {
            foreach (var section in StructureGroups(groupBy, sorted)) yield return section;
            yield break;
        }

        if (DetailLayoutRendering.Grouping(groupBy, _virtualTags) is { } grouping && sorted.All(c => c.Row is not null))
        {
            foreach (var bucket in sorted.GroupBy(c => grouping.GroupKey(c.Row!)).OrderBy(g => g.Key, Comparer<string>.Create(grouping.GroupOrder)))
            {
                var group = new IssueRunGroup { Header = bucket.Key };
                foreach (var card in bucket) group.Items.Add(card);
                yield return group;
            }

            yield break;
        }

        var runOrder = _issueEntities.Values.Where(i => !i.IsSpecial()).OrderByRun()
            .Select(i => i.EffectiveVolume()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        bool headed = runOrder.Count > 1;
        foreach (string? volume in runOrder)
        {
            var runIssues = _issueEntities.Values.Where(i => !i.IsSpecial() && string.Equals(i.EffectiveVolume(), volume, StringComparison.OrdinalIgnoreCase));
            var group = new IssueRunGroup
            {
                Header = headed && volume is not null ? RunHeaderFor(runIssues.GroupBy(i => i.EffectiveVolume(), StringComparer.OrdinalIgnoreCase).First()) : null,
            };
            foreach (var card in sorted.Where(c => _issueEntities.TryGetValue(c.Id, out var issue) && string.Equals(issue.EffectiveVolume(), volume, StringComparison.OrdinalIgnoreCase)))
            {
                group.Items.Add(card);
            }

            yield return group;
        }
    }

    public SeriesMissingIssuesViewModel Missing { get; }

    public bool ShowTabStrip { get; set; } = true;

    public ObservableCollection<IssueCardSample> Issues { get; }

    public void SetReadingIssueId(int? issueId)
    {
        foreach (var issue in Issues.Concat(Specials)) issue.IsReadingNow = issueId == issue.Id;
    }

    public ObservableCollection<IssueRunGroup> IssueGroups { get; }

    public ObservableCollection<IssueCardSample> Specials { get; }

    public bool HasSpecials => Specials.Count > 0;

    public bool HasIssuesTab => ShowIssuesTab && !(_issueCards.Count == 0 && HasSpecials);

    public ObservableCollection<RelatedSeriesSample> Related { get; }

    public bool HasRelated => Related.Count > 0;

    public ObservableCollection<ExternalRelationPlaceholderSample> ExternalRelationPlaceholders { get; }

    public bool HasExternalRelationPlaceholders => ExternalRelationPlaceholders.Count > 0;

    internal Func<Paperbunkr.Data.Gcd.GcdDataStore?> OpenGcd { get; set; } = () => Paperbunkr.Data.Gcd.GcdDataStore.TryOpen();

    public ObservableCollection<RelatedGroupSeriesSample> SameContinuity { get; }

    public bool HasSameContinuity => SameContinuity.Count > 0;

    public ObservableCollection<ContinuityChip> ContinuityChips { get; }

    public ObservableCollection<RelatedGroupSeriesSample> SameCollection { get; }

    public bool HasSameCollection => SameCollection.Count > 0;

    public ObservableCollection<CollectionChip> CollectionChips { get; }



    public ObservableCollection<RelationSearchResult> RelationSearchResults { get; } = new();

    public string Publisher { get; private set; } = "Unknown";

    public int? PublisherYear { get; private set; }
    public string SeriesClassificationText { get; private set; } = string.Empty;
    public bool IsVerseDbSeriesLinked { get; private set; }
    public string ReadingModeLabel { get; private set; } = "Left to Right";

    private static readonly BulkFieldDescriptor WriterField = BulkFieldRegistry.Find("Writer");
    private static readonly BulkFieldDescriptor PencillerField = BulkFieldRegistry.Find("Penciller");
    private static readonly BulkFieldDescriptor InkerField = BulkFieldRegistry.Find("Inker");
    private static readonly BulkFieldDescriptor ColoristField = BulkFieldRegistry.Find("Colorist");
    private static readonly BulkFieldDescriptor LettererField = BulkFieldRegistry.Find("Letterer");
    private static readonly BulkFieldDescriptor CoverArtistField = BulkFieldRegistry.Find("Cover Artist");
    private static readonly BulkFieldDescriptor EditorField = BulkFieldRegistry.Find("Editor");
    private static readonly BulkFieldDescriptor TranslatorField = BulkFieldRegistry.Find("Translator");

    private static readonly BulkFieldDescriptor ImprintField = BulkFieldRegistry.Find("Imprint");
    private static readonly BulkFieldDescriptor WebField = BulkFieldRegistry.Find("Web");
    private static readonly BulkFieldDescriptor NotesField = BulkFieldRegistry.Find("Notes");
    private static readonly BulkFieldDescriptor ScanInformationField = BulkFieldRegistry.Find("Scan Information");
    private static readonly BulkFieldDescriptor AlternateSeriesField = BulkFieldRegistry.Find("Alternate Series");
    private static readonly BulkFieldDescriptor SeriesGroupField = BulkFieldRegistry.Find("Series Group");

    public ObservableCollection<CreditRoleGroup> CreditRoles { get; }

    public bool HasCreditRoles => CreditRoles.Count > 0;

    public ObservableCollection<DetailFieldRow> AdditionalDetails { get; }

    public bool HasAdditionalDetails => AdditionalDetails.Count > 0;

    public object? ComicScraperDetailView { get; private set; }

    public Func<Series, Avalonia.Controls.Control?>? ScraperPanelFactory { get; set; }

    public Func<IReadOnlyList<int>, Task<string>>? ScrapeIssues { get; set; }

    public bool CanScrapeIssues => ScrapeIssues is not null;

    public bool HasComicScraperDetailView => ComicScraperDetailView is not null;

    public void LoadSeries(Series series)
    {
        var coverBrush = SeriesCardSample.CoverBrushFor(series.Name);

        Issues.Clear();
        IssueGroups.Clear();
        Specials.Clear();
        _selection.Clear();
        _isPicking = false;
        RaiseSelectionState();

        using (var tagContext = _contextFactory())
        {
            _virtualTags = tagContext.VirtualTagDefinitions.Where(t => t.IsEnabled).OrderBy(t => t.SortOrder).ToList();
        }

        _issueEntities = series.Issues.ToDictionary(i => i.Id);
        LoadStructure(series);
        _specialCards = series.Issues.Where(i => i.IsSpecial()).OrderByNumber().Select(i => BuildIssueCard(i, series, coverBrush)).ToList();
        _issueCards = series.Issues.Where(i => !i.IsSpecial()).OrderByRun().Select(i => BuildIssueCard(i, series, coverBrush)).ToList();

        _seriesId = series.Id;
        bool ownLayout = ListLayouts is not null && ListLayouts.HasAssignment(ListLayoutsViewModel.SeriesKey(series.Id));
        if (ListLayouts is not null && (ownLayout || _seriesHasOwnLayout))
        {
            ReapplyLayoutForSeries();
        }
        else
        {
            RenderIssueLayout();
        }

        OnPropertyChanged(nameof(HasSpecials));
        OnPropertyChanged(nameof(HasIssuesTab));
        SeriesMetaFields seriesFields = SeriesMetaFields.FromSeries(series);
        Publisher = seriesFields.Publisher ?? "Unknown";
        PublisherYear = seriesFields.YearValue;
        SeriesClassificationText = string.Join(" · ", new[] { series.Medium, series.Format, series.PublicationType }.Where(value => !string.IsNullOrWhiteSpace(value)));
        using (var metadataContext = _contextFactory())
        {
            IsVerseDbSeriesLinked = metadataContext.ExternalMediaIds.AsNoTracking()
                .Any(link => link.SeriesId == series.Id && link.Provider == ExternalMetadataProvider.VerseDB);
        }
        SetReadingModeLabel(series.ReadingMode);
        SetSeriesReaderDefaults(series);
        OnPropertyChanged(nameof(Publisher));
        OnPropertyChanged(nameof(PublisherYear));
        OnPropertyChanged(nameof(SeriesClassificationText));
        OnPropertyChanged(nameof(IsVerseDbSeriesLinked));

        if (IsMangaDetailHost && series.CanonicalReviewVersion > 0)
        {
            RefreshCreditRolesFromSeries(series);
        }
        else
        {
            RefreshCreditRoles(series.Issues);
        }
        FillCreditChipImages();
        RefreshAdditionalDetails(series.Issues);

        ComicScraperDetailView = ScraperPanelFactory?.Invoke(series) ?? _pluginHost?.GetSeriesDetailExtension(series);
        OnPropertyChanged(nameof(ComicScraperDetailView));
        OnPropertyChanged(nameof(HasComicScraperDetailView));
        OnPropertyChanged(nameof(ShowDefaultSeriesDetailUi));
        OnPropertyChanged(nameof(ShowComicScraperDetailUi));

        if (!IsMangaDetailHost)
        {
            Missing.Load(series.Id, series.Name);
        }

        using (var context = _contextFactory())
        {
            RefreshRelated(context, series.Id);
            RefreshContinuity(context, series.Id);
            RefreshCollections(context, series.Id);
            RefreshEventRows(series.Id);
            RefreshMoreLikeThis(series.Id);
            RefreshExternalLinks(context, series.Id);
            RefreshTrackerLinks(context, series.Id);
            RefreshActivity(context, series.Id);
        }

        IsSearchingMetadata = false;
        MetadataSearchQuery = string.Empty;
        MetadataSearchResults.Clear();

        IsLinkingTracker = false;
        TrackerSearchQuery = string.Empty;
        TrackerSearchResults.Clear();
        TrackerSyncStatus = null;
        TrackerSyncErrorDetail = null;

        ActiveTab = !ShowIssuesTab ? "related" : HasIssuesTab ? "issues" : "specials";
        _onSelectionChanged?.Invoke();

        RunAutomaticTrackerBehaviors(series.Id);
    }

    private void RunAutomaticTrackerBehaviors(int seriesId)
    {
        _ = PullFromTrackersAsync(seriesId);

        if (IsMangaDetailHost)
        {
            TryAutoOpenTrackerLinkPanel(seriesId);
        }
    }

    private async Task PullFromTrackersAsync(int seriesId)
    {
        var result = await _trackerAutoSync.PullSeriesAsync(seriesId).ConfigureAwait(false);
        if (result.NewlyReadIssueIds.Count == 0)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (_seriesId != seriesId)
            {
                return;
            }

            using var context = _contextFactory();
            foreach (var issue in context.Issues.Where(i => result.NewlyReadIssueIds.Contains(i.Id)))
            {
                SwapReadStateTile(Issues, issue);
                SwapReadStateTile(Specials, issue);
            }

            _onSelectionChanged?.Invoke();
        });
    }

    private void TryAutoOpenTrackerLinkPanel(int seriesId)
    {
        using var context = _contextFactory();
        if (!context.GetOrCreateAppSettings().TrackerAutoOpenLinkPanel)
        {
            return;
        }

        var series = context.Series.Find(seriesId);
        if (series is null || series.TrackerPromptShown)
        {
            return;
        }

        var sources = context.ExternalMediaIds.Where(e => e.SeriesId == seriesId).Select(e => e.Provider).ToList();
        var linked = context.TrackingLinks.Where(t => t.SeriesId == seriesId).Select(t => t.Service).ToList();
        TrackingService? target = null;
        foreach (var service in TrackerAdapterFactory.SupportedServices)
        {
            if (TrackerProviderMap.ToMetadataProvider(service) is ExternalMetadataProvider provider
                && sources.Contains(provider)
                && !linked.Contains(service)
                && TrackerAdapterFactory.IsConnected(context, service))
            {
                target = service;
                break;
            }
        }

        if (target is not TrackingService service2)
        {
            return;
        }

        ActiveTab = "sources";
        IsLinkingTracker = true;
        SelectedTrackerService = service2;
        TrackerSearchQuery = series.Name;
        _ = SearchTrackerAsync();

        series.TrackerPromptShown = true;
        context.SaveChanges();
    }

    private void RefreshCreditRoles(IReadOnlyList<Issue> issues)
    {
        CreditRoles.Clear();
        AddCreditRole("Writer", WriterField, issues);
        AddCreditRole("Penciller", PencillerField, issues);
        AddCreditRole("Inker", InkerField, issues);
        AddCreditRole("Colorist", ColoristField, issues);
        AddCreditRole("Letterer", LettererField, issues);
        AddCreditRole("Cover Artist", CoverArtistField, issues);
        AddCreditRole("Editor", EditorField, issues);
        AddCreditRole("Translator", TranslatorField, issues);
        OnPropertyChanged(nameof(HasCreditRoles));
        OnPropertyChanged(nameof(ShowCreditRoles));
    }

    private void RefreshCreditRolesFromSeries(Series series)
    {
        CreditRoles.Clear();
        foreach (var (label, role) in new[]
        {
            ("Writer", "Writer"), ("Penciller", "Penciller"), ("Inker", "Inker"), ("Colorist", "Colorist"),
            ("Letterer", "Letterer"), ("Cover Artist", "CoverArtist"), ("Editor", "Editor"),
        })
        {
            var names = series.Credits.Where(c => c.Role == role).OrderBy(c => c.SortOrder).Select(c => c.Name).ToList();
            if (names.Count == 0)
            {
                continue;
            }

            var chips = new ObservableCollection<TagPillViewModel>(
                names.Select(CreatorPill));
            CreditRoles.Add(new CreditRoleGroup(label, chips));
        }

        AddCreditRole("Translator", TranslatorField, series.Issues);
        OnPropertyChanged(nameof(HasCreditRoles));
        OnPropertyChanged(nameof(ShowCreditRoles));
    }

    private TagPillViewModel CreatorPill(string name) =>
        new(name, null, IssueTagWeight.Unset, OpenCreator, null) { EntityKind = ComicMetadataEntityKind.Creator, SearchLibrary = _goLibraryWithSearch };

    private void AddCreditRole(string label, BulkFieldDescriptor field, IReadOnlyList<Issue> issues)
    {
        var values = CsvFieldAggregator.Distinct(issues.Select(field.Get));
        if (values.Count == 0)
        {
            return;
        }

        var chips = new ObservableCollection<TagPillViewModel>(
            values.Select(CreatorPill));
        CreditRoles.Add(new CreditRoleGroup(label, chips));
    }

    private void RefreshAdditionalDetails(IReadOnlyList<Issue> issues)
    {
        AdditionalDetails.Clear();
        AddDetailField("Imprint", ImprintField.Get, issues);
        AddDetailField("Web", WebField.Get, issues, isLinkCandidate: true);
        AddDetailField("Notes", NotesField.Get, issues);
        AddDetailField("Scan Information", ScanInformationField.Get, issues);
        AddDetailField("Alternate Series", AlternateSeriesField.Get, issues);
        AddDetailField("Series Group", SeriesGroupField.Get, issues);
        AddDetailField("Story Arc Number", i => i.StoryArcNumber, issues);
        if (_seriesId is int seriesId)
        {
            using var context = _contextFactory();
            var snapshots = (from snapshot in context.ExternalMetadataSnapshots.AsNoTracking()
                             join link in context.ExternalMediaIds on
                                 new { snapshot.SeriesId, snapshot.Provider, snapshot.ExternalId } equals
                                 new { link.SeriesId, link.Provider, link.ExternalId }
                             where snapshot.SeriesId == seriesId
                             select snapshot).ToList();
            foreach (var row in ProviderReportedDetails.Read(snapshots))
                AdditionalDetails.Add(new DetailFieldRow(row.Label, row.Value, false));
        }
        OnPropertyChanged(nameof(HasAdditionalDetails));
        OnPropertyChanged(nameof(ShowAdditionalDetails));
    }

    private static readonly char[] WebSeparators = [' ', '\t', '\n', '\r', ';'];

    private void AddDetailField(string label, Func<Issue, string?> get, IReadOnlyList<Issue> issues, bool isLinkCandidate = false)
    {
        var values = CsvFieldAggregator.Distinct(issues.Select(get));
        if (values.Count == 0)
        {
            return;
        }

        if (isLinkCandidate)
        {
            var addresses = values.SelectMany(v => v.Split(WebSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (addresses.Count > 1 && addresses.All(a => a.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
            {
                foreach (string address in addresses)
                {
                    AdditionalDetails.Add(new DetailFieldRow(label, address, true));
                }

                return;
            }
        }

        string joined = string.Join(", ", values);
        bool isLink = isLinkCandidate && values.Count == 1;
        AdditionalDetails.Add(new DetailFieldRow(label, joined, isLink));
    }

    private IssueCardSample BuildIssueCard(Issue issue, Series series, IBrush coverBrush)
    {
        int seriesId = series.Id;
        double readFraction = issue.PageCount is int pc and > 0 && issue.LastPageRead is int lpr and > 0
            ? System.Math.Clamp((double)lpr / pc, 0, 1)
            : issue.HasBeenRead() ? 1 : 0;
        var card = new IssueCardSample
        {
            Id = issue.Id,
            SeriesId = seriesId,
            Title = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
            IsUnread = issue.LastPageRead is null or 0,
            CoverBrush = coverBrush,
            CoverIssueId = issue.Id,
            CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
            FilePath = issue.FilePath,
            FullTitle = issue.EffectiveTitle(),
            ArcTitle = issue.StoryArc,
            CoverDate = issue.ReleasedTime,
            Rating = issue.Rating,
            IsRead = issue.HasBeenRead(),
            ReadFraction = readFraction,
            Format = issue.Format,
            Row = IssueListRow.FromIssue(issue, series, isSelected: null, _virtualTags),
            CoverAspect = issue.CoverAspectRatio ?? CoverAspectRatioStore.Get(issue.Id) ?? SeriesCardSample.DefaultCoverAspectRatio,
        };
        ConfigureIssueCard(card);
        return card;
    }

    private void ConfigureIssueCard(IssueCardSample card)
    {
        var state = _detailLayoutState;
        card.CaptionLines = DetailLayoutRendering.CaptionLines(state, card.Row);
        card.ShowPosterStatus = state.ShowReadOverlay;
        card.ShowPosterEdition = state.ShowEditionOverlay;
        card.ShowCardStatus = state.ShowCardStatus;
        (card.CardHeadline, card.CardSecondLine) = DetailLayoutRendering.CardText(state, card.Row, card.IsInProgress);
        (card.PosterCoverWidth, card.PosterCoverHeight) = DetailLayoutRendering.CoverSize(state.CoverFit, 132 * state.PosterScale, 188 * state.PosterScale, card.CoverAspect);
        (card.CardCoverWidth, card.CardCoverHeight) = DetailLayoutRendering.CoverSize(state.CoverFit, 54, 80, card.CoverAspect);

        card.ListCells.Clear();
        foreach (var column in state.ComicColumns ?? DetailListLayoutState.ComicDefault.ComicColumns!)
        {
            if (!column.Visible) continue;
            card.ListCells.Add(DetailLayoutRendering.CatalogCell(column, card.Row, manga: false)
                ?? new DetailListCell(column.Field, card.IsRead ? "Read" : card.IsInProgress ? "In progress" : "Unread", column.Width,
                    DetailListFieldKind.Status, DetailColumnKeys.DisplayName(column.Field, manga: false)));
        }

        card.RefreshLayoutBindings();
    }

    private static string RunHeaderFor(IGrouping<string?, Issue> runOfIssues)
    {
        string? mainWriter = runOfIssues
            .Select(i => i.Writer)
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .GroupBy(w => w!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault();

        return mainWriter is not null ? $"{mainWriter} ({runOfIssues.Key})" : $"Volume {runOfIssues.Key}";
    }

    private static Avalonia.Media.Imaging.Bitmap? RailCoverFor(PaperbunkrDbContext context, int seriesId)
    {
        var series = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return null;
        }

        var cover = series.Issues.FirstOrDefault(i => i.Id == series.CoverIssueId)
            ?? series.Issues.OrderByNumber().FirstOrDefault();
        return cover is null ? null : CoverImageCache.Get(cover.Id, cover.FilePath, cover.FileSize);
    }

    private void RefreshRelated(PaperbunkrDbContext context, int seriesId)
    {
        Related.Clear();
        RelatedRail.Clear();
        var endpoints = MediaRelationResolver.GetRelatedFromSeries(context, seriesId)
            .Where(e => e.DisplayType is not (RelationType.TieIn or RelationType.MainEventSeries))
            .ToList();
        var relationIds = endpoints.Select(e => e.MediaRelationId).ToList();
        var evidenceByRelation = context.RelationEvidence.AsNoTracking()
            .Where(e => relationIds.Contains(e.MediaRelationId))
            .ToList()
            .GroupBy(e => e.MediaRelationId)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<RelationEvidence>)g.ToList());
        var sourceByRelation = context.MediaRelations.AsNoTracking()
            .Where(m => relationIds.Contains(m.Id))
            .Select(m => new { m.Id, m.SourceSeriesId })
            .ToDictionary(m => m.Id, m => m.SourceSeriesId);
        foreach (var endpoint in endpoints)
        {
            RelatedSeriesSample sample;
            Avalonia.Media.Imaging.Bitmap? coverImage;

            if (endpoint.Kind == MediaRelationEndpointKind.Series && endpoint.Series is { } otherSeries)
            {
                sample = new RelatedSeriesSample
                {
                    Title = otherSeries.Name,
                    Name = otherSeries.Name,
                    Note = RelatedRelationLabels.For(
                        endpoint.DisplayType,
                        evidenceByRelation.GetValueOrDefault(endpoint.MediaRelationId) ?? Array.Empty<RelationEvidence>(),
                        cardIsSource: sourceByRelation.GetValueOrDefault(endpoint.MediaRelationId) == otherSeries.Id),
                    CoverBrush = SeriesCardSample.CoverBrushFor(otherSeries.Name),
                    Kind = MediaRelationEndpointKind.Series,
                    RelatedSeriesId = otherSeries.Id,
                    MediaRelationId = endpoint.MediaRelationId,
                };
                coverImage = RailCoverFor(context, otherSeries.Id);
            }
            else if (endpoint.Kind == MediaRelationEndpointKind.Collection && endpoint.Collection is { } collection)
            {
                var hint = CollectionResolver.GetCoverHint(context, collection.Id);
                var coverBrush = SeriesCardSample.CoverBrushFor(collection.Name);
                coverImage = null;
                if (hint.ManualPath is { } path && File.Exists(path))
                {
                    try { coverImage = new Avalonia.Media.Imaging.Bitmap(path); }
                    catch { coverImage = null; }
                }
                else if (hint.FirstMember is { } member)
                {
                    var tile = LibraryTile.FromMember(member);
                    coverBrush = tile.CoverBrush;
                    coverImage = tile.CoverImage ?? (tile.CoverKey is string coverKey ? CoverImageCache.Get(coverKey) : null);
                }

                sample = new RelatedSeriesSample
                {
                    Title = collection.Name,
                    Name = collection.Name,
                    Note = RelationTypeOption.FormatLabel(endpoint.DisplayType),
                    CoverBrush = coverBrush,
                    Kind = MediaRelationEndpointKind.Collection,
                    RelatedCollectionId = collection.Id,
                    MediaRelationId = endpoint.MediaRelationId,
                };
            }
            else
            {
                continue;
            }

            Related.Add(sample);
            RelatedRail.Add(new PosterRailItem
            {
                Id = sample.RelatedSeriesId ?? sample.RelatedCollectionId ?? 0,
                Name = sample.Name,
                SubLabel = sample.Note,
                CoverBrush = sample.CoverBrush,
                CoverImage = coverImage,
                Payload = sample,
            });
        }

        ExternalRelationPlaceholders.Clear();
        foreach (var placeholder in context.ExternalMediaRelations.Where(r => r.SourceSeriesId == seriesId))
        {
            ExternalRelationPlaceholders.Add(new ExternalRelationPlaceholderSample
            {
                TargetTitle = placeholder.TargetTitle,
                RelationTypeLabel = RelationTypeOption.FormatLabel(placeholder.RelationType),
                TargetUrl = placeholder.TargetUrl,
            });
        }

        foreach (var line in Paperbunkr.App.Services.Gcd.GcdRelationLines.For(context, seriesId, OpenGcd))
        {
            ExternalRelationPlaceholders.Add(line);
        }

        OnPropertyChanged(nameof(HasRelated));
        OnPropertyChanged(nameof(HasAnyRelatedRail));
        OnPropertyChanged(nameof(HasExternalRelationPlaceholders));
        RefreshSuggestions(seriesId);
    }

    public async Task RefreshExternalRelationsAsync()
    {
        if (_seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        foreach (var link in ExternalMetadataResolver.GetExternalIds(context, currentSeriesId))
        {
            var provider = GetMetadataProviderFor(link.Provider);
            await MetadataLinkResolver.RefreshRelationsAsync(provider, context, currentSeriesId, link.ExternalId, CancellationToken.None);
        }

        RefreshRelated(context, currentSeriesId);
    }

    public static IReadOnlyList<RelationTypeOption> RelationTypeOptions => RelationTypeOption.All;

    public static string[] RelationTypeNames { get; } = RelationTypeOption.All.Select(o => o.Label).ToArray();

    [ObservableProperty]
    private bool _isAddingRelation;

    [ObservableProperty]
    private string _relationSearchQuery = string.Empty;

    [ObservableProperty]
    private RelationType _selectedRelationType = RelationType.Related;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedRelationTypeOptionText))]
    private RelationTypeOption _selectedRelationTypeOption = RelationTypeOptions.First(o => o.Type == RelationType.Related);

    partial void OnSelectedRelationTypeOptionChanged(RelationTypeOption value) => SelectedRelationType = value.Type;

    public string SelectedRelationTypeOptionText
    {
        get => SelectedRelationTypeOption.Label;
        set
        {
            var match = RelationTypeOptions.FirstOrDefault(o => o.Label == value);
            if (match is not null)
            {
                SelectedRelationTypeOption = match;
            }
        }
    }

    [RelayCommand]
    private void ToggleAddRelation()
    {
        IsAddingRelation = !IsAddingRelation;
        RelationSearchQuery = string.Empty;
        RelationSearchResults.Clear();
    }

    partial void OnRelationSearchQueryChanged(string value) => SearchRelationCandidates();

    [RelayCommand]
    private void SearchRelationCandidates()
    {
        RelationSearchResults.Clear();
        if (string.IsNullOrWhiteSpace(RelationSearchQuery) || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var seriesMatches = context.Series
            .Where(s => s.Id != currentSeriesId)
            .AsEnumerable()
            .Where(s => s.Name.Contains(RelationSearchQuery, StringComparison.OrdinalIgnoreCase))
            .Take(20);

        foreach (var series in seriesMatches)
        {
            RelationSearchResults.Add(new RelationSearchResult(MediaRelationEndpointKind.Series, series.Id, null, series.Name));
        }

        var collectionMatches = context.Collections
            .AsEnumerable()
            .Where(c => c.Name.Contains(RelationSearchQuery, StringComparison.OrdinalIgnoreCase))
            .Take(20);

        foreach (var collection in collectionMatches)
        {
            RelationSearchResults.Add(new RelationSearchResult(MediaRelationEndpointKind.Collection, null, collection.Id, collection.Name));
        }
    }

    [RelayCommand]
    private void AddRelation(RelationSearchResult? target)
    {
        if (target is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        int targetId = target.Kind == MediaRelationEndpointKind.Series ? target.SeriesId!.Value : target.CollectionId!.Value;
        MediaRelationResolver.TryCreate(context, MediaRelationEndpointKind.Series, currentSeriesId, target.Kind, targetId, SelectedRelationType);

        IsAddingRelation = false;
        RelationSearchQuery = string.Empty;
        RelationSearchResults.Clear();
        RefreshRelated(context, currentSeriesId);
    }

    [RelayCommand]
    private void RemoveRelation(object? payload)
    {
        if (payload is RelationSuggestionPayload suggestion)
        {
            DismissSuggestion(suggestion);
            return;
        }

        if (payload is not RelatedSeriesSample sample || _seriesId is not int currentSeriesId)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            using var context = _contextFactory();
            MediaRelationResolver.Remove(context, sample.MediaRelationId);
            if (_seriesId == currentSeriesId)
            {
                RefreshRelated(context, currentSeriesId);
            }
        });
    }

    private void RefreshContinuity(PaperbunkrDbContext context, int seriesId)
    {
        ContinuityChips.Clear();
        foreach (var continuity in ContinuityResolver.GetContinuities(context, seriesId))
        {
            ContinuityChips.Add(new ContinuityChip { ContinuityId = continuity.Id, Name = continuity.Name });
        }

        SameContinuity.Clear();
        ContinuityRail.Clear();
        foreach (var otherSeries in ContinuityResolver.GetOtherSeriesSharingContinuity(context, seriesId))
        {
            SameContinuity.Add(new RelatedGroupSeriesSample
            {
                Title = otherSeries.Name,
                Name = otherSeries.Name,
                Note = "Same continuity",
                CoverBrush = SeriesCardSample.CoverBrushFor(otherSeries.Name),
                SeriesId = otherSeries.Id,
            });
            ContinuityRail.Add(new PosterRailItem
            {
                Id = otherSeries.Id,
                Name = otherSeries.Name,
                CoverBrush = SeriesCardSample.CoverBrushFor(otherSeries.Name),
                CoverImage = RailCoverFor(context, otherSeries.Id),
                Payload = otherSeries.Id,
            });
        }

        OnPropertyChanged(nameof(HasSameContinuity));
        OnPropertyChanged(nameof(HasAnyRelatedRail));
    }

    [ObservableProperty]
    private bool _isAddingContinuity;

    [ObservableProperty]
    private string _continuitySearchQuery = string.Empty;

    public ObservableCollection<ContinuitySearchResult> ContinuitySearchResults { get; } = new();

    [RelayCommand]
    private void ToggleAddContinuity()
    {
        IsAddingContinuity = !IsAddingContinuity;
        ContinuitySearchQuery = string.Empty;
        ContinuitySearchResults.Clear();
    }

    partial void OnContinuitySearchQueryChanged(string value) => SearchContinuityCandidates();

    [RelayCommand]
    private void SearchContinuityCandidates()
    {
        ContinuitySearchResults.Clear();
        string query = ContinuitySearchQuery.Trim();
        if (query.Length == 0)
        {
            return;
        }

        using var context = _contextFactory();
        var matches = context.Continuities
            .AsEnumerable()
            .Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Take(20)
            .ToList();

        foreach (var continuity in matches)
        {
            ContinuitySearchResults.Add(new ContinuitySearchResult { ContinuityId = continuity.Id, Name = continuity.Name });
        }

        if (!matches.Any(c => string.Equals(c.Name, query, StringComparison.OrdinalIgnoreCase)))
        {
            ContinuitySearchResults.Add(new ContinuitySearchResult { Name = query, IsNew = true });
        }
    }

    [RelayCommand]
    private void AddContinuity(ContinuitySearchResult? target)
    {
        if (target is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var continuity = target.IsNew ? ContinuityResolver.GetOrCreate(context, target.Name) : context.Continuities.Find(target.ContinuityId);
        if (continuity is not null)
        {
            ContinuityResolver.AddSeriesToContinuity(context, currentSeriesId, continuity.Id);
        }

        IsAddingContinuity = false;
        ContinuitySearchQuery = string.Empty;
        ContinuitySearchResults.Clear();
        RefreshContinuity(context, currentSeriesId);
    }

    [RelayCommand]
    private void RemoveContinuity(ContinuityChip? chip)
    {
        if (chip is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        ContinuityResolver.RemoveSeriesFromContinuity(context, currentSeriesId, chip.ContinuityId);
        RefreshContinuity(context, currentSeriesId);
    }

    [ObservableProperty]
    private string? _continuityLookupResult;

    [RelayCommand]
    private async Task LookUpContinuity()
    {
        if (_seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var provider = Paperbunkr.Data.ComicVine.ComicProviderFactory.Create(context, Paperbunkr.Data.Entities.ComicProvider.Metron);
        if (provider is null)
        {
            ContinuityLookupResult = Paperbunkr.Data.ComicVine.ComicProviderFactory.MissingCredentialsMessage(Paperbunkr.Data.Entities.ComicProvider.Metron);
            return;
        }

        ContinuityLookupResult = "Checking Metron…";
        Paperbunkr.Data.Metadata.MetronUniverseLookupResult result;
        try
        {
            result = await Paperbunkr.Data.Metadata.ContinuityMetronSeriesLookup.RunAsync(context, currentSeriesId, provider, CancellationToken.None);
        }
        finally
        {
            (provider as IDisposable)?.Dispose();
        }

        ContinuityLookupResult = result.Describe();
        RefreshContinuity(context, currentSeriesId);
    }

    private void RefreshCollections(PaperbunkrDbContext context, int seriesId)
    {
        CollectionChips.Clear();
        foreach (var collection in CollectionResolver.GetCollections(context, seriesId))
        {
            CollectionChips.Add(new CollectionChip { CollectionId = collection.Id, Name = collection.Name });
        }

        SameCollection.Clear();
        CollectionRail.Clear();
        foreach (var otherSeries in CollectionResolver.GetOtherSeriesSharingCollection(context, seriesId))
        {
            SameCollection.Add(new RelatedGroupSeriesSample
            {
                Title = otherSeries.Name,
                Name = otherSeries.Name,
                Note = "Same collection",
                CoverBrush = SeriesCardSample.CoverBrushFor(otherSeries.Name),
                SeriesId = otherSeries.Id,
            });
            CollectionRail.Add(new PosterRailItem
            {
                Id = otherSeries.Id,
                Name = otherSeries.Name,
                CoverBrush = SeriesCardSample.CoverBrushFor(otherSeries.Name),
                CoverImage = RailCoverFor(context, otherSeries.Id),
                Payload = otherSeries.Id,
            });
        }

        OnPropertyChanged(nameof(HasSameCollection));
        OnPropertyChanged(nameof(HasAnyRelatedRail));
    }

    [ObservableProperty]
    private bool _isAddingCollection;

    [ObservableProperty]
    private string _collectionSearchQuery = string.Empty;

    public ObservableCollection<CollectionSearchResult> CollectionSearchResults { get; } = new();

    [RelayCommand]
    private void ToggleAddCollection()
    {
        IsAddingCollection = !IsAddingCollection;
        CollectionSearchQuery = string.Empty;
        CollectionSearchResults.Clear();
    }

    partial void OnCollectionSearchQueryChanged(string value) => SearchCollectionCandidates();

    [RelayCommand]
    private void SearchCollectionCandidates()
    {
        CollectionSearchResults.Clear();
        string query = CollectionSearchQuery.Trim();
        if (query.Length == 0)
        {
            return;
        }

        using var context = _contextFactory();
        var matches = context.Collections
            .AsEnumerable()
            .Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Take(20)
            .ToList();

        foreach (var collection in matches)
        {
            CollectionSearchResults.Add(new CollectionSearchResult { CollectionId = collection.Id, Name = collection.Name });
        }

        if (!matches.Any(c => string.Equals(c.Name, query, StringComparison.OrdinalIgnoreCase)))
        {
            CollectionSearchResults.Add(new CollectionSearchResult { Name = query, IsNew = true });
        }
    }

    [RelayCommand]
    private void AddCollection(CollectionSearchResult? target)
    {
        if (target is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var collection = target.IsNew ? CollectionService.Create(context, target.Name) : context.Collections.Find(target.CollectionId);
        if (collection is not null)
        {
            CollectionService.AddItems(context, collection.Id, seriesIds: new[] { currentSeriesId });
        }

        IsAddingCollection = false;
        CollectionSearchQuery = string.Empty;
        CollectionSearchResults.Clear();
        RefreshCollections(context, currentSeriesId);
    }

    [RelayCommand]
    private void RemoveCollection(CollectionChip? chip)
    {
        if (chip is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        CollectionService.RemoveTargets(context, chip.CollectionId, seriesIds: new[] { currentSeriesId });
        RefreshCollections(context, currentSeriesId);
    }

    public ObservableCollection<ExternalLinkSample> ExternalLinks { get; }

    public bool HasExternalLinks => ExternalLinks.Count > 0;

    public IActivityService? ActivityCenter { get; set; }

    public Action<int>? SeriesMetadataLinked { get; set; }

    public ObservableCollection<ActivitySample> Activity { get; }

    public bool HasActivity => Activity.Count > 0;

    private void RefreshExternalLinks(PaperbunkrDbContext context, int seriesId)
    {
        ExternalLinks.Clear();
        foreach (var link in ExternalMetadataResolver.GetExternalIds(context, seriesId))
        {
            ExternalLinks.Add(new ExternalLinkSample
            {
                ProviderLabel = link.Provider.ToString(),
                ExternalId = link.ExternalId,
                Url = link.Url,
            });
        }

        OnPropertyChanged(nameof(HasExternalLinks));
    }

    private void RefreshActivity(PaperbunkrDbContext context, int seriesId)
    {
        Activity.Clear();
        var issueTitles = Issues.ToDictionary(i => i.Id, i => i.Title);

        var readingEvents = context.ReadingEvents
            .Where(e => e.SeriesId == seriesId && e.ItemType == ReadingItemType.Comic)
            .OrderByDescending(e => e.TimestampUtc)
            .Take(20)
            .ToList();
        var activityEvents = context.SeriesActivityEvents
            .Where(e => e.SeriesId == seriesId)
            .OrderByDescending(e => e.TimestampUtc)
            .Take(20)
            .ToList();

        var merged = readingEvents.Select(e => (e.TimestampUtc, Sample: BuildFromReadingEvent(e, issueTitles)))
            .Concat(activityEvents.Select(e => (e.TimestampUtc, Sample: BuildFromActivityEvent(e, issueTitles))))
            .OrderByDescending(x => x.TimestampUtc)
            .Take(20);

        foreach (var (_, sample) in merged)
        {
            Activity.Add(sample);
        }

        OnPropertyChanged(nameof(HasActivity));
    }

    private static ActivitySample BuildFromReadingEvent(ReadingEvent e, IReadOnlyDictionary<int, string> issueTitles)
    {
        string issueLabel = issueTitles.TryGetValue(e.ItemId, out var title) ? title : "#?";
        string label = e.Kind switch
        {
            ReadingEventKind.Finished when e.PagesRead is int pages and > 0 => $"Finished Issue {issueLabel} · {pages} pages",
            ReadingEventKind.Finished => $"Finished Issue {issueLabel}",
            _ => $"Opened Issue {issueLabel}",
        };

        return new ActivitySample
        {
            Label = label,
            TimestampUtc = e.TimestampUtc,
            Icon = e.Kind == ReadingEventKind.Finished ? FluentIcons.Common.Symbol.CheckmarkCircle : FluentIcons.Common.Symbol.Play,
        };
    }

    private static ActivitySample BuildFromActivityEvent(SeriesActivityEvent e, IReadOnlyDictionary<int, string> issueTitles)
    {
        string issueLabel = e.IssueId is int id && issueTitles.TryGetValue(id, out var title) ? $" (Issue {title})" : string.Empty;
        (string label, FluentIcons.Common.Symbol icon) = e.Kind switch
        {
            SeriesActivityEventKind.MetadataLinked => ($"Linked {e.Detail} metadata", FluentIcons.Common.Symbol.Link),
            SeriesActivityEventKind.MetadataUnlinked => ($"Unlinked {e.Detail} metadata", FluentIcons.Common.Symbol.Link),
            SeriesActivityEventKind.TrackerLinked => ($"Linked {e.Detail} tracker", FluentIcons.Common.Symbol.CloudSync),
            SeriesActivityEventKind.TrackerUnlinked => ($"Unlinked {e.Detail} tracker", FluentIcons.Common.Symbol.CloudSync),
            SeriesActivityEventKind.TrackerSynced => (e.Detail, FluentIcons.Common.Symbol.CloudSync),
            SeriesActivityEventKind.RatingChanged => ($"{e.Detail}{issueLabel}", FluentIcons.Common.Symbol.Star),
            SeriesActivityEventKind.StatusChanged => (e.Detail, FluentIcons.Common.Symbol.Flag),
            _ => (e.Detail, FluentIcons.Common.Symbol.Info),
        };

        return new ActivitySample { Label = label, TimestampUtc = e.TimestampUtc, Icon = icon };
    }

    private PluginHostService? _pluginHost;

    public bool HasPluginHost => _pluginHost is not null;

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
        OnPropertyChanged(nameof(MetadataProviderOptions));
        OnPropertyChanged(nameof(MetadataProviderNames));
    }

    private static readonly MetadataSearchProviderOption AniListOption = MetadataSearchProviderOption.For(ExternalMetadataProvider.AniList);
    private static readonly MetadataSearchProviderOption MangaBakaOption = MetadataSearchProviderOption.For(ExternalMetadataProvider.MangaBaka);
    private static readonly MetadataSearchProviderOption MangaDexOption = MetadataSearchProviderOption.For(ExternalMetadataProvider.MangaDex);
    private static readonly MetadataSearchProviderOption VerseDbOption = MetadataSearchProviderOption.For(ExternalMetadataProvider.VerseDB);

    public IReadOnlyList<MetadataSearchProviderOption> MetadataProviderOptions
    {
        get
        {
            var options = new List<MetadataSearchProviderOption> { AniListOption, MangaBakaOption, MangaDexOption };
            using (var context = _contextFactory())
            {
                if (VerseDbClient.FromContext(context) is not null)
                {
                    options.Add(VerseDbOption);
                }
            }
            if (_pluginHost is not null)
            {
                options.AddRange(_pluginHost.GetNetSearchCommands().Select(MetadataSearchProviderOption.For));
                options.AddRange(_pluginHost.Providers.MetadataProviders.Select(MetadataSearchProviderOption.For));
            }

            return options;
        }
    }

    public IReadOnlyList<string> MetadataProviderNames => MetadataProviderOptions.Select(o => o.Label).ToList();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedMetadataProviderText))]
    [NotifyPropertyChangedFor(nameof(IsVerseDbMetadataProviderSelected))]
    private MetadataSearchProviderOption _selectedMetadataProvider = AniListOption;

    public bool IsVerseDbMetadataProviderSelected => SelectedMetadataProvider.BuiltIn == ExternalMetadataProvider.VerseDB;

    public string SelectedMetadataProviderText
    {
        get => SelectedMetadataProvider.Label;
        set
        {
            var match = MetadataProviderOptions.FirstOrDefault(o => o.Label == value);
            if (match is not null)
            {
                SelectedMetadataProvider = match;
            }
        }
    }

    private IMetadataProvider GetMetadataProviderFor(ExternalMetadataProvider provider) => provider switch
    {
        ExternalMetadataProvider.MangaBaka => MangaBakaMetadataProvider.Shared,
        ExternalMetadataProvider.MangaDex => MangaDexMetadataProvider.Shared,
        ExternalMetadataProvider.VerseDB => CreateVerseDbProvider(),
        _ => _metadataProvider,
    };

    private IMetadataProvider CreateVerseDbProvider()
    {
        using var context = _contextFactory();
        return VerseDbClient.FromContext(context) is { } client
            ? new VerseDbMetadataProvider(client)
            : throw new InvalidOperationException("Connect VerseDB in Preferences → Connections first.");
    }

    [ObservableProperty]
    private bool _isSearchingMetadata;

    [ObservableProperty]
    private string _metadataSearchQuery = string.Empty;

    [ObservableProperty]
    private bool _isMetadataSearchInProgress;

    [ObservableProperty]
    private string? _metadataSearchError;

    public ObservableCollection<AniListMatchSample> MetadataSearchResults { get; }

    private CancellationTokenSource? _searchCts;

    private MetadataSearchProviderOption? _searchedProvider;

    [RelayCommand]
    private void ToggleSearchMetadata()
    {
        IsSearchingMetadata = !IsSearchingMetadata;
        MetadataSearchQuery = string.Empty;
        MetadataSearchError = null;
        MetadataSearchResults.Clear();
    }

    [RelayCommand]
    private async Task SearchMetadataAsync()
    {
        _searchCts?.Cancel();
        MetadataSearchResults.Clear();
        MetadataSearchError = null;

        if (string.IsNullOrWhiteSpace(MetadataSearchQuery) || _seriesId is not int currentSeriesId)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _searchCts = cts;
        _searchedProvider = SelectedMetadataProvider;
        IsMetadataSearchInProgress = true;
        try
        {
            if (SelectedMetadataProvider.PluginProvider is { } pluginProvider)
            {
                await SearchViaPluginProviderAsync(pluginProvider, cts.Token);
                return;
            }

            if (SelectedMetadataProvider.IsPlugin)
            {
                await SearchViaPluginAsync(SelectedMetadataProvider.PluginCommand!, cts.Token);
                return;
            }

            using var context = _contextFactory();
            var provider = GetMetadataProviderFor(SelectedMetadataProvider.BuiltIn!.Value);
            var matches = await MetadataLinkResolver.SearchAsync(provider, context, currentSeriesId, MetadataSearchQuery, cts.Token);

            if (cts.IsCancellationRequested)
            {
                return;
            }

            foreach (var match in matches)
            {
                MetadataSearchResults.Add(new AniListMatchSample
                {
                    ExternalId = match.Result.ExternalId,
                    Title = match.Result.Title,
                    Url = match.Result.Url,
                    Confidence = match.Confidence,
                    Tier = match.Tier,
                });
            }

            if (matches.Count == 0)
            {
                MetadataSearchError = "No matches found.";
            }
        }
        catch (Exception) when (!cts.IsCancellationRequested)
        {
            MetadataSearchError = $"{SelectedMetadataProvider.Label} is unavailable right now. Try again later.";
        }
        finally
        {
            IsMetadataSearchInProgress = false;
        }
    }

    private async Task SearchViaPluginAsync(Command command, CancellationToken ct)
    {
        if (_pluginHost is null)
        {
            return;
        }

        var result = await _pluginHost.RunNetSearchCommandAsync(command, MetadataSearchQuery).ConfigureAwait(true);
        if (ct.IsCancellationRequested)
        {
            return;
        }

        if (!result.Success)
        {
            MetadataSearchError = $"{command.Name} is unavailable right now. Try again later.";
            return;
        }

        var results = (result.ReturnValue as IEnumerable<NetSearchResult>)?.ToList() ?? new List<NetSearchResult>();
        foreach (var match in results)
        {
            MetadataSearchResults.Add(new AniListMatchSample
            {
                ExternalId = match.ExternalId,
                Title = match.Title,
                Url = match.Url,
                Confidence = match.Confidence ?? 0,
                Tier = match.Confidence switch
                {
                    >= TitleMatchScorer.AutoThreshold => MatchTier.Auto,
                    >= TitleMatchScorer.ReviewThreshold => MatchTier.NeedsReview,
                    null => MatchTier.NeedsReview,
                    _ => MatchTier.Reject,
                },
            });
        }

        if (results.Count == 0)
        {
            MetadataSearchError = "No matches found.";
        }
    }

    private async Task SearchViaPluginProviderAsync(PluginMetadataProvider provider, CancellationToken ct)
    {
        if (_pluginHost is null)
        {
            return;
        }

        string query = MetadataSearchQuery;
        var matches = await _pluginHost.Providers.CallAsync(provider.PluginKey, $"{provider.DisplayName} search", token => provider.Search(query, token), ct).ConfigureAwait(true);
        if (ct.IsCancellationRequested)
        {
            return;
        }

        if (matches is null)
        {
            MetadataSearchError = $"{provider.DisplayName} is unavailable right now (the plugin's log says why).";
            return;
        }

        foreach (var match in matches)
        {
            MetadataSearchResults.Add(new AniListMatchSample
            {
                ExternalId = match.Id,
                Title = match.Title,
                Url = match.Url,
                Confidence = 0,
                Tier = MatchTier.NeedsReview,
            });
        }

        if (matches.Count == 0)
        {
            MetadataSearchError = "No matches found.";
        }
    }

    private async Task ProposeFromPluginProviderAsync(PluginMetadataProvider provider, string externalId, int seriesId)
    {
        if (_pluginHost is null)
        {
            return;
        }

        var metadata = await _pluginHost.Providers.CallAsync(provider.PluginKey, $"{provider.DisplayName} details", async token => (await provider.Get(externalId, token).ConfigureAwait(true))!).ConfigureAwait(true);
        if (metadata is null)
        {
            MetadataSearchError = $"Couldn't get that match from {provider.DisplayName} (the plugin's log says why).";
            return;
        }

        using var context = _contextFactory();
        int proposed = PluginMetadataProposals.Create(context, seriesId, metadata);
        MetadataSearchError = proposed == 0
            ? $"{provider.DisplayName} had nothing new for this series."
            : $"{proposed} {(proposed == 1 ? "change" : "changes")} from {provider.DisplayName} added to Needs Review - nothing is applied until you accept {(proposed == 1 ? "it" : "them")}.";
    }

    [RelayCommand]
    private async Task LinkMetadataAsync(AniListMatchSample? candidate)
    {
        if (candidate is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        if (_searchedProvider?.PluginProvider is { } pluginProvider)
        {
            await ProposeFromPluginProviderAsync(pluginProvider, candidate.ExternalId, currentSeriesId);
            return;
        }

        if (_searchedProvider?.IsPlugin == true)
        {
            MetadataSearchError = "Plugin-sourced matches can't be linked yet - browse-only for now.";
            return;
        }

        using var context = _contextFactory();
        var provider = GetMetadataProviderFor(SelectedMetadataProvider.BuiltIn ?? ExternalMetadataProvider.AniList);
        bool linked = await MetadataLinkResolver.LinkAsync(provider, context, currentSeriesId, candidate.ExternalId, CancellationToken.None);
        if (!linked)
        {
            MetadataSearchError = "Couldn't fetch that match's details. Try again later.";
            return;
        }

        RefreshExternalLinks(context, currentSeriesId);
        SeriesActivityLog.Record(context, currentSeriesId, SeriesActivityEventKind.MetadataLinked, SelectedMetadataProvider.Label);
        context.SaveChanges();
        RefreshAdditionalDetails(context.Issues.AsNoTracking().Where(i => i.SeriesId == currentSeriesId).ToList());
        SeriesMetadataLinked?.Invoke(currentSeriesId);

        Dispatcher.UIThread.Post(() =>
        {
            IsSearchingMetadata = false;
            MetadataSearchQuery = string.Empty;
            MetadataSearchResults.Clear();
        });
    }

    [RelayCommand]
    private void UnlinkMetadata(ExternalLinkSample? link)
    {
        if (link is null || _seriesId is not int currentSeriesId || !Enum.TryParse<ExternalMetadataProvider>(link.ProviderLabel, out var provider))
        {
            return;
        }

        using var context = _contextFactory();
        var existing = context.ExternalMediaIds.FirstOrDefault(e => e.SeriesId == currentSeriesId && e.Provider == provider && e.ExternalId == link.ExternalId);
        if (existing is not null)
        {
            context.ExternalMediaIds.Remove(existing);
            SeriesActivityLog.Record(context, currentSeriesId, SeriesActivityEventKind.MetadataUnlinked, link.ProviderLabel);
            context.SaveChanges();
        }

        RefreshAdditionalDetails(context.Issues.AsNoTracking().Where(i => i.SeriesId == currentSeriesId).ToList());
        RefreshExternalLinks(context, currentSeriesId);
    }

    [ObservableProperty]
    private string? _coverApplyStatus;

    [RelayCommand]
    private async Task ApplyCoverAsync(ExternalLinkSample? link)
    {
        CoverApplyStatus = null;
        if (link is null || _seriesId is not int currentSeriesId || !Enum.TryParse<ExternalMetadataProvider>(link.ProviderLabel, out var providerKey))
        {
            return;
        }

        using var context = _contextFactory();
        if (!context.Series.Any(s => s.Id == currentSeriesId))
        {
            CoverApplyStatus = "This series is no longer available.";
            return;
        }

        var provider = GetMetadataProviderFor(providerKey);
        var metadata = await provider.GetAsync(link.ExternalId, CancellationToken.None);
        if (metadata?.CoverImageUrl is not string coverImageUrl)
        {
            CoverApplyStatus = $"No cover available from {link.ProviderLabel}.";
            return;
        }

        byte[]? bytes = await ProviderCoverCandidateCache.DownloadBytesAsync(coverImageUrl, CancellationToken.None);
        bool applied = bytes is not null && new SeriesCoverService().TrySetCustomCoverFromBytes(currentSeriesId, bytes);
        CoverApplyStatus = applied ? "Cover updated." : "Couldn't download that cover. Try again later.";
        if (applied) _onSeriesCoverChanged?.Invoke();
    }

    public static readonly TrackingService[] TrackerServiceOptions = TrackerAdapterFactory.SupportedServices;

    public ObservableCollection<TrackerLinkSample> TrackerLinks { get; } = new();

    public bool HasTrackerLinks => TrackerLinks.Count > 0;

    public string TrackerStatusLabel => TrackerLinks.Count switch
    {
        0 => "Not tracked",
        1 => "1 tracker",
        int n => $"{n} trackers",
    };

    private void RefreshTrackerLinks(PaperbunkrDbContext context, int seriesId)
    {
        TrackerLinks.Clear();
        foreach (var link in context.TrackingLinks.Where(t => t.SeriesId == seriesId))
        {
            TrackerLinks.Add(new TrackerLinkSample { Service = link.Service, ExternalId = link.ExternalId, Url = null });
        }

        SelectedTrackerLink = null;

        OnPropertyChanged(nameof(HasTrackerLinks));
        OnPropertyChanged(nameof(TrackerStatusLabel));
    }

    [ObservableProperty]
    private bool _isLinkingTracker;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedTrackerServiceText))]
    private TrackingService _selectedTrackerService = TrackingService.AniList;

    partial void OnSelectedTrackerServiceChanged(TrackingService value)
    {
        if (!IsLinkingTracker || _seriesId is not int seriesId)
        {
            return;
        }

        TrackerSearchResults.Clear();
        AddPinnedTrackerCandidate(seriesId);
    }

    public static string[] TrackerServiceNames { get; } =
        TrackerServiceOptions.Select(s => s.ToString()).ToArray();

    public string SelectedTrackerServiceText
    {
        get => SelectedTrackerService.ToString();
        set
        {
            if (Enum.TryParse<TrackingService>(value, out var parsed) && TrackerServiceOptions.Contains(parsed))
            {
                SelectedTrackerService = parsed;
            }
        }
    }

    [ObservableProperty]
    private string _trackerSearchQuery = string.Empty;

    [ObservableProperty]
    private bool _isTrackerSearchInProgress;

    [ObservableProperty]
    private string? _trackerSearchError;

    [ObservableProperty]
    private string? _trackerSyncStatus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrackerSyncError))]
    private string? _trackerSyncErrorDetail;

    public bool HasTrackerSyncError => !string.IsNullOrEmpty(TrackerSyncErrorDetail);

    public ObservableCollection<TrackerMatchSample> TrackerSearchResults { get; } = new();

    private CancellationTokenSource? _trackerSearchCts;

    [RelayCommand]
    private void ToggleLinkTracker()
    {
        IsLinkingTracker = !IsLinkingTracker;
        TrackerSearchQuery = string.Empty;
        TrackerSearchError = null;
        TrackerSearchResults.Clear();
        if (IsLinkingTracker && _seriesId is int pinSeriesId)
        {
            AddPinnedTrackerCandidate(pinSeriesId);
        }
    }

    private ITrackerSearchProvider? GetTrackerSearchProvider(PaperbunkrDbContext context, TrackingService service) => service switch
    {
        TrackingService.AniList => _metadataProvider as ITrackerSearchProvider,
        TrackingService.MyAnimeList => new MyAnimeListTrackerAdapter(TrackerHttpClients.MyAnimeList, CredentialStore.Get(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthClientId)),
        TrackingService.Shikimori => new ShikimoriTrackerAdapter(TrackerHttpClients.Shikimori),
        TrackingService.Bangumi => new BangumiTrackerAdapter(TrackerHttpClients.Bangumi),
        TrackingService.MangaBaka => MangaBakaMetadataProvider.Shared,
        TrackingService.MangaUpdates => new MangaUpdatesTrackerAdapter(TrackerHttpClients.MangaUpdates),
        TrackingService.Kitsu => new KitsuTrackerAdapter(TrackerHttpClients.Kitsu, CredentialStore.Get(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken)),
        TrackingService.MangaDex => new MangaDexTrackerAdapter(TrackerHttpClients.MangaDex),
        _ => null,
    };

    private static ITrackerAdapter? GetTrackerAdapter(TrackingService service) => TrackerAdapterFactory.CreateAdapter(service);

    private void AddPinnedTrackerCandidate(int seriesId)
    {
        using var context = _contextFactory();
        if (!context.GetOrCreateAppSettings().TrackerUseSourceMetadata
            || TrackerProviderMap.ToMetadataProvider(SelectedTrackerService) is not ExternalMetadataProvider provider)
        {
            return;
        }

        var source = context.ExternalMediaIds.FirstOrDefault(e => e.SeriesId == seriesId && e.Provider == provider);
        if (source is null || context.TrackingLinks.Any(t => t.SeriesId == seriesId && t.Service == SelectedTrackerService && t.ExternalId == source.ExternalId))
        {
            return;
        }

        string externalId = source.ExternalId;
        TrackerSearchResults.Add(new TrackerMatchSample
        {
            ExternalId = externalId,
            Title = context.Series.Where(s => s.Id == seriesId).Select(s => s.Name).FirstOrDefault() ?? externalId,
            Url = source.Url,
            Confidence = 1.0,
            Tier = MatchTier.Auto,
            IsFromLinkedMetadata = true,
            LinkConfirm = new TwoStepConfirm(
                () => LinkTracker(externalId),
                idleLabel: "Link for tracking",
                armedLabel: "Confirm - writes to your account?"),
        });
    }

    [RelayCommand]
    private async Task SearchTrackerAsync()
    {
        _trackerSearchCts?.Cancel();
        TrackerSearchResults.Clear();
        TrackerSearchError = null;

        if (_seriesId is int pinSeriesId)
        {
            AddPinnedTrackerCandidate(pinSeriesId);
        }

        if (string.IsNullOrWhiteSpace(TrackerSearchQuery) || _seriesId is not int currentSeriesId)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _trackerSearchCts = cts;
        IsTrackerSearchInProgress = true;
        try
        {
            using var context = _contextFactory();
            var provider = GetTrackerSearchProvider(context, SelectedTrackerService);
            if (provider is null)
            {
                TrackerSearchError = "This tracker isn't available right now.";
                return;
            }

            var matches = await TrackerLinkResolver.SearchAsync(provider, context, currentSeriesId, TrackerSearchQuery, cts.Token);

            if (cts.IsCancellationRequested)
            {
                return;
            }

            foreach (var match in matches)
            {
                var candidate = match;
                if (TrackerSearchResults.Any(r => r.ExternalId == candidate.Result.ExternalId))
                {
                    continue;
                }

                TrackerSearchResults.Add(new TrackerMatchSample
                {
                    ExternalId = candidate.Result.ExternalId,
                    Title = candidate.Result.Title,
                    Url = candidate.Result.Url,
                    Confidence = candidate.Confidence,
                    Tier = candidate.Tier,
                    LinkConfirm = new TwoStepConfirm(
                        () => LinkTracker(candidate.Result.ExternalId),
                        idleLabel: "Link for tracking",
                        armedLabel: "Confirm - writes to your account?"),
                });
            }

            if (TrackerSearchResults.Count == 0)
            {
                TrackerSearchError = "No matches found.";
            }
        }
        catch (Exception) when (!cts.IsCancellationRequested)
        {
            TrackerSearchError = "This tracker is unavailable right now. Try again later.";
        }
        finally
        {
            IsTrackerSearchInProgress = false;
        }
    }

    private void LinkTracker(string externalId)
    {
        if (_seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        TrackerLinkResolver.Link(context, currentSeriesId, SelectedTrackerService, externalId);
        SeriesActivityLog.Record(context, currentSeriesId, SeriesActivityEventKind.TrackerLinked, SelectedTrackerService.ToString());
        context.SaveChanges();

        RefreshTrackerLinks(context, currentSeriesId);

        Dispatcher.UIThread.Post(() =>
        {
            IsLinkingTracker = false;
            TrackerSearchQuery = string.Empty;
            TrackerSearchResults.Clear();
        });
    }

    [RelayCommand]
    private void UnlinkTracker(TrackerLinkSample? link)
    {
        if (link is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            TrackerLinkResolver.Unlink(context, currentSeriesId, link.Service);
            SeriesActivityLog.Record(context, currentSeriesId, SeriesActivityEventKind.TrackerUnlinked, link.Service.ToString());
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(() =>
        {
            using var context = _contextFactory();
            RefreshTrackerLinks(context, currentSeriesId);
        });
    }

    [ObservableProperty]
    private TrackerLinkSample? _selectedTrackerLink;

    [RelayCommand]
    private async Task ToggleTrackerLinkDetailsAsync(TrackerLinkSample? link)
    {
        if (link is null)
        {
            return;
        }

        if (ReferenceEquals(SelectedTrackerLink, link))
        {
            SelectedTrackerLink = null;
            return;
        }

        SelectedTrackerLink = link;
        if (_seriesId is not int currentSeriesId)
        {
            return;
        }

        link.IsBusy = true;
        link.PushStatus = null;
        try
        {
            using var context = _contextFactory();
            var trackingLink = context.TrackingLinks.FirstOrDefault(t => t.SeriesId == currentSeriesId && t.Service == link.Service);
            if (trackingLink is null)
            {
                return;
            }

            var adapter = GetTrackerAdapter(link.Service);
            var remote = adapter is null ? null : await adapter.GetEntryAsync(context, trackingLink, CancellationToken.None);
            if (!ReferenceEquals(SelectedTrackerLink, link))
            {
                return;
            }

            var series = context.Series.FirstOrDefault(s => s.Id == currentSeriesId);
            link.Status = remote?.Status ?? series?.ReadingStatus ?? ReadingStatus.Unknown;
            link.ChapterProgress = remote?.ChapterProgress;
            link.Score = remote?.Score ?? (series?.Rating is float rating ? (decimal)rating : null);
            link.FinishDate = remote?.FinishDate;
        }
        finally
        {
            link.IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task PushTrackerFieldAsync(TrackerLinkSample? link)
    {
        if (link is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        link.IsBusy = true;
        link.PushStatus = null;
        try
        {
            using var context = _contextFactory();
            var trackingLink = context.TrackingLinks.FirstOrDefault(t => t.SeriesId == currentSeriesId && t.Service == link.Service);
            if (trackingLink is null)
            {
                link.PushStatus = "Not linked.";
                return;
            }

            var payload = new TrackerPushPayload(
                link.Status,
                link.ChapterProgress,
                Score: link.Score,
                FinishDate: link.FinishDate,
                UpdateScore: link.SupportsScore,
                UpdateFinishDate: link.SupportsFinishDate);

            var adapter = GetTrackerAdapter(link.Service);
            if (adapter is null)
            {
                link.PushStatus = "This tracker isn't supported.";
                return;
            }

            var (success, error) = await TrackerAdapterFactory.PushDetailedAsync(adapter, context, trackingLink, payload, CancellationToken.None);
            link.PushStatus = success ? "Saved." : $"Failed: {error}";
        }
        finally
        {
            link.IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UseTrackerScoreAsync(TrackerLinkSample? link)
    {
        if (link is null || _seriesId is not int currentSeriesId)
        {
            return;
        }

        link.IsBusy = true;
        try
        {
            using var context = _contextFactory();
            var trackingLink = context.TrackingLinks.FirstOrDefault(t => t.SeriesId == currentSeriesId && t.Service == link.Service);
            if (trackingLink is null)
            {
                return;
            }

            var adapter = GetTrackerAdapter(link.Service);
            var remote = adapter is null ? null : await adapter.GetEntryAsync(context, trackingLink, CancellationToken.None);
            if (remote?.Score is not decimal remoteScore)
            {
                link.PushStatus = "This tracker has no score to use.";
                return;
            }

            var series = context.Series.FirstOrDefault(s => s.Id == currentSeriesId);
            if (series is null)
            {
                return;
            }

            series.Rating = (float)remoteScore;
            context.SaveChanges();
            link.Score = remoteScore;
            link.PushStatus = "Series rating updated from this tracker.";
        }
        finally
        {
            link.IsBusy = false;
        }
    }


    [RelayCommand]
    private async Task SyncToTrackersAsync()
    {
        if (_seriesId is not int currentSeriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var series = context.Series.Include(s => s.Issues).Include(s => s.TrackingLinks).FirstOrDefault(s => s.Id == currentSeriesId);
        if (series is null)
        {
            return;
        }

        var pulled = new List<string>();
        var pushed = new List<string>();
        var failed = new List<string>();
        var failedDetail = new List<string>();
        foreach (var link in series.TrackingLinks)
        {
            bool isConnected = TrackerAdapterFactory.IsConnected(context, link.Service);
            if (!isConnected)
            {
                continue;
            }

            var adapter = GetTrackerAdapter(link.Service);
            if (adapter is null)
            {
                continue;
            }

            var remote = await adapter.GetEntryAsync(context, link, CancellationToken.None);

            if (remote is not null && TrackerSyncResolver.RemoteWins(TrackerProgressCalculator.ComputeChapterProgress(series.Issues), series.ReadingStatus, remote))
            {
                var newlyRead = TrackerSyncResolver.ApplyRemote(series, remote);
                TrackerPushRetryStore.Clear(context, link.Id);
                foreach (var issue in newlyRead)
                {
                    SwapReadStateTile(Issues, issue);
                    SwapReadStateTile(Specials, issue);
                }

                pulled.Add(link.Service.ToString());
                continue;
            }

            var payload = new TrackerPushPayload(series.ReadingStatus, TrackerProgressCalculator.ComputeChapterProgress(series.Issues), VolumeProgress: TrackerProgressCalculator.ComputeVolumeProgress(series.Issues));

            var (ok, errorDetail) = await TrackerAdapterFactory.PushDetailedAsync(adapter, context, link, payload, CancellationToken.None);
            if (ok)
            {
                pushed.Add(link.Service.ToString());
                TrackerPushRetryStore.Clear(context, link.Id);
            }
            else
            {
                failed.Add(link.Service.ToString());
                failedDetail.Add($"{link.Service}: {errorDetail}");
            }
        }

        context.SaveChanges();

        if (pulled.Count > 0)
        {
            _onSelectionChanged?.Invoke();
        }

        if (pulled.Count == 0 && pushed.Count == 0 && failed.Count == 0)
        {
            TrackerSyncStatus = "No connected trackers linked to this series.";
        }
        else
        {
            string pulledSummary = pulled.Count > 0 ? $"Pulled from {string.Join(", ", pulled)}. " : string.Empty;
            string pushedSummary = pushed.Count > 0 ? $"Synced to {string.Join(", ", pushed)}." : string.Empty;
            string failureSummary = failed.Count > 0 ? $" {string.Join(", ", failed)} couldn't sync. Try again later." : string.Empty;
            TrackerSyncStatus = (pulledSummary + pushedSummary + failureSummary).Trim();
            TrackerSyncErrorDetail = failedDetail.Count > 0 ? string.Join(Environment.NewLine, failedDetail) : null;

            if (pulled.Count > 0 || pushed.Count > 0)
            {
                SeriesActivityLog.Record(context, currentSeriesId, SeriesActivityEventKind.TrackerSynced, (pulledSummary + pushedSummary).Trim());
                context.SaveChanges();
            }
        }
    }

    private void SetReadingModeLabel(ReadingMode mode)
    {
        _readingMode = mode;
        ReadingModeLabel = ReadingModeCatalog.LabelFor(mode);
        OnPropertyChanged(nameof(ReadingModeLabel));
        OnPropertyChanged(nameof(ReadingModeText));
        OnPropertyChanged(nameof(ReadingModeDescription));
    }

    private ReadingMode _readingMode;

    public string[] ReadingModeOptions => ReadingModeCatalog.Labels;

    public string ReadingModeDescription => ReadingModeCatalog.DescriptionFor(_readingMode);

    public string ReadingModeText
    {
        get => ReadingModeLabel;
        set
        {
            if (ReadingModeCatalog.FromLabel(value) is ReadingMode picked)
            {
                ApplyReadingMode(picked);
            }
        }
    }

    private void ApplyReadingMode(ReadingMode mode)
    {
        if (_seriesId is not int seriesId || mode == _readingMode)
        {
            return;
        }

        bool queueFiles = false;
        using (var context = _contextFactory())
        {
            var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
            if (series is null)
            {
                return;
            }

            bool flagChanged = ReadingModeCatalog.IsRightToLeft(series.ReadingMode) != ReadingModeCatalog.IsRightToLeft(mode);
            series.ReadingMode = mode;
            if (flagChanged && series.EmbeddedSyncEnabled && Paperbunkr.Data.Metadata.Manga.MangaInheritedFields.IsMangaFamily(series.ContentType))
            {
                context.Issues.Where(i => i.SeriesId == seriesId).ExecuteUpdate(s => s.SetProperty(i => i.EmbeddedDirty, true));
                queueFiles = true;
            }

            context.SaveChanges();
        }

        SetReadingModeLabel(mode);
        ReadingModeChanged?.Invoke(mode);
        if (queueFiles)
        {
            SeriesMetadataLinked?.Invoke(seriesId);
        }
    }

    public Action<ReadingMode>? ReadingModeChanged { get; set; }

    [RelayCommand]
    private void ToggleReadingMode()
    {
        if (_seriesId is not int seriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        series.ReadingMode = series.ReadingMode == ReadingMode.RightToLeft ? ReadingMode.LeftToRight : ReadingMode.RightToLeft;
        context.SaveChanges();

        SetReadingModeLabel(series.ReadingMode);
    }

    [ObservableProperty]
    private string _seriesFitDefaultLabel = "Not set";

    [ObservableProperty]
    private bool _hasSeriesFitDefault;

    [ObservableProperty]
    private string _seriesAutoRotateDefaultLabel = "Not set";

    [ObservableProperty]
    private bool _hasSeriesAutoRotateDefault;

    [ObservableProperty]
    private string _seriesProfileLabel = "Not set";

    [ObservableProperty]
    private bool _hasSeriesProfile;

    private void SetSeriesReaderDefaults(Series series)
    {
        HasSeriesProfile = series.ReaderProfileId is not null;
        if (series.ReaderProfileId is int profileId)
        {
            using var profileContext = _contextFactory();
            string? name = profileContext.Workspaces
                .Where(w => w.Id == profileId && w.Screen == WorkspaceScreen.Reader)
                .Select(w => w.Name)
                .FirstOrDefault();
            SeriesProfileLabel = name ?? "Deleted profile";
        }
        else
        {
            SeriesProfileLabel = "Not set";
        }

        HasSeriesFitDefault = series.PageFitModeOverride is not null;
        SeriesFitDefaultLabel = series.PageFitModeOverride switch
        {
            ImageFitMode.Original => "Original size",
            ImageFitMode.Fit => "Fit page",
            ImageFitMode.FitWidth => "Fit width",
            ImageFitMode.FitHeight => "Fit height",
            ImageFitMode.BestFit => "Best fit",
            _ => "Not set",
        };

        HasSeriesAutoRotateDefault = series.AutoRotateOverride is not null;
        SeriesAutoRotateDefaultLabel = series.AutoRotateOverride switch
        {
            true => "On",
            false => "Off",
            null => "Not set",
        };
    }

    [RelayCommand]
    private void ClearSeriesFitDefault()
    {
        UpdateSeriesReaderDefaults(series => series.PageFitModeOverride = null);
    }

    [RelayCommand]
    private void ClearSeriesProfile()
    {
        UpdateSeriesReaderDefaults(series => series.ReaderProfileId = null);
    }

    [RelayCommand]
    private void ClearSeriesAutoRotateDefault()
    {
        UpdateSeriesReaderDefaults(series => series.AutoRotateOverride = null);
    }

    private void UpdateSeriesReaderDefaults(Action<Series> change)
    {
        if (_seriesId is not int seriesId)
        {
            return;
        }

        using var context = _contextFactory();
        var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        change(series);
        context.SaveChanges();
        SetSeriesReaderDefaults(series);
    }

    [ObservableProperty]
    private string _activeTab = "issues";

    public bool IsIssuesTab => ActiveTab == "issues";
    public bool IsSpecialsTab => ActiveTab == "specials";
    public bool IsRelatedTab => ActiveTab == "related";
    public bool IsDetailsTab => ActiveTab == "details";
    public bool IsSourcesTab => ActiveTab == "sources";
    public bool IsActivityTab => ActiveTab == "activity";
    public bool IsPluginsTab => ActiveTab == "plugins";

    public bool ShowDefaultSeriesDetailUi => IsSourcesTab && !HasComicScraperDetailView;

    public bool ShowComicScraperDetailUi => IsSourcesTab && HasComicScraperDetailView;

    public bool ShowCreditRoles => IsDetailsTab && HasCreditRoles;

    public bool ShowAdditionalDetails => IsDetailsTab && HasAdditionalDetails;

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsIssuesTab));
        OnPropertyChanged(nameof(IsSpecialsTab));
        OnPropertyChanged(nameof(IsRelatedTab));
        OnPropertyChanged(nameof(IsDetailsTab));
        OnPropertyChanged(nameof(IsSourcesTab));
        OnPropertyChanged(nameof(IsActivityTab));
        OnPropertyChanged(nameof(IsPluginsTab));
        OnPropertyChanged(nameof(ShowDefaultSeriesDetailUi));
        OnPropertyChanged(nameof(ShowComicScraperDetailUi));
        OnPropertyChanged(nameof(ShowCreditRoles));
        OnPropertyChanged(nameof(ShowAdditionalDetails));

        if (value == "plugins")
        {
            _ = RefreshComicInfoPanelsAsync();
        }
        else if (value == "related" && _seriesId != _externalRelationsRefreshedForSeriesId)
        {
            _externalRelationsRefreshedForSeriesId = _seriesId;
            _ = RefreshExternalRelationsAsync();
        }
    }

    private int? _externalRelationsRefreshedForSeriesId;

    [RelayCommand]
    private void GoIssues() => ActiveTab = ShowIssuesTab && !HasIssuesTab ? "specials" : "issues";

    [RelayCommand]
    private void GoSpecials() => ActiveTab = "specials";

    [RelayCommand]
    private void GoRelated() => ActiveTab = "related";

    [RelayCommand]
    private void GoDetails() => ActiveTab = "details";

    [RelayCommand]
    private void GoSources() => ActiveTab = "sources";

    [RelayCommand]
    private void GoActivity() => ActiveTab = "activity";

    [RelayCommand]
    private void GoPlugins() => ActiveTab = "plugins";

    public int? FocusedIssueId => SelectedIssueIds.Count == 1 ? SelectedIssueIds.Single() : null;

    public bool HasComicInfoPluginCommands => _pluginHost?.GetComicInfoCommands().Any() == true || _pluginHost?.HasIssueDetailExtensions == true;

    public ObservableCollection<Paperbunkr.App.Plugins.PluginView> IssuePluginViews { get; } = new();

    public IReadOnlyList<Command> LibraryPluginCommands => _pluginHost?.GetLibraryCommands().ToList() ?? new List<Command>();

    public bool HasLibraryPluginCommands => LibraryPluginCommands.Count > 0;

    public ObservableCollection<PluginInfoPanelSample> ComicInfoPanels { get; } = new();

    [ObservableProperty]
    private bool _isLoadingComicInfoPanels;

    private async Task RefreshComicInfoPanelsAsync()
    {
        ComicInfoPanels.Clear();
        IssuePluginViews.Clear();
        if (_pluginHost is null || FocusedIssueId is not int issueId)
        {
            return;
        }

        using var context = _contextFactory();
        var issue = context.Issues.Find(issueId);
        if (issue is null)
        {
            return;
        }

        foreach (var view in _pluginHost.GetIssueDetailExtensions(issue))
        {
            IssuePluginViews.Add(view);
        }

        var commands = _pluginHost.GetComicInfoCommands().ToList();
        if (commands.Count == 0)
        {
            return;
        }

        IsLoadingComicInfoPanels = true;
        try
        {
            foreach (var command in commands)
            {
                var result = await _pluginHost.RunComicInfoCommandAsync(command, issue).ConfigureAwait(true);
                string text = result.Success
                    ? PluginInfoPanelSample.RenderText(result.ReturnValue as string, isHtml: command.Hook == PluginHooks.ComicInfoHtml)
                    : $"({command.Name} failed: {result.Error?.Message})";
                ComicInfoPanels.Add(new PluginInfoPanelSample { CommandName = command.Name, Text = text });
            }
        }
        finally
        {
            IsLoadingComicInfoPanels = false;
        }
    }

    private IList<IssueCardSample>? OwnerList(IssueCardSample issue) =>
        Issues.Contains(issue) ? Issues
        : Specials.Contains(issue) ? Specials
        : null;

    public void ToggleIssueSelection(IssueCardSample issue, bool isShiftHeld)
    {
        if (OwnerList(issue) is not { } list)
        {
            return;
        }

        _selection.Toggle(list, issue, isShiftHeld);
        _isPicking = true;
        NotifySelectionOnly();
        RaiseSelectionState();
    }

    internal bool IsSelectionOnlyChange { get; private set; }

    private void NotifySelectionOnly()
    {
        IsSelectionOnlyChange = true;
        try
        {
            _onSelectionChanged?.Invoke();
        }
        finally
        {
            IsSelectionOnlyChange = false;
        }
    }

    public void FocusIssue(IssueCardSample issue)
    {
        if (OwnerList(issue) is not { } list)
        {
            return;
        }

        _selection.ReplaceSelection(list, issue, new[] { (IEnumerable<IssueCardSample>)Issues, Specials });
        _isPicking = false;
        NotifySelectionOnly();
        RaiseSelectionState();
    }

    public void OpenIssue(IssueCardSample issue) => _openInReader(issue.Id);

    [RelayCommand]
    private void EditIssueProperties(IssueCardSample issue)
    {
        var ids = _selection.UnionForAction(issue.Id);

        if (ids.Count == 1)
        {
            _goToProperties(ids[0]);
        }
        else
        {
            _goToBulkProperties(ids);
        }
    }

    [RelayCommand]
    private async Task ScrapeIssue(IssueCardSample issue)
    {
        if (ScrapeIssues is null)
        {
            return;
        }

        var ids = _selection.UnionForAction(issue.Id);
        await ScrapeIssues(ids).ConfigureAwait(true);
    }

    [RelayCommand]
    private void RevealIssue(IssueCardSample issue)
    {
        var ids = _selection.UnionForAction(issue.Id);

        using var context = _contextFactory();
        var issues = context.Issues.Where(i => ids.Contains(i.Id)).ToList();

        if (issues.Count == 1)
        {
            RevealInExplorerHelper.RevealIssue(issues[0], ActivityCenter);
        }
        else
        {
            RevealInExplorerHelper.RevealIssues(issues, ActivityCenter);
        }
    }

    [RelayCommand]
    private async Task RunLibraryPlugin((IssueCardSample Issue, Command Command) args)
    {
        if (_pluginHost is null)
        {
            return;
        }

        var ids = _selection.UnionForAction(args.Issue.Id);

        using var context = _contextFactory();
        var issues = context.Issues.Where(i => ids.Contains(i.Id)).ToList();
        if (issues.Count == 0)
        {
            return;
        }

        await _pluginHost.RunLibraryCommandAsync(args.Command, issues);
    }

    [RelayCommand]
    private void MarkIssueRead(IssueCardSample issue) => MarkIssuesReadState(issue, IssueReadStateResolver.MarkAsRead);

    [RelayCommand]
    private void MarkIssueUnread(IssueCardSample issue) => MarkIssuesReadState(issue, IssueReadStateResolver.MarkAsUnread);

    [RelayCommand]
    private void QuickRate(IssueCardSample issue) => _onQuickRate(issue.Id);

    private void MarkIssuesReadState(IssueCardSample issue, Action<Issue> apply)
    {
        bool markingRead = apply == IssueReadStateResolver.MarkAsRead;
        var ids = (SelectedIssueIds.Count > 0 ? SelectedIssueIds.Append(issue.Id) : new[] { issue.Id })
            .Distinct()
            .ToList();

        using var context = _contextFactory();
        var affected = context.Issues.Where(i => ids.Contains(i.Id)).ToList();
        foreach (var i in affected)
        {
            apply(i);
        }

        context.SaveChanges();

        foreach (var updated in affected)
        {
            SwapReadStateTile(Issues, updated);
            SwapReadStateTile(Specials, updated);
        }

        _onSelectionChanged?.Invoke();

        if (markingRead)
        {
            _ = _trackerAutoSync.OnIssuesMarkedReadAsync(affected.Select(i => i.SeriesId).Distinct().ToList());
        }
    }

    private void SwapReadStateTile(ObservableCollection<IssueCardSample> tiles, Issue updated)
    {
        int index = tiles.ToList().FindIndex(card => card.Id == updated.Id);
        if (index < 0)
        {
            return;
        }

        var old = tiles[index];
        var replacement = new IssueCardSample
        {
            Id = old.Id,
            SeriesId = old.SeriesId,
            Title = old.Title,
            IsUnread = updated.LastPageRead is null or 0,
            CoverBrush = old.CoverBrush,
            CoverImage = old.CoverImage,
            CoverIssueId = old.CoverIssueId,
            CoverKey = old.CoverKey,
            FilePath = old.FilePath,
            FullTitle = old.FullTitle,
            ArcTitle = old.ArcTitle,
            CoverDate = old.CoverDate,
            Rating = old.Rating,
            Format = old.Format,
            IsRead = updated.HasBeenRead(),
            ReadFraction = updated.HasBeenRead() ? 1 : updated.LastPageRead is null or 0 ? 0 : old.ReadFraction,
            IsSelected = old.IsSelected,
        };
        ConfigureIssueCard(replacement);
        replacement.IsNextUp = old.IsNextUp;
        tiles[index] = replacement;
    }

    [RelayCommand]
    private async Task ChangeIssueCoverAsync(IssueCardSample? issue)
    {
        if (issue is null)
        {
            return;
        }

        string? path = await new FilePickerService().PickImageFileAsync("Choose Cover Image");
        if (path is null)
        {
            return;
        }

        if (new CoverThumbnailService().TrySetCustomCover(issue.Id, path))
        {
            RefreshIssueTile(issue.Id);
        }
    }

    [RelayCommand]
    private void ResetIssueCover(IssueCardSample? issue)
    {
        if (issue is null)
        {
            return;
        }

        using var context = _contextFactory();
        string? filePath = context.Issues.Find(issue.Id)?.FilePath;
        new CoverThumbnailService().ResetCover(issue.Id, filePath);
        RefreshIssueTile(issue.Id);
    }

    private void RefreshIssueTile(int issueId)
    {
        int index = Issues.ToList().FindIndex(i => i.Id == issueId);
        if (index < 0)
        {
            return;
        }

        using var context = _contextFactory();
        var info = context.Issues
            .Where(i => i.Id == issueId)
            .Select(i => new { i.FilePath, i.FileSize })
            .FirstOrDefault();

        var old = Issues[index];
        var replacement = new IssueCardSample
        {
            Id = old.Id,
            SeriesId = old.SeriesId,
            Title = old.Title,
            IsUnread = old.IsUnread,
            CoverBrush = old.CoverBrush,
            CoverIssueId = issueId,
            CoverKey = CoverFingerprint.Stem(issueId, info?.FilePath, info?.FileSize),
            FilePath = old.FilePath,
            FullTitle = old.FullTitle,
            ArcTitle = old.ArcTitle,
            CoverDate = old.CoverDate,
            Rating = old.Rating,
            Format = old.Format,
            IsRead = old.IsRead,
            ReadFraction = old.ReadFraction,
            IsSelected = old.IsSelected,
        };
        ConfigureIssueCard(replacement);
        replacement.IsNextUp = old.IsNextUp;
        Issues[index] = replacement;
    }

    [ObservableProperty]
    private DetailIssueViewMode _issueViewMode = DetailIssueViewMode.Poster;

    public bool IsPosterView => IssueViewMode == DetailIssueViewMode.Poster;
    public bool IsListView => IssueViewMode == DetailIssueViewMode.List;
    public bool IsCardView => IssueViewMode == DetailIssueViewMode.Card;

    partial void OnIssueViewModeChanged(DetailIssueViewMode value)
    {
        OnPropertyChanged(nameof(IsPosterView));
        OnPropertyChanged(nameof(IsListView));
        OnPropertyChanged(nameof(IsCardView));
        _detailLayoutState = _detailLayoutState with { ViewMode = value };
        ListLayouts?.TrackChange();
    }

    [RelayCommand]
    private void SetIssueViewMode(DetailIssueViewMode mode) => IssueViewMode = mode;

    public ObservableCollection<PosterRailItem> RelatedRail { get; }

    public ObservableCollection<PosterRailItem> ContinuityRail { get; }

    public ObservableCollection<PosterRailItem> CollectionRail { get; } = new();

    public ObservableCollection<PosterRailItem> MoreLikeThisRail { get; }

    public bool HasMoreLikeThis => MoreLikeThisRail.Count > 0;

    public bool HasAnyRelatedRail => Related.Count > 0 || SameContinuity.Count > 0 || SameCollection.Count > 0 || EventRows.Count > 0 || OtherEventsRail.Count > 0 || MoreLikeThisRail.Count > 0;

    private int _moreLikeThisGeneration;

    private async void RefreshMoreLikeThis(int seriesId)
    {
        int generation = ++_moreLikeThisGeneration;
        MoreLikeThisRail.Clear();
        OnPropertyChanged(nameof(HasMoreLikeThis));
        OnPropertyChanged(nameof(HasAnyRelatedRail));

        List<PosterRailItem> items;
        try
        {
            var contextFactory = _contextFactory;
            items = await Task.Run(() => BuildMoreLikeThis(contextFactory, seriesId)).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Detail: More Like This failed ({ex.GetType().Name}: {ex.Message}).");
            return;
        }

        if (generation != _moreLikeThisGeneration)
        {
            return;
        }

        foreach (var item in items)
        {
            MoreLikeThisRail.Add(item);
        }

        OnPropertyChanged(nameof(HasMoreLikeThis));
        OnPropertyChanged(nameof(HasAnyRelatedRail));
    }

    private static List<PosterRailItem> BuildMoreLikeThis(Func<PaperbunkrDbContext> contextFactory, int seriesId)
    {
        using var context = contextFactory();
        var items = new List<PosterRailItem>();
        foreach (var candidate in RecommendationResolver.GetRecommendations(context, seriesId, limit: 15))
        {
            var target = context.Series.Find(candidate.TargetSeriesId);
            if (target is null)
            {
                continue;
            }

            items.Add(new PosterRailItem
            {
                Id = target.Id,
                Name = target.Name,
                SubLabel = candidate.Explanation,
                CoverBrush = SeriesCardSample.CoverBrushFor(target.Name),
                CoverImage = RailCoverFor(context, target.Id),
                Payload = target.Id,
            });
        }

        return items;
    }

    [RelayCommand]
    private void OpenIssueInReader(IssueCardSample? issue)
    {
        if (issue is not null)
        {
            _openInReader(issue.Id);
        }
    }

    [RelayCommand]
    private void OpenRelatedSeries(object? payload)
    {
        if (payload is RelatedSeriesSample { Kind: MediaRelationEndpointKind.Collection } collectionSample)
        {
            if (collectionSample.RelatedCollectionId is int collectionId)
            {
                _navigateToCollection(collectionId);
            }

            return;
        }

        int? id = payload switch
        {
            int seriesId => seriesId,
            RelatedSeriesSample s => s.RelatedSeriesId,
            RelatedGroupSeriesSample g => g.SeriesId,
            RelationSuggestionPayload suggestion => suggestion.OtherSeriesId,
            PosterRailItem item => item.Id,
            _ => null,
        };

        if (id is int target)
        {
            _navigateToSeries(target);
        }
    }
}
