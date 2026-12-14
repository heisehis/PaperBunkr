using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using cYo.Common.Collections;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.LibrarySearch;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel : ViewModelBase, IContextMenuProvider
{
    public Func<Paperbunkr.Data.ReadingLists.PreparedImport, Task>? RequestReadingListImportReview { get; set; }
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new LibraryContextMenuBuilder(this).Build(target);

    public IContextMenuProvider DetailsColumnsMenuProvider => new DetailsColumnsContextMenuBuilder(DetailsColumns);

    private readonly Action<int> _goDetail;
    private readonly Action<int> _goReaderForIssue;
    private readonly Action<int, int, bool> _goToNewIssueProperties;
    private readonly Action<int> _onQuickRate;
    private readonly Action<int> _goIssueProperties;
    private readonly Action<IReadOnlyList<int>> _goBulkIssueProperties;
    private readonly Action<IReadOnlyList<int>> _goBulkSeriesProperties;
    private readonly Action<string, string> _showToast;
    private readonly IActivityService _activity;
    private readonly Action<int, bool> _enqueueMetadataWriteBack;
    private readonly Action _goLibraryFolders;
    private readonly Action<int> _openCollectionProperties;
    private readonly Action<int> _goBookDetailForBook;

    public TileSelectionController<IssueListRow> Selection { get; } = new();

    public TileSelectionController<SeriesCardSample> SeriesSelection { get; } = new();

    private PluginHostService? _pluginHost;

    private ContentType? _activeContentType;
    private int? _activeCollectionId;

    private readonly CursorList<LibraryBrowseState> _browseHistory = new();
    private bool _isNavigatingHistory;

    private static readonly TimeSpan SearchHistoryDebounce = TimeSpan.FromMilliseconds(800);
    private DispatcherTimer? _searchHistoryDebounceTimer;

    private List<Series> _allSeries = new();
    private List<Collection> _allCollections = new();

    internal ILibraryViewScheduler ViewScheduler { get; set; } = InlineLibraryViewScheduler.Instance;

    private LibraryProjection? _projection;

    private long _dataVersion;

    public event Action? ScrollToTopRequested;

    private static readonly TimeSpan SearchTextDebounce = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan SearchSettingsSaveDebounce = TimeSpan.FromMilliseconds(500);

    private Dictionary<SearchMode, SuggestionCandidateList> _suggestionIndex = new();

    private List<string> _recentSearches = new();

    private bool _searchBoxHasFocus;

    private const int MaxRecentSearchesStored = 8;
    private const int MaxRecentSuggestions = 5;
    private const int MaxValueSuggestions = 6;
    private const int MaxSavedSearchSuggestions = 4;
    private const int MaxFieldHintSuggestions = 3;
    private const int MaxTotalSuggestions = 12;

    private static readonly (string Keyword, SearchMode Mode)[] FieldPrefixKeywords =
    {
        ("all", SearchMode.All),
        ("series", SearchMode.Series),
        ("writer", SearchMode.Writer),
        ("artists", SearchMode.Artists),
        ("descriptive", SearchMode.Descriptive),
        ("file", SearchMode.File),
        ("catalog", SearchMode.Catalog),
    };

    private static readonly Regex FieldPrefixPattern = new(@"^([A-Za-z]+):\s*(.*)$", RegexOptions.Singleline | RegexOptions.Compiled);

    private List<CollectionMember> _activeCollectionMembers = new();

    private Dictionary<int, int> _collectionMemberCounts = new();

    private Dictionary<int, CollectionProgress> _collectionProgress = new();

    [ObservableProperty]
    private bool _isCompactCollections;

    [ObservableProperty]
    private bool _isSquircleCollectionDots;

    private bool _activeCollectionHasNonSeriesMembers;

    private readonly LibraryFolderScanner _libraryScanner;

    private PreferencesScreenViewModel? _preferencesForScan;

    public bool IsComicFolderOperationRunning => _preferencesForScan?.IsAnyComicFolderOperationRunning ?? false;

    public void AttachManualScan(PreferencesScreenViewModel preferences)
    {
        if (_preferencesForScan is not null)
        {
            _preferencesForScan.PropertyChanged -= OnPreferencesScanStateChanged;
        }

        _preferencesForScan = preferences;
        _preferencesForScan.PropertyChanged += OnPreferencesScanStateChanged;
        OnPropertyChanged(nameof(IsComicFolderOperationRunning));
    }

    private void OnPreferencesScanStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PreferencesScreenViewModel.IsAnyComicFolderOperationRunning)
            or nameof(PreferencesScreenViewModel.IsScanning)
            or nameof(PreferencesScreenViewModel.IsGeneratingCovers)
            or nameof(PreferencesScreenViewModel.IsSyncingMetadata)
            or nameof(PreferencesScreenViewModel.IsRepairingCovers)
            or nameof(PreferencesScreenViewModel.IsVerifyingCovers)
            or nameof(PreferencesScreenViewModel.IsClassifyingLibrary))
        {
            OnPropertyChanged(nameof(IsComicFolderOperationRunning));
        }
    }

    [RelayCommand]
    private async Task ScanLibrary()
    {
        if (_preferencesForScan is null || IsComicFolderOperationRunning)
        {
            return;
        }

        await _preferencesForScan.ScanComicFoldersFromToolbarAsync(ReloadFromScan);
    }

    private void ReloadFromScan()
    {
        if (ReloadInBackground)
        {
            _ = LoadFromDatabaseAsync();
        }
        else
        {
            LoadFromDatabase();
        }
    }

    private readonly ITrackerAutoSyncService _trackerAutoSync;

    public LibraryScreenViewModel(
        Action<int> goDetail,
        Action<int> goReaderForIssue,
        Action<int, int, bool> goToNewIssueProperties,
        Action<int>? onQuickRate = null,
        Action<int>? goIssueProperties = null,
        Action<IReadOnlyList<int>>? goBulkIssueProperties = null,
        Action<string, string>? showToast = null,
        Action<IReadOnlyList<int>>? goBulkSeriesProperties = null,
        Action? goLibraryFolders = null,
        Action<int>? openCollectionProperties = null,
        Action<int>? goBookDetailForBook = null,
        LibraryFolderScanner? libraryScanner = null,
        Action<string?, Action<string>>? promptForName = null,
        WorkspaceService? workspaceService = null,
        Action<int, bool>? enqueueMetadataWriteBack = null,
        IActivityService? activity = null,
        bool loadOnConstruction = true,
        ITrackerAutoSyncService? trackerAutoSync = null,
        ListLayoutService? listLayoutService = null)
    {
        _tileScaleSubscription = Services.TileScale.Subscribe(this, () => Avalonia.Threading.Dispatcher.UIThread.Post(RaiseTileSizes));
        _trackerAutoSync = trackerAutoSync ?? NoOpTrackerAutoSyncService.Instance;
        _activity = activity ?? new ActivityService();
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack ?? ((_, _) => { });
        _goDetail = goDetail;
        _goReaderForIssue = goReaderForIssue;
        _goToNewIssueProperties = goToNewIssueProperties;
        _onQuickRate = onQuickRate ?? (_ => { });
        _goIssueProperties = goIssueProperties ?? (_ => { });
        _goBulkIssueProperties = goBulkIssueProperties ?? (_ => { });
        _showToast = showToast ?? ((_, _) => { });
        _goBulkSeriesProperties = goBulkSeriesProperties ?? (_ => { });
        _goLibraryFolders = goLibraryFolders ?? (() => { });
        _openCollectionProperties = openCollectionProperties ?? (_ => { });
        _goBookDetailForBook = goBookDetailForBook ?? (_ => { });
        _libraryScanner = libraryScanner ?? new LibraryFolderScanner();
        _promptForName = promptForName ?? ((_, _) => { });
        _workspaceService = workspaceService ?? new WorkspaceService();
        Workspaces = new ObservableCollection<WorkspaceRow>();
        Covers = new BulkObservableCollection<SeriesCardSample>();
        Groups = new BulkObservableCollection<SeriesCardGroup>();
        FlatCovers = new BulkObservableCollection<object>();
        ContentTypes = new BulkObservableCollection<ContentTypeSummary>();
        Collections = new BulkObservableCollection<CollectionSummary>();
        CollectionTiles = new BulkObservableCollection<LibraryTile>();
        ExistingSeriesNames = new BulkObservableCollection<string>();
        ReadingLists = new ObservableCollection<ReadingListOption>();
        DetailsColumns = new ObservableCollection<DetailsColumn>();
        SearchSuggestions = new BulkObservableCollection<SearchSuggestion>();
        IssueList = new IssueListScreenViewModel(goReaderForIssue, isSelected: Selection.IsSelected);
        IssueList.AutoRender = false;
        IssueList.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(IssueListScreenViewModel.SortField) or nameof(IssueListScreenViewModel.IsGrouped))
            {
                OnPropertyChanged(nameof(ShowAlphabetIndex));
            }

            if (e.PropertyName is nameof(IssueListScreenViewModel.HasAnyResults))
            {
                OnPropertyChanged(nameof(HasAnyResults));
            }

            if (e.PropertyName is nameof(IssueListScreenViewModel.SortField) or nameof(IssueListScreenViewModel.SortDirection))
            {
                OnPropertyChanged(nameof(ActiveSortLabel));
            }

            if (e.PropertyName is nameof(IssueListScreenViewModel.GroupField))
            {
                OnPropertyChanged(nameof(ActiveGroupLabel));
            }

            if (e.PropertyName is nameof(IssueListScreenViewModel.SortField)
                or nameof(IssueListScreenViewModel.SortDirection)
                or nameof(IssueListScreenViewModel.GroupField)
                or nameof(IssueListScreenViewModel.IsGrouped)
                or nameof(IssueListScreenViewModel.HasAnyResults))
            {
                RaiseChipAndEmptyState();
            }

            if (e.PropertyName is nameof(IssueListScreenViewModel.SortField)
                or nameof(IssueListScreenViewModel.SortDirection)
                or nameof(IssueListScreenViewModel.GroupField))
            {
                OnPropertyChanged(nameof(IsGrouped));
                OnPropertyChanged(nameof(ActiveSortLabel));
                OnPropertyChanged(nameof(ActiveGroupLabel));
                if (_constructed && !_applyingListLayout)
                {
                    SaveLibrarySettings();
                    RebuildView(ViewTrigger.SortGroup);
                }
            }
        };
        _suppressWorkspaceTracking = true;
        LoadLibrarySettings();
        _suppressWorkspaceTracking = false;
        InitializeDetailsColumns();
        InitializeListLayouts(listLayoutService);

        _browseHistory.AddAtCursor(CurrentBrowseState());

        if (loadOnConstruction)
        {
            LoadFromDatabase();
        }
        RefreshWorkspaces();
        _constructed = true;

        _panoramaReflowTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _panoramaReflowTimer.Tick += (_, _) =>
        {
            _panoramaReflowTimer!.Stop();
            if (IsPanoramaGrid)
            {
                _projection = null;
                RebuildView(ViewTrigger.Panorama);
            }
        };
        CoverAspectRatioStore.RatiosLearned += (_, _) =>
            Dispatcher.UIThread.Post(() =>
            {
                if (IsPanoramaGrid)
                {
                    _panoramaReflowTimer!.Stop();
                    _panoramaReflowTimer!.Start();
                }
            });
    }

    private readonly DispatcherTimer? _panoramaReflowTimer;

    private bool _constructed;

    private LibraryBrowseState CurrentBrowseState() => new(_activeContentType, _activeCollectionId, SearchQuery);

    public bool CanBrowsePrevious => _browseHistory.CanMoveCursorPrevious;
    public bool CanBrowseNext => _browseHistory.CanMoveCursorNext;

    private void RaiseBrowseHistoryChanged()
    {
        OnPropertyChanged(nameof(CanBrowsePrevious));
        OnPropertyChanged(nameof(CanBrowseNext));
    }

    private void PushBrowseHistory()
    {
        if (_isNavigatingHistory)
        {
            return;
        }

        _browseHistory.AddAtCursor(CurrentBrowseState());
        RaiseBrowseHistoryChanged();
    }

    private void ApplyBrowseState(LibraryBrowseState state)
    {
        _isNavigatingHistory = true;
        try
        {
            _activeContentType = state.ActiveContentType;
            _activeCollectionId = state.ActiveCollectionId;
            using (var context = PaperbunkrDb.CreateContext())
            {
                _activeCollectionMembers = _activeCollectionId is int browseCollectionId
                    ? new List<CollectionMember>(CollectionResolver.GetMembers(context, browseCollectionId))
                    : new List<CollectionMember>();
            }

            ApplyLayoutForSelection();
            SearchQuery = state.SearchQuery;
            SaveLibrarySettings();
            RebuildView();
        }
        finally
        {
            _isNavigatingHistory = false;
        }

        RaiseBrowseHistoryChanged();
    }

    [RelayCommand]
    private void BrowsePrevious()
    {
        var node = _browseHistory.MoveCursorPrevious();
        if (node is not null)
        {
            ApplyBrowseState(node.Value);
        }
    }

    [RelayCommand]
    private void BrowseNext()
    {
        var node = _browseHistory.MoveCursorNext();
        if (node is not null)
        {
            ApplyBrowseState(node.Value);
        }
    }

    internal void FlushSearchHistoryDebounce()
    {
        if (_searchHistoryDebounceTimer is null)
        {
            return;
        }

        _searchHistoryDebounceTimer.Stop();
        OnSearchSettled();
    }

    public IssueListScreenViewModel IssueList { get; }

    private void LoadLibrarySettings()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();

#pragma warning disable MVVMTK0034
        _granularity = settings.LibraryGranularity;
        _viewMode = settings.LibraryViewMode;
        _gridCoverFit = settings.LibraryGridCoverFit;
        _isLibraryPreviewPanelVisible = settings.IsLibraryPreviewPanelVisible;
        _libraryPreviewPanelWidth = settings.LibraryPreviewPanelWidth;
        _collapsedPreviewSections = ParseCollapsedSections(settings.LibraryPreviewCollapsedSections);
        _gridDensity = settings.LibraryGridDensity;
        _showTileTitles = settings.LibraryShowTileTitles;
        _showUnreadBadge = settings.LibraryShowUnreadBadge;
        _showCollectionBadges = settings.ShowCollectionBadges;
        _isBannerSlimPinned = settings.CollectionBannerSlim;
        _showPublisherBadge = settings.LibraryShowPublisherBadge;
        _showLanguageBadge = settings.LibraryShowLanguageBadge;
        _useLanguageIcon = settings.LibraryUseLanguageIcon;
        _showContinueReadingButton = settings.LibraryShowContinueReadingButton;
        _searchQuery = settings.LibrarySearchQuery ?? string.Empty;
        _searchMode = settings.LibrarySearchMode;
        _filterUnreadOnly = settings.LibraryFilterUnreadOnly;
        _activeLens = settings.LibraryLens;
        _filterMissingIssues = settings.LibraryFilterMissingIssues;
        _filterTrackedOnly = settings.LibraryFilterTrackedOnly;
        _detailsColumnsSetting = settings.LibraryDetailsColumns;
        _activeWorkspaceId = settings.LibraryActiveWorkspaceId;
        _dogEarThumbnails = settings.DogEarThumbnails;
        _numericRatingThumbnails = settings.NumericRatingThumbnails;
#pragma warning restore MVVMTK0034

        CosmeticThumbnailSettings.RefreshFrom(settings);
        SmoothScrollSettings.Apply(settings);

        _recentSearches = DeserializeRecentSearches(settings.LibraryRecentSearches);

        CanWriteMetadataToFiles = settings.WriteMetadataToFiles;

        if (settings.LibraryActiveCollectionId is int collectionId &&
            context.Collections.Any(c => c.Id == collectionId))
        {
            _activeCollectionId = collectionId;
        }
        else
        {
            _activeContentType = settings.LibraryActiveContentType;
        }

        IssueList.SortField = settings.LibraryIssueListSortField;
        IssueList.SortDirection = settings.LibraryIssueListSortDirection;
        IssueList.GroupField = settings.LibraryIssueListGroupField;
        IssueList.SortVirtualTagId = settings.LibrarySortVirtualTagId;
        IssueList.GroupVirtualTagId = settings.LibraryGroupVirtualTagId;
    }

    private void DropActiveWorkspaceLabel()
    {
        if (!_suppressWorkspaceTracking && _activeWorkspaceId is not null)
        {
            _activeWorkspaceId = null;
            OnPropertyChanged(nameof(ActiveWorkspaceLabel));
            for (int i = 0; i < Workspaces.Count; i++)
            {
                if (Workspaces[i].IsActive)
                {
                    Workspaces[i] = Workspaces[i] with { IsActive = false };
                }
            }
        }
    }

    private void PersistSearchStateDebounced()
    {
        string? query = string.IsNullOrEmpty(SearchQuery) ? null : SearchQuery;
        var mode = SearchMode;
        ViewScheduler.Debounce("library-search-save", SearchSettingsSaveDebounce, () => WriteSearchSettings(query, mode));
    }

    private static void WriteSearchSettings(string? query, SearchMode mode)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.LibrarySearchQuery = query;
        settings.LibrarySearchMode = mode;
        context.SaveChanges();
    }

    private void SaveLibrarySettings()
    {
        DropActiveWorkspaceLabel();

        using var quiet = Paperbunkr.Data.DataChangeStamp.Suppress();
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();

        settings.LibraryActiveWorkspaceId = _activeWorkspaceId;
        settings.LibraryGranularity = Granularity;
        settings.LibraryIssueListSortField = IssueList.SortField;
        settings.LibraryIssueListSortDirection = IssueList.SortDirection;
        settings.LibraryIssueListGroupField = IssueList.GroupField;
        settings.LibrarySortVirtualTagId = IssueList.SortVirtualTagId;
        settings.LibraryGroupVirtualTagId = IssueList.GroupVirtualTagId;
        settings.LibraryViewMode = ViewMode;
        settings.LibraryGridCoverFit = GridCoverFit;
        settings.IsLibraryPreviewPanelVisible = IsLibraryPreviewPanelVisible;
        settings.LibraryPreviewPanelWidth = LibraryPreviewPanelWidth;
        settings.LibraryGridDensity = GridDensity;
        settings.LibraryShowTileTitles = ShowTileTitles;
        settings.LibraryShowUnreadBadge = ShowUnreadBadge;
        settings.LibraryShowPublisherBadge = ShowPublisherBadge;
        settings.LibraryShowLanguageBadge = ShowLanguageBadge;
        settings.LibraryUseLanguageIcon = UseLanguageIcon;
        settings.LibraryShowContinueReadingButton = ShowContinueReadingButton;
        settings.DogEarThumbnails = DogEarThumbnails;
        settings.NumericRatingThumbnails = NumericRatingThumbnails;
        settings.LibrarySearchQuery = string.IsNullOrEmpty(SearchQuery) ? null : SearchQuery;
        settings.LibrarySearchMode = SearchMode;
        settings.LibraryActiveContentType = _activeContentType;
        settings.LibraryActiveCollectionId = _activeCollectionId;
        settings.LibraryFilterUnreadOnly = FilterUnreadOnly;
        settings.LibraryLens = ActiveLens;
        settings.LibraryFilterMissingIssues = FilterMissingIssues;
        settings.LibraryFilterTrackedOnly = FilterTrackedOnly;
        settings.LibraryDetailsColumns = DetailsColumns.Count == 0 ? _detailsColumnsSetting : SerializeDetailsColumns();
        settings.LibraryRecentSearches = _recentSearches.Count == 0 ? null : JsonSerializer.Serialize(_recentSearches);

        try
        {
            context.SaveChanges();
        }
        catch (DbUpdateException ex) when (PaperbunkrDbContext.IsTransientLockError(ex))
        {
        }

        ListLayouts?.TrackChange();
    }

    private static List<string> DeserializeRecentSearches(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<string>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch (JsonException)
        {
            return new List<string>();
        }
    }

    private string? _detailsColumnsSetting;

    public ObservableCollection<DetailsColumn> DetailsColumns { get; }

    public event EventHandler? DetailsColumnsChanged;

    private void InitializeDetailsColumns()
    {
        var visibleFields = ParseDetailsColumnsSetting(_detailsColumnsSetting);
        var visibleSet = visibleFields.ToHashSet();

        foreach (var field in visibleFields)
        {
            AddDetailsColumn(field, isVisible: true);
        }

        foreach (var descriptor in IssueListFieldCatalog.ColumnFields)
        {
            if (!visibleSet.Contains(descriptor.Field))
            {
                AddDetailsColumn(descriptor.Field, isVisible: false);
            }
        }
    }

    private static readonly HashSet<IssueListSortField> WideDetailsColumns = new()
    {
        IssueListSortField.Title, IssueListSortField.Series, IssueListSortField.FilePath,
        IssueListSortField.FileDirectory, IssueListSortField.FileName, IssueListSortField.Characters,
        IssueListSortField.Teams, IssueListSortField.Locations,
    };

    private void AddDetailsColumn(IssueListSortField field, bool isVisible)
    {
        if (!IssueListFieldCatalog.SortFields.TryGetValue(field, out var descriptor) || descriptor.Display is null)
        {
            return;
        }

        var column = new DetailsColumn
        {
            Field = field,
            DisplayName = descriptor.DisplayName,
            IsVisible = isVisible,
            Width = DetailsColumnWidthFor(field),
        };
        column.PropertyChanged += OnDetailsColumnChanged;
        DetailsColumns.Add(column);
    }

    private void OnDetailsColumnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DetailsColumn.IsVisible) && !_applyingListLayout)
        {
            SaveLibrarySettings();
            DetailsColumnsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static List<IssueListSortField> ParseDetailsColumnsSetting(string? setting)
    {
        var result = new List<IssueListSortField>();
        if (!string.IsNullOrWhiteSpace(setting))
        {
            var eligible = IssueListFieldCatalog.ColumnFields.Select(d => d.Field).ToHashSet();
            foreach (var token in setting.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Enum.TryParse<IssueListSortField>(token, out var field) && eligible.Contains(field) && !result.Contains(field))
                {
                    result.Add(field);
                }
            }
        }

        return result.Count > 0 ? result : IssueListFieldCatalog.DefaultDetailsColumns.ToList();
    }

    private string SerializeDetailsColumns() =>
        string.Join(",", DetailsColumns.Where(c => c.IsVisible).Select(c => c.Field.ToString()));

    [RelayCommand]
    private void SetDetailsSort(IssueListSortField field)
    {
        if (IssueList.SortField == field)
        {
            IssueList.ToggleSortDirectionCommand.Execute(null);
        }
        else
        {
            IssueList.SetSortFieldCommand.Execute(field);
        }
    }

    public BulkObservableCollection<string> ExistingSeriesNames { get; }

    public ObservableCollection<ReadingListOption> ReadingLists { get; }

    [ObservableProperty]
    private string _newIssueSeriesName = string.Empty;

    [ObservableProperty]
    private string _newIssueNumber = string.Empty;

    [ObservableProperty]
    private ContentType _newIssueContentType = ContentType.Comic;

    [ObservableProperty]
    private ReadingMode _newIssueReadingMode = ReadingMode.RightToLeft;

    public bool ShowAddReadingModePicker => NewIssueContentType is ContentType.Manga or ContentType.Manhua or ContentType.Manhwa;

    partial void OnNewIssueContentTypeChanged(ContentType value) => OnPropertyChanged(nameof(ShowAddReadingModePicker));

    [RelayCommand]
    private void SetNewIssueContentType(ContentType type) => NewIssueContentType = type;

    [RelayCommand]
    private void SetNewIssueReadingMode(ReadingMode mode) => NewIssueReadingMode = mode;

    public static IReadOnlyList<string> AlphabetIndexLetters { get; } =
        Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).Append("#").ToList();

    public BulkObservableCollection<ContentTypeSummary> ContentTypes { get; }

    public BulkObservableCollection<CollectionSummary> Collections { get; }

    public BulkObservableCollection<LibraryTile> CollectionTiles { get; }

    public bool IsCollectionView => _activeCollectionId is not null && _activeCollectionHasNonSeriesMembers;

    [ObservableProperty]
    private int _allSeriesCount;

    public bool IsAllSeriesActive => _activeContentType is null && _activeCollectionId is null;

    public bool HasCollections => Collections.Count > 0;

    public bool ShowChipsRow => HasCollections || ShowSearchScopeChip;

    public BulkObservableCollection<SeriesCardSample> Covers { get; }

    public event Action<int>? ScrollToIndexRequested;

    public void RequestScrollIntoView(string? sharedKey)
    {
        if (sharedKey is null)
        {
            return;
        }

        int index;
        if (sharedKey.StartsWith("series-cover:", StringComparison.Ordinal) &&
            int.TryParse(sharedKey.AsSpan("series-cover:".Length), out int seriesId))
        {
            index = FindIndex(Covers, c => c.SeriesId == seriesId);
        }
        else if (sharedKey.StartsWith("issue-cover:", StringComparison.Ordinal) &&
                 int.TryParse(sharedKey.AsSpan("issue-cover:".Length), out int issueId))
        {
            index = FindIndex(IssueList.Rows, r => r.Id == issueId);
        }
        else
        {
            return;
        }

        if (index >= 0)
        {
            ScrollToIndexRequested?.Invoke(index);
        }
    }

    private static int FindIndex<T>(ObservableCollection<T> items, Func<T, bool> predicate)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (predicate(items[i]))
            {
                return i;
            }
        }

        return -1;
    }

    public BulkObservableCollection<SeriesCardGroup> Groups { get; }

    public BulkObservableCollection<object> FlatCovers { get; }

    public bool IsGrouped => IssueList.IsGrouped;

    [ObservableProperty]
    private LibraryContentGranularity _granularity = LibraryContentGranularity.Issue;

    public bool IsSeriesGranularity => Granularity == LibraryContentGranularity.Series;
    public bool IsIssueGranularity => Granularity == LibraryContentGranularity.Issue;

    partial void OnGranularityChanged(LibraryContentGranularity value)
    {
        if (value == LibraryContentGranularity.Series)
        {
            ClearSelection();
        }
        else
        {
            ClearSeriesSelection();
        }


        OnPropertyChanged(nameof(IsSeriesGranularity));
        OnPropertyChanged(nameof(IsIssueGranularity));
        OnPropertyChanged(nameof(HasAnyResults));
        OnPropertyChanged(nameof(ShowAlphabetIndex));
        RaiseChipAndEmptyState();
        RaisePreviewGranularityChanged();
        RaiseToggleScopesChanged();
        SaveLibrarySettings();
    }

    [RelayCommand]
    private void SetGranularity(LibraryContentGranularity granularity) => Granularity = granularity;

    public bool HasAnyResults => IsCollectionView ? CollectionTiles.Count > 0 : IsSeriesGranularity ? (Covers.Count > 0 || Groups.Count > 0) : IssueList.HasAnyResults;

    public string ActiveSortLabel => IssueList.SortLabelWithDirection;

    public string ActiveGroupLabel => IssueList.GroupFieldLabel;

    [ObservableProperty]
    private bool _hasThumbnailOverlayPlugin;

    public void RefreshPluginState() => HasThumbnailOverlayPlugin = Paperbunkr.App.Views.AsyncPluginOverlayImage.HasOverlayCommands;

    public void LoadFromDatabase()
    {
        MarkLoadStarted();
        ApplyLibrary(ReadLibrary(_activeCollectionId));
    }

    private long _loadedAtStamp = -1;
    private DateTime _loadedAtUtc;

    private void MarkLoadStarted()
    {
        _loadedAtStamp = DataChangeStamp.Current;
        _loadedAtUtc = DateTime.UtcNow;
    }

    internal static readonly TimeSpan SnapshotMaxAge = TimeSpan.FromMinutes(10);

    public bool IsCurrent => _loadedAtStamp == DataChangeStamp.Current && DateTime.UtcNow - _loadedAtUtc < SnapshotMaxAge;

    public bool ReloadInBackground { get; set; }

    public void ReloadAfterChange()
    {
        if (!ReloadInBackground)
        {
            LoadFromDatabase();
            return;
        }

        if (IsCurrent)
        {
            RefreshPluginState();
            return;
        }

        _ = LoadFromDatabaseAsync();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyPropertyChangedFor(nameof(ShowCollectionEmptyState))]
    private bool _isLoadingLibrary;

    public async Task LoadFromDatabaseAsync()
    {
        long startedAt = _dataVersion;
        int? collectionId = _activeCollectionId;
        bool first = _allSeries.Count == 0;
        try
        {
            IsLoadingLibrary = first;
            _backgroundLoadPending = true;
            MarkLoadStarted();
            var load = await Task.Run(() => ReadLibrary(collectionId)).ConfigureAwait(true);
            _backgroundLoadPending = false;
            IsLoadingLibrary = false;
            if (_dataVersion != startedAt)
            {
                return;
            }

            if (_activeCollectionId != collectionId)
            {
                LoadFromDatabase();
                return;
            }

            ApplyLibrary(load, computeViewInBackground: true);
        }
        catch (Exception ex)
        {
            _backgroundLoadPending = false;
            IsLoadingLibrary = false;
            DiagnosticsService.LogMilestone($"Library async load failed ({ex.GetType().Name}: {ex.Message}) - loading synchronously.");
            if (_dataVersion == startedAt)
            {
                LoadFromDatabase();
            }
        }
    }

    private bool _backgroundLoadPending;

    public void EnsureLoadedNow()
    {
        if (_backgroundLoadPending)
        {
            LoadFromDatabase();
        }
    }

    private sealed record LibraryLoad(
        List<Series> Series,
        List<VirtualTagDefinition> VirtualTags,
        List<Collection> Collections,
        bool CanWriteMetadataToFiles,
        Dictionary<SearchMode, SuggestionCandidateList> SuggestionIndex,
        List<CollectionMember> ActiveCollectionMembers,
        Dictionary<int, int> CollectionMemberCounts,
        List<ReadingListOption> ReadingLists,
        Dictionary<int, CollectionProgress> CollectionProgress,
        bool ShowCollectionProgress,
        CollectionRowDensity CollectionRowDensity,
        CollectionDotShape CollectionDotShape,
        CollectionMemberships? CollectionMemberships);

    private static LibraryLoad ReadLibrary(int? activeCollectionId)
    {

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series
            .Include(s => s.Issues).ThenInclude(i => i.Tags)
            .Include(s => s.Issues).ThenInclude(i => i.MetadataProposals)
            .Include(s => s.CollectionItems)
            .Include(s => s.TrackingLinks)
            .Include(s => s.Titles)
            .Include(s => s.RemoteSource)
            .AsNoTracking()
            .AsSplitQuery()
            .OrderBy(s => s.SortName ?? s.Name)
            .ToList();

        var virtualTags = context.VirtualTagDefinitions
            .Where(t => t.IsEnabled)
            .OrderBy(t => t.SortOrder)
            .ToList();

        var collections = CollectionOrdering.Apply(context.Collections.Include(c => c.Items).AsNoTracking().AsSplitQuery()).ToList();

        var loadSettings = context.GetOrCreateAppSettings();
        bool canWrite = loadSettings.WriteMetadataToFiles;

        var collectionProgress = loadSettings.ShowCollectionProgress
            ? CollectionProgressResolver.GetProgress(context, collections.Select(c => c.Id).ToList()).ToDictionary(p => p.Key, p => p.Value)
            : new Dictionary<int, CollectionProgress>();

        var suggestionIndex = BuildSuggestionIndex(context, series);

        var activeMembers = activeCollectionId is int loadCollectionId
            ? new List<CollectionMember>(CollectionResolver.GetMembers(context, loadCollectionId))
            : new List<CollectionMember>();

        var memberCounts = collections.ToDictionary(
            c => c.Id,
            c => c.IsSmart ? CollectionResolver.GetMembers(context, c.Id).Count : c.Items.Count);

        var readingLists = context.ReadingLists.OrderBy(l => l.SortOrder)
            .Select(l => new ReadingListOption { Id = l.Id, Name = l.Name })
            .ToList();

        var memberships = loadSettings.ShowCollectionBadges ? CollectionMembershipResolver.GetMemberships(context) : null;

        return new LibraryLoad(series, virtualTags, collections, canWrite, suggestionIndex, activeMembers, memberCounts, readingLists,
            collectionProgress, loadSettings.ShowCollectionProgress, loadSettings.CollectionRowDensity, loadSettings.CollectionDotShape, memberships);
    }

    private void ApplyLibrary(LibraryLoad load, bool computeViewInBackground = false)
    {
        RefreshPluginState();

        _dataVersion++;
        _projection = null;

        _allSeries = load.Series;

        _remoteSeriesIds = _allSeries.Where(s => s.RemoteSourceId is not null).Select(s => s.Id).ToHashSet();
        _remoteIssueIds = _allSeries.SelectMany(s => s.Issues).Where(i => i.RemoteSourceId is not null).Select(i => i.Id).ToHashSet();
        RefreshSourceOptions();

        IssueList.SetVirtualTags(load.VirtualTags);

        CoverAspectRatioStore.Prime(
            _allSeries.SelectMany(s => s.Issues)
                .Where(i => i.CoverAspectRatio is double r && r > 0)
                .Select(i => (i.Id, i.CoverAspectRatio!.Value)));

        _allCollections = load.Collections;
        CanWriteMetadataToFiles = load.CanWriteMetadataToFiles;
        _suggestionIndex = load.SuggestionIndex;
        _activeCollectionMembers = load.ActiveCollectionMembers;
        _collectionMemberCounts = load.CollectionMemberCounts;
        _collectionProgress = load.CollectionProgress;
        if (load.CollectionMemberships is { } memberships)
        {
            CollectionBadgeStore.Set(memberships, _allCollections);
        }
        else
        {
            CollectionBadgeStore.Clear();
        }
        IsCompactCollections = load.CollectionRowDensity == CollectionRowDensity.Compact;
        IsSquircleCollectionDots = load.CollectionDotShape == CollectionDotShape.Squircle;

        ReadingLists.Clear();
        foreach (var list in load.ReadingLists)
        {
            ReadingLists.Add(list);
        }

        if (computeViewInBackground)
        {
            RebuildSidebar();
            var request = CaptureViewRequest(ViewTrigger.Full);
            ViewScheduler.Schedule(TimeSpan.Zero, ct => ComputeView(request, ct), result => ApplyView(result, request));
        }
        else
        {
            RebuildView();
        }

        KickCoverReconcile();
    }

    private static Dictionary<SearchMode, SuggestionCandidateList> BuildSuggestionIndex(PaperbunkrDbContext context, List<Series> allSeries)
    {
        var allIssues = allSeries.SelectMany(s => s.Issues).ToList();

        static List<string> DistinctValues(IEnumerable<string?> values) =>
            values.Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        var seriesValues = DistinctValues(
            allSeries.Select(s => s.Name)
                .Concat(allSeries.SelectMany(s => s.Titles.Select(t => t.Value)))
                .Concat(allIssues.Select(i => i.AlternateSeries))
                .Concat(allIssues.Select(i => i.SeriesGroup))
                .Concat(allIssues.Select(i => i.StoryArc)));

        var writerValues = DistinctValues(allIssues.Select(i => i.Writer));

        var artistValues = DistinctValues(allIssues.SelectMany(i => new[]
        {
            i.Writer, i.Penciller, i.Inker, i.Colorist, i.Editor, i.Translator, i.Letterer, i.CoverArtist,
        }));

        var tagValues = allIssues.SelectMany(i => i.Tags).Where(t => t.Field == IssueTagField.Tags).Select(t => t.Value);
        var characterValues = context.Characters.Select(c => c.Name).ToList();
        var descriptiveValues = DistinctValues(
            tagValues
                .Concat(characterValues)
                .Concat(allIssues.Select(i => i.MainCharacterOrTeam))
                .Concat(allIssues.Select(i => i.Teams))
                .Concat(allIssues.Select(i => i.Locations)));

        var catalogValues = DistinctValues(allIssues.SelectMany(i => new[] { i.BookOwner, i.BookStore, i.BookLocation }));

        var allValues = DistinctValues(seriesValues.Concat(writerValues).Concat(artistValues).Concat(descriptiveValues).Concat(catalogValues));

        return new Dictionary<SearchMode, SuggestionCandidateList>
        {
            [SearchMode.Series] = new SuggestionCandidateList(seriesValues),
            [SearchMode.Writer] = new SuggestionCandidateList(writerValues),
            [SearchMode.Artists] = new SuggestionCandidateList(artistValues),
            [SearchMode.Descriptive] = new SuggestionCandidateList(descriptiveValues),
            [SearchMode.Catalog] = new SuggestionCandidateList(catalogValues),
            [SearchMode.All] = new SuggestionCandidateList(allValues),
        };
    }

    private enum ViewTrigger
    {
        Full,

        SearchText,

        SearchMode,

        Filter,

        SortGroup,

        Panorama,

        Invalidate,
    }

    private sealed record ViewRequest(
        LibraryViewInputs Inputs,
        LibraryProjection? Projection,
        IReadOnlyList<Series> Series,
        IReadOnlyList<VirtualTagDefinition> VirtualTags,
        long DataVersion,
        bool ScrollToTop,
        bool PlayEntrance);

    private void RebuildSidebar()
    {
        var series = _allSeries;

        AllSeriesCount = series.Count;

        ExistingSeriesNames.ReplaceAll(series.Select(s => s.Name).Distinct().OrderBy(n => n).ToList());

        ContentTypes.ReplaceAll(series.GroupBy(s => s.ContentType).OrderBy(g => g.Key).Select(group => new ContentTypeSummary
        {
            ContentType = group.Key,
            Name = group.Key.ToString(),
            Count = group.Count(),
            IsActive = _activeContentType == group.Key,
        }).ToList());

        bool anyPinned = _allCollections.Any(c => c.IsPinned);
        bool dividerPlaced = false;
        Collections.ReplaceAll(_allCollections.Select(collection =>
        {
            int cid = collection.Id;
            bool firstUnpinned = anyPinned && !collection.IsPinned && !dividerPlaced;
            dividerPlaced |= firstUnpinned;
            double? progress = _collectionProgress.TryGetValue(collection.Id, out var p) && p.Total > 0 ? p.Fraction : null;
            return new CollectionSummary
            {
                Id = collection.Id,
                Name = collection.Name,
                Count = _collectionMemberCounts.GetValueOrDefault(collection.Id, collection.Items.Count),
                AccentColor = collection.AccentColor,
                IsActive = _activeCollectionId == collection.Id,
                IsSmart = collection.IsSmart,
                IconGlyph = collection.IconGlyph,
                IsPinned = collection.IsPinned,
                IsFirstUnpinned = firstUnpinned,
                ProgressFraction = progress,
                ProgressText = progress is double f && _collectionProgress.TryGetValue(collection.Id, out var pp)
                    ? $"{Math.Round(f * 100):0}% read ({pp.Read} of {pp.Total})"
                    : null,
                DeleteConfirm = new TwoStepConfirm(() => DeleteCollection(cid), idleLabel: "Delete", armedLabel: "Confirm delete?"),
            };
        }).ToList());

        CollectionBadgeStore.Suppressed = _activeCollectionId is not null;
        RefreshCollectionBanner();

        bool wasCollectionView = IsCollectionView;
        _activeCollectionHasNonSeriesMembers = _activeCollectionId is not null
            && _activeCollectionMembers.Any(m => m.Kind != CollectionMemberKind.Series);
        if (wasCollectionView != IsCollectionView)
        {
            RaiseCollectionViewChanged();
        }

        if (IsCollectionView)
        {
            var manual = _activeCollectionMembers.Where(m => m.CollectionItemId is not null);
            var ruleMatched = _activeCollectionMembers
                .Where(m => m.CollectionItemId is null)
                .OrderBy(m => m.Kind)
                .ThenBy(m => m.DisplayTitle, StringComparer.OrdinalIgnoreCase);
            CollectionTiles.ReplaceAll(manual.Concat(ruleMatched).Select(LibraryTile.FromMember).ToList());
        }
        else
        {
            CollectionTiles.ReplaceAll(Array.Empty<LibraryTile>());
        }

        SyncMemberSelection();

        OnPropertyChanged(nameof(IsAllSeriesActive));
        OnPropertyChanged(nameof(HasContentTypeFilter));
        OnPropertyChanged(nameof(ContentTypeChipLabel));
        OnPropertyChanged(nameof(ShowClearChip));
        OnPropertyChanged(nameof(ShowContinueStrip));
        OnPropertyChanged(nameof(HasCollections));
        OnPropertyChanged(nameof(ShowChipsRow));
        RaiseFilterCount();
        RaiseShelf();
        OnPropertyChanged(nameof(ShelfCaption));
    }

    private void RebuildView(ViewTrigger trigger = ViewTrigger.Full)
    {
        if (trigger == ViewTrigger.Full)
        {
            RebuildSidebar();
        }

        var request = CaptureViewRequest(trigger);
        if (trigger == ViewTrigger.Full)
        {
            ViewScheduler.RunNow(ct => ComputeView(request, ct), result => ApplyView(result, request));
            return;
        }

        var debounce = trigger == ViewTrigger.SearchText && request.Inputs.EffectiveQuery.Length > 0
            ? SearchTextDebounce
            : TimeSpan.Zero;
        ViewScheduler.Schedule(debounce, ct => ComputeView(request, ct), result => ApplyView(result, request));
    }

    private ViewRequest CaptureViewRequest(ViewTrigger trigger)
    {
        string effectiveQuery = string.Empty;
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var (_, effective) = ParseFieldPrefix(SearchQuery.Trim());
            if (!string.IsNullOrWhiteSpace(effective))
            {
                effectiveQuery = effective.Trim();
            }
        }

        IReadOnlySet<int>? collectionSeriesIds = _activeContentType is null && _activeCollectionId is not null
            ? _activeCollectionMembers.Where(m => m.Kind == CollectionMemberKind.Series).Select(m => m.TargetId).ToHashSet()
            : null;

        var inputs = new LibraryViewInputs(
            _activeContentType,
            collectionSeriesIds,
            effectiveQuery,
            SearchMode,
            FilterTrackedOnly,
            FilterUnreadOnly,
            FilterMissingIssues,
            IssueList.CaptureSortGroupSpec(),
            SourceFilter,
            ActiveLens,
            PublisherFilter);

        return new ViewRequest(
            inputs,
            _projection,
            _allSeries,
            IssueList.VirtualTagDefinitions,
            _dataVersion,
            ScrollToTop: trigger is ViewTrigger.SearchText or ViewTrigger.SearchMode || (trigger == ViewTrigger.Full && _isNavigatingHistory),
            PlayEntrance: trigger is ViewTrigger.Full or ViewTrigger.SortGroup);
    }

    private static LibraryViewResult ComputeView(ViewRequest request, CancellationToken cancellationToken)
    {
        var projection = request.Projection;
        LibraryProjection? built = null;
        if (projection is null)
        {
            built = projection = LibraryProjection.Build(request.Series, request.VirtualTags, request.DataVersion, cancellationToken);
        }

        return LibraryViewPipeline.Compute(request.Inputs, projection, built, cancellationToken);
    }

    private void ApplyView(LibraryViewResult result, ViewRequest request)
    {
        if (result.BuiltProjection is { } built && _projection is null && built.DataVersion == _dataVersion)
        {
            _projection = built;
        }

        SyncSelection(result);

        if (result.IsGrouped)
        {
            var groups = new List<SeriesCardGroup>(result.CardGroups.Count);
            var flat = new List<object>();
            foreach (var group in result.CardGroups)
            {
                groups.Add(new SeriesCardGroup { Header = group.Header, Items = new ObservableCollection<SeriesCardSample>(group.Items) });
                flat.Add(new GridSectionHeader(group.Header, group.Items.Count));
                foreach (var card in group.Items)
                {
                    flat.Add(card);
                }
            }

            Covers.ReplaceAll(Array.Empty<SeriesCardSample>());
            Groups.ReplaceAll(groups);
            FlatCovers.ReplaceAll(flat);
        }
        else
        {
            Covers.ReplaceAll(result.Cards);
            Groups.ReplaceAll(Array.Empty<SeriesCardGroup>());
            FlatCovers.ReplaceAll(result.Cards);
        }

        IssueList.ApplyPrecomputed(result.Rows, result.RowGroups, result.IsGrouped);
        ReResolvePreview();

        _seriesLensCounts = result.SeriesLensCounts;
        _issueLensCounts = result.IssueLensCounts;
        RefreshContinueStrip();
        RaiseLensBindings();

        OnPropertyChanged(nameof(ShowAlphabetIndex));
        OnPropertyChanged(nameof(AlphabetIndex));
        OnPropertyChanged(nameof(HasAnyResults));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(EmptyStateMessage));
        OnPropertyChanged(nameof(EmptyStateActionLabel));
        OnPropertyChanged(nameof(EmptyStateActionCommand));

        PlayEntranceAnimation = false;
        if (request.PlayEntrance)
        {
            PlayEntranceAnimation = true;
        }

        if (request.ScrollToTop)
        {
            ScrollToTopRequested?.Invoke();
        }
    }

    private void PruneSelectionTo(LibraryViewResult result)
    {
        if (Selection.Count > 0)
        {
            var visibleIssueIds = new HashSet<int>(result.Rows.Select(r => r.Id));
            foreach (var group in result.RowGroups)
            {
                visibleIssueIds.UnionWith(group.Items.Select(r => r.Id));
            }

            if (Selection.PruneTo(visibleIssueIds))
            {
                SelectionCount = Selection.Count;
            }
        }

        if (SeriesSelection.Count > 0)
        {
            var visibleSeriesIds = new HashSet<int>(result.Cards.Select(c => c.SeriesId));
            foreach (var group in result.CardGroups)
            {
                visibleSeriesIds.UnionWith(group.Items.Select(c => c.SeriesId));
            }

            if (SeriesSelection.PruneTo(visibleSeriesIds))
            {
                SeriesSelectionCount = SeriesSelection.Count;
            }
        }
    }

    private void SyncSelection(LibraryViewResult result)
    {
        PruneSelectionTo(result);

        foreach (var row in result.Rows)
        {
            SyncRow(row);
        }

        foreach (var group in result.RowGroups)
        {
            foreach (var row in group.Items)
            {
                SyncRow(row);
            }
        }

        foreach (var card in result.Cards)
        {
            SyncCard(card);
        }

        foreach (var group in result.CardGroups)
        {
            foreach (var card in group.Items)
            {
                SyncCard(card);
            }
        }

        void SyncRow(IssueListRow row)
        {
            bool selected = Selection.IsSelected(row.Id);
            if (row.IsSelected != selected)
            {
                row.IsSelected = selected;
            }
        }

        void SyncCard(SeriesCardSample card)
        {
            bool selected = SeriesSelection.IsSelected(card.SeriesId);
            if (card.IsSelected != selected)
            {
                card.IsSelected = selected;
            }
        }
    }

    private void InvalidateSeriesProjection(int seriesId, Action<Series> patch)
    {
        var series = _allSeries.FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        patch(series);
        _projection = _projection?.WithSeriesRebuilt(series, IssueList.VirtualTagDefinitions);
        RebuildView(ViewTrigger.Invalidate);
    }

    private HashSet<int> _remoteIssueIds = new();
    private HashSet<int> _remoteSeriesIds = new();

    private const string RemoteReadOnlyTitle = "Remote books are read-only";
    private const string RemoteReadOnlyDetail = "Books from another library can't be edited, scraped, organized or deleted here. You can read them, and your own progress is kept.";

    private bool BlockIfRemote(IEnumerable<int>? issueIds = null, IEnumerable<int>? seriesIds = null)
    {
        bool remote = (issueIds?.Any(_remoteIssueIds.Contains) ?? false) || (seriesIds?.Any(_remoteSeriesIds.Contains) ?? false);
        if (remote)
        {
            _showToast(RemoteReadOnlyTitle, RemoteReadOnlyDetail);
        }

        return remote;
    }

    private List<int> LocalIssuesOnly(IReadOnlyList<int> ids)
    {
        var local = ids.Where(id => !_remoteIssueIds.Contains(id)).ToList();
        if (local.Count != ids.Count)
        {
            _showToast(RemoteReadOnlyTitle, $"{ids.Count - local.Count} book(s) from a remote library were left out. {RemoteReadOnlyDetail}");
        }

        return local;
    }

    private List<int> LocalSeriesOnly(IReadOnlyList<int> ids)
    {
        var local = ids.Where(id => !_remoteSeriesIds.Contains(id)).ToList();
        if (local.Count != ids.Count)
        {
            _showToast(RemoteReadOnlyTitle, $"{ids.Count - local.Count} series from a remote library were left out. {RemoteReadOnlyDetail}");
        }

        return local;
    }

    private static int s_coverReconcileRunning;

    private static void KickCoverReconcile()
    {
        if (Interlocked.CompareExchange(ref s_coverReconcileRunning, 1, 0) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await new CoverThumbnailService().GenerateAllAsync(new Progress<(int Done, int Total)>());
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref s_coverReconcileRunning, 0);
            }
        });
    }

    private List<SeriesCardSample> SortCards(List<SeriesCardSample> cards)
    {
        var descriptor = IssueListFieldCatalog.SortFields.TryGetValue(IssueList.SortField, out var found)
            ? found
            : IssueListFieldCatalog.SortFields[IssueListSortField.Series];

        var result = cards.ToList();
        result.Sort((a, b) => descriptor.Compare(a.RepresentativeRow, b.RepresentativeRow));
        if (IssueList.SortDirection == SortDirection.Descending)
        {
            result.Reverse();
        }

        return result;
    }

    private IEnumerable<SeriesCardGroup> GroupCards(List<SeriesCardSample> cards)
    {
        if (!IssueListFieldCatalog.GroupFields.TryGetValue(IssueList.GroupField, out var descriptor))
        {
            return Enumerable.Empty<SeriesCardGroup>();
        }

        return cards
            .GroupBy(c => descriptor.GroupKey(c.RepresentativeRow))
            .OrderBy(g => g.Key, Comparer<string>.Create(descriptor.GroupOrder))
            .Select(g => new SeriesCardGroup { Header = g.Key, Items = new ObservableCollection<SeriesCardSample>(g) });
    }

    private bool MatchesSearch(Series s, string query) => SearchMode switch
    {
        SearchMode.Series => Contains(s.Name, query) || ContainsAnyTitle(s, query) || IssuesMatch(s, SearchMode.Series, query),
        SearchMode.Writer => IssuesMatch(s, SearchMode.Writer, query),
        SearchMode.Artists => IssuesMatch(s, SearchMode.Artists, query),
        SearchMode.Descriptive => IssuesMatch(s, SearchMode.Descriptive, query),
        SearchMode.File => IssuesMatch(s, SearchMode.File, query),
        SearchMode.Catalog => IssuesMatch(s, SearchMode.Catalog, query),
        _ => Contains(s.Name, query) || ContainsAnyTitle(s, query) || Contains(s.Publisher, query)
            || Contains(s.Genre, query) || IssuesMatch(s, SearchMode.All, query),
    };

    private static bool IssuesMatch(Series s, SearchMode mode, string query) =>
        s.Issues.Any(i => SearchFieldBundleCatalog.IssueFieldSelectors[mode](i).Any(v => Contains(v, query)));

    private static bool Contains(string? value, string query) =>
        !string.IsNullOrEmpty(value) && value.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsAnyTitle(Series s, string query) => s.Titles.Any(t => Contains(t.Value, query));

    [RelayCommand]
    private void SelectAllSeries()
    {
        _activeContentType = null;
        _activeCollectionId = null;
        _activeCollectionMembers = new List<CollectionMember>();
        ApplyLayoutForSelection();
        SaveLibrarySettings();
        RebuildView();
        PushBrowseHistory();
    }

    [RelayCommand]
    private void SelectContentType(ContentTypeSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        _activeContentType = summary.ContentType;
        _activeCollectionId = null;
        _activeCollectionMembers = new List<CollectionMember>();
        ApplyLayoutForSelection();
        SaveLibrarySettings();
        RebuildView();
        PushBrowseHistory();
    }

    [RelayCommand]
    private void SelectCollection(CollectionSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        _activeCollectionId = summary.Id;
        _activeContentType = null;

        using (var context = PaperbunkrDb.CreateContext())
        {
            _activeCollectionMembers = new List<CollectionMember>(CollectionResolver.GetMembers(context, summary.Id));
        }

        ApplyLayoutForSelection();
        SaveLibrarySettings();
        RebuildView();
        PushBrowseHistory();
    }

    public void SelectCollectionById(int collectionId) => SelectCollection(new CollectionSummary { Id = collectionId, Name = string.Empty });

    [RelayCommand]
    private void SelectCollectionMember(LibraryTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        switch (tile.Kind)
        {
            case LibraryTileKind.Series:
                _goDetail(tile.TargetId);
                break;
            case LibraryTileKind.Issue:
                _goReaderForIssue(tile.TargetId);
                break;
            case LibraryTileKind.Book:
                _goBookDetailForBook(tile.TargetId);
                break;
        }
    }

    [ObservableProperty]
    private bool _isCreatingCollection;

    [ObservableProperty]
    private string _newCollectionName = string.Empty;

    [RelayCommand]
    private void BeginCreateCollection()
    {
        NewCollectionName = string.Empty;
        IsCreatingCollection = true;
    }

    [RelayCommand]
    private void CancelCreateCollection() => IsCreatingCollection = false;

    [RelayCommand]
    private void CommitCreateCollection()
    {
        IsCreatingCollection = false;
        if (string.IsNullOrWhiteSpace(NewCollectionName))
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var collection = CollectionService.Create(context, NewCollectionName);
        LoadFromDatabase();
        SelectCollection(Collections.FirstOrDefault(c => c.Id == collection.Id));
    }

    [RelayCommand]
    private void MoveCollectionUp(CollectionSummary? summary) => ReorderCollection(summary, offset: -1);

    [RelayCommand]
    private void MoveCollectionDown(CollectionSummary? summary) => ReorderCollection(summary, offset: 1);

    private void ReorderCollection(CollectionSummary? summary, int offset)
    {
        if (summary is null)
        {
            return;
        }

        var ids = Collections.Select(c => c.Id).ToList();
        int index = ids.IndexOf(summary.Id);
        int newIndex = index + offset;
        if (index < 0 || newIndex < 0 || newIndex >= ids.Count)
        {
            return;
        }

        if (Collections[index].IsPinned != Collections[newIndex].IsPinned)
        {
            return;
        }

        (ids[index], ids[newIndex]) = (ids[newIndex], ids[index]);

        using var context = PaperbunkrDb.CreateContext();
        CollectionService.Reorder(context, ids);
        ReloadAfterChange();
    }

    public void MoveCollectionTo(CollectionSummary dragged, CollectionSummary target)
    {
        if (dragged.Id == target.Id || dragged.IsPinned != target.IsPinned)
        {
            return;
        }

        var ids = Collections.Select(c => c.Id).ToList();
        int from = ids.IndexOf(dragged.Id);
        int to = ids.IndexOf(target.Id);
        if (from < 0 || to < 0)
        {
            return;
        }

        ids.RemoveAt(from);
        ids.Insert(to, dragged.Id);

        using var context = PaperbunkrDb.CreateContext();
        CollectionService.Reorder(context, ids);
        ReloadAfterChange();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBannerVisible))]
    private CollectionBannerState? _activeCollectionBanner;

    public bool IsBannerVisible => ActiveCollectionBanner is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyPropertyChangedFor(nameof(ShowCollectionEmptyState))]
    private bool _isActiveCollectionEmpty;

    [ObservableProperty]
    private bool _isBannerDescriptionExpanded;

    [RelayCommand]
    private void ToggleBannerDescription() => IsBannerDescriptionExpanded = !IsBannerDescriptionExpanded;

    public const double BannerSlimScrollThreshold = 24;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBannerSlim))]
    private bool _isBannerSlimPinned;

    partial void OnIsBannerSlimPinnedChanged(bool value)
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            context.GetOrCreateAppSettings().CollectionBannerSlim = value;
            context.SaveChanges();
        }
        catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or InvalidOperationException or Microsoft.EntityFrameworkCore.DbUpdateException)
        {
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBannerSlim))]
    private bool _isBannerScrolled;

    public bool IsBannerSlim => IsBannerSlimPinned || IsBannerScrolled;

    [RelayCommand]
    private void ToggleBannerSlim() => IsBannerSlimPinned = !IsBannerSlimPinned;

    public void ReportListScroll(double offsetY)
    {
        if (offsetY > BannerSlimScrollThreshold)
        {
            IsBannerScrolled = true;
        }
        else if (offsetY <= 0.5)
        {
            IsBannerScrolled = false;
        }
    }

    [RelayCommand]
    private void EditActiveCollection()
    {
        if (_activeCollectionId is int id)
        {
            _openCollectionProperties(id);
        }
    }

    [RelayCommand]
    private void TogglePinActiveCollection()
    {
        if (ActiveCollectionBanner is not { } banner)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        CollectionService.SetPinned(context, banner.CollectionId, !banner.IsPinned);
        ReloadAfterChange();
    }

    private void RefreshCollectionBanner()
    {
        var collection = _activeCollectionId is int id ? _allCollections.FirstOrDefault(c => c.Id == id) : null;
        if (collection is null)
        {
            ActiveCollectionBanner = null;
            IsActiveCollectionEmpty = false;
            return;
        }

        IsActiveCollectionEmpty = _activeCollectionMembers.Count == 0;

        double? fraction = null;
        string? readText = null;
        LibraryTile? coverTile = null;
        Avalonia.Media.Imaging.Bitmap? manual = null;
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            if (CollectionProgressResolver.GetProgress(context, new[] { collection.Id }).TryGetValue(collection.Id, out var progress) && progress.Total > 0)
            {
                fraction = progress.Fraction;
                readText = $"{Math.Round(progress.Fraction * 100):0}% read";
            }

            var hint = CollectionResolver.GetCoverHint(context, collection.Id);
            if (hint.ManualPath is { } path && System.IO.File.Exists(path))
            {
                manual = new Avalonia.Media.Imaging.Bitmap(path);
            }
            else if (hint.FirstMember is { } first)
            {
                coverTile = LibraryTile.FromMember(first);
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException or NotSupportedException)
        {
        }

        if (ActiveCollectionBanner?.CollectionId != collection.Id)
        {
            IsBannerScrolled = false;
        }

        ActiveCollectionBanner = new CollectionBannerState
        {
            CollectionId = collection.Id,
            Name = collection.Name,
            IconGlyph = collection.IconGlyph,
            AccentColor = collection.AccentColor,
            IsPinned = collection.IsPinned,
            IsSmart = collection.IsSmart,
            Description = collection.Description,
            StatChips = CollectionBannerState.BuildStats(_activeCollectionMembers),
            ReadText = readText,
            ReadFraction = fraction,
            CoverTile = coverTile,
            ManualCover = manual,
            CoverBrush = coverTile?.CoverBrush ?? SeriesCardSample.CoverBrushFor(collection.Name),
        };
    }

    [RelayCommand]
    private void TogglePinCollection(CollectionSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        CollectionService.SetPinned(context, summary.Id, !summary.IsPinned);
        ReloadAfterChange();
    }

    [RelayCommand]
    private void OpenCollectionProperties(CollectionSummary? summary)
    {
        if (summary is not null)
        {
            _openCollectionProperties(summary.Id);
        }
    }

    public Action<int>? CollectionGoalRequested { get; set; }

    [RelayCommand]
    private void SetCollectionGoal(CollectionSummary? summary)
    {
        if (summary is not null)
        {
            CollectionGoalRequested?.Invoke(summary.Id);
        }
    }

    private void DeleteCollection(int collectionId)
    {
        using var context = PaperbunkrDb.CreateContext();
        CollectionService.Delete(context, collectionId);

        ListLayouts.ForgetList($"collection:{collectionId}");
        if (_activeCollectionId == collectionId)
        {
            _activeCollectionId = null;
            ApplyLayoutForSelection();
            SaveLibrarySettings();
        }

        Dispatcher.UIThread.Post(LoadFromDatabase);
    }

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    partial void OnSearchQueryChanged(string value)
    {
        var (impliedMode, _) = ParseFieldPrefix(value.TrimStart());
        if (impliedMode is { } mode && mode != SearchMode)
        {
            SearchMode = mode;
        }

        RaiseChipAndEmptyState();
        DropActiveWorkspaceLabel();
        PersistSearchStateDebounced();
        RebuildView(ViewTrigger.SearchText);
        RecomputeSuggestions();

        if (_isNavigatingHistory)
        {
            return;
        }

        if (_searchHistoryDebounceTimer is null)
        {
            _searchHistoryDebounceTimer = new DispatcherTimer { Interval = SearchHistoryDebounce };
            _searchHistoryDebounceTimer.Tick += OnSearchHistoryDebounceElapsed;
        }

        _searchHistoryDebounceTimer.Stop();
        _searchHistoryDebounceTimer.Start();
    }

    private void OnSearchHistoryDebounceElapsed(object? sender, EventArgs e)
    {
        _searchHistoryDebounceTimer!.Stop();
        OnSearchSettled();
    }

    private void OnSearchSettled()
    {
        PushBrowseHistory();
        RecordRecentSearch();
    }

    private void RecordRecentSearch()
    {
        string trimmed = SearchQuery.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return;
        }

        _recentSearches.RemoveAll(q => string.Equals(q, trimmed, StringComparison.OrdinalIgnoreCase));
        _recentSearches.Insert(0, trimmed);
        if (_recentSearches.Count > MaxRecentSearchesStored)
        {
            _recentSearches.RemoveRange(MaxRecentSearchesStored, _recentSearches.Count - MaxRecentSearchesStored);
        }

        SaveLibrarySettings();
        RecomputeSuggestions();
    }

    [ObservableProperty]
    private SearchMode _searchMode = SearchMode.All;

    public string SearchModeLabel => SearchMode.ToString();

    partial void OnSearchModeChanged(SearchMode value)
    {
        OnPropertyChanged(nameof(SearchModeLabel));
        RaiseChipAndEmptyState();
        SaveLibrarySettings();
        RebuildView(ViewTrigger.SearchMode);
        RecomputeSuggestions();
    }

    [RelayCommand]
    private void SetSearchMode(SearchMode mode) => SearchMode = mode;

    private static (SearchMode? Mode, string EffectiveQuery) ParseFieldPrefix(string raw)
    {
        var match = FieldPrefixPattern.Match(raw);
        if (!match.Success)
        {
            return (null, raw);
        }

        string keyword = match.Groups[1].Value;
        foreach (var (kw, mode) in FieldPrefixKeywords)
        {
            if (string.Equals(kw, keyword, StringComparison.OrdinalIgnoreCase))
            {
                return (mode, match.Groups[2].Value);
            }
        }

        return (null, raw);
    }

    public BulkObservableCollection<SearchSuggestion> SearchSuggestions { get; }

    public bool HasRecentSuggestion => SearchSuggestions.Any(s => s.Kind == SearchSuggestionKind.Recent);

    [ObservableProperty]
    private bool _isSuggestionsOpen;

    [ObservableProperty]
    private int _selectedSuggestionIndex = -1;

    public void OnSearchBoxGotFocus()
    {
        _searchBoxHasFocus = true;
        RecomputeSuggestions();
    }

    public void OnSearchBoxLostFocus()
    {
        _searchBoxHasFocus = false;
        IsSuggestionsOpen = false;
    }

    public void MoveSuggestionSelection(int delta)
    {
        if (SearchSuggestions.Count == 0)
        {
            SelectedSuggestionIndex = -1;
            return;
        }

        SelectedSuggestionIndex = Math.Clamp(SelectedSuggestionIndex + delta, 0, SearchSuggestions.Count - 1);
    }

    public void CommitSearchBox()
    {
        if (SelectedSuggestionIndex >= 0 && SelectedSuggestionIndex < SearchSuggestions.Count)
        {
            SelectSuggestion(SearchSuggestions[SelectedSuggestionIndex]);
            return;
        }

        IsSuggestionsOpen = false;
        _searchHistoryDebounceTimer?.Stop();
        OnSearchSettled();
    }

    [RelayCommand]
    private void CloseSuggestions() => IsSuggestionsOpen = false;

    [RelayCommand]
    private void SelectSuggestion(SearchSuggestion suggestion)
    {
        Dispatcher.UIThread.Post(() => IsSuggestionsOpen = false);
        SelectedSuggestionIndex = -1;

        if (suggestion.Kind == SearchSuggestionKind.SavedSearch)
        {
            SearchQuery = string.Empty;
            if (suggestion.CollectionId is int collectionId)
            {
                SelectCollectionById(collectionId);
            }

            return;
        }

        SearchQuery = suggestion.InsertText ?? suggestion.DisplayText;
    }

    [RelayCommand]
    private void ClearRecentSearches()
    {
        _recentSearches.Clear();
        SaveLibrarySettings();
        RecomputeSuggestions();
    }

    private void RecomputeSuggestions()
    {
        string raw = SearchQuery;
        var (impliedMode, effectiveQuery) = ParseFieldPrefix(raw.TrimStart());
        bool hasRecognizedPrefix = impliedMode is not null;
        SearchMode scopedMode = impliedMode ?? SearchMode;

        var results = new List<SearchSuggestion>();

        if (!hasRecognizedPrefix)
        {
            string textForHints = raw.Trim();
            int hintCount = 0;
            foreach (var (keyword, _) in FieldPrefixKeywords)
            {
                if (hintCount >= MaxFieldHintSuggestions)
                {
                    break;
                }

                if (keyword.StartsWith(textForHints, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(new SearchSuggestion { Kind = SearchSuggestionKind.FieldHint, DisplayText = $"{keyword}:", InsertText = $"{keyword}: " });
                    hintCount++;
                }
            }
        }

        string trimmedRaw = raw.Trim();
        foreach (string recent in _recentSearches
            .Where(candidate => trimmedRaw.Length == 0 || candidate.Contains(trimmedRaw, StringComparison.OrdinalIgnoreCase))
            .Take(MaxRecentSuggestions))
        {
            results.Add(new SearchSuggestion { Kind = SearchSuggestionKind.Recent, DisplayText = recent, InsertText = recent });
        }

        string trimmedEffective = effectiveQuery.Trim();
        if (scopedMode != SearchMode.File && trimmedEffective.Length > 0 && _suggestionIndex.TryGetValue(scopedMode, out var candidates))
        {
            string prefixText = hasRecognizedPrefix ? raw.Substring(0, raw.Length - effectiveQuery.Length) : string.Empty;
            foreach (string v in candidates.Rank(trimmedEffective, MaxValueSuggestions))
            {
                results.Add(new SearchSuggestion { Kind = SearchSuggestionKind.Value, DisplayText = v, InsertText = prefixText + v });
            }
        }

        if (trimmedRaw.Length > 0)
        {
            foreach (var summary in Collections
                .Where(c => c.IsSmart && c.Name.Contains(trimmedRaw, StringComparison.OrdinalIgnoreCase))
                .Take(MaxSavedSearchSuggestions))
            {
                results.Add(new SearchSuggestion { Kind = SearchSuggestionKind.SavedSearch, DisplayText = summary.Name, CollectionId = summary.Id });
            }
        }

        if (results.Count > MaxTotalSuggestions)
        {
            results.RemoveRange(MaxTotalSuggestions, results.Count - MaxTotalSuggestions);
        }

        SearchSuggestions.ReplaceAll(results);

        OnPropertyChanged(nameof(HasRecentSuggestion));
        SelectedSuggestionIndex = -1;
        IsSuggestionsOpen = _searchBoxHasFocus && SearchSuggestions.Count > 0;
    }

    [ObservableProperty]
    private bool _filterUnreadOnly;

    partial void OnFilterUnreadOnlyChanged(bool value)
    {
        RaiseChipAndEmptyState();
        SaveLibrarySettings();
        RebuildView(ViewTrigger.Filter);
    }

    [ObservableProperty]
    private bool _filterMissingIssues;

    partial void OnFilterMissingIssuesChanged(bool value)
    {
        RaiseChipAndEmptyState();
        SaveLibrarySettings();
        RebuildView(ViewTrigger.Filter);
    }

    [ObservableProperty]
    private bool _filterTrackedOnly;

    partial void OnFilterTrackedOnlyChanged(bool value)
    {
        RaiseChipAndEmptyState();
        SaveLibrarySettings();
        RebuildView(ViewTrigger.Filter);
    }

    [ObservableProperty]
    private LibraryLens _activeLens;

    partial void OnActiveLensChanged(LibraryLens value)
    {
        RaiseChipAndEmptyState();
        SaveLibrarySettings();
        RebuildView(ViewTrigger.Filter);
    }

    [RelayCommand]
    private void SetLens(LibraryLens lens) => ActiveLens = lens;

    private LensCounts _seriesLensCounts;
    private LensCounts _issueLensCounts;

    private LensCounts ActiveLensCounts => IsSeriesGranularity ? _seriesLensCounts : _issueLensCounts;

    public bool IsAllLens => ActiveLens == LibraryLens.All;
    public bool IsReadingLens => ActiveLens == LibraryLens.Reading;
    public bool IsUnreadLens => ActiveLens == LibraryLens.Unread;
    public bool IsReadLens => ActiveLens == LibraryLens.Read;

    public int LensAllCount => ActiveLensCounts.All;
    public int LensReadingCount => ActiveLensCounts.Reading;
    public int LensUnreadCount => ActiveLensCounts.Unread;
    public int LensReadCount => ActiveLensCounts.Read;

    public bool IsLensAllEmpty => LensAllCount == 0;
    public bool IsLensReadingEmpty => LensReadingCount == 0;
    public bool IsLensUnreadEmpty => LensUnreadCount == 0;
    public bool IsLensReadEmpty => LensReadCount == 0;

    public string ResultSummary
    {
        get
        {
            int count = ActiveLensCounts.Of(ActiveLens);
            string noun = IsSeriesGranularity ? "series" : count == 1 ? "issue" : "issues";
            return $"{count:N0} {noun}";
        }
    }

    private void RaiseLensBindings()
    {
        OnPropertyChanged(nameof(IsAllLens));
        OnPropertyChanged(nameof(IsReadingLens));
        OnPropertyChanged(nameof(IsUnreadLens));
        OnPropertyChanged(nameof(IsReadLens));
        OnPropertyChanged(nameof(LensAllCount));
        OnPropertyChanged(nameof(LensReadingCount));
        OnPropertyChanged(nameof(LensUnreadCount));
        OnPropertyChanged(nameof(LensReadCount));
        OnPropertyChanged(nameof(IsLensAllEmpty));
        OnPropertyChanged(nameof(IsLensReadingEmpty));
        OnPropertyChanged(nameof(IsLensUnreadEmpty));
        OnPropertyChanged(nameof(IsLensReadEmpty));
        OnPropertyChanged(nameof(ResultSummary));
        RaiseFilterCount();
        RaiseShelf();
        OnPropertyChanged(nameof(ShelfCaption));
    }

    internal const int ContinueStripLimit = 6;

    internal const int ContinueQueueLimit = 3;

    public BulkObservableCollection<SeriesCardSample> ContinueStrip { get; } = new();

    public SeriesCardSample? ContinueHero => ContinueStrip.FirstOrDefault(c => c.SeriesId == _stageSeriesId) ?? ContinueStrip.FirstOrDefault();

    public IReadOnlyList<SeriesCardSample> ContinueQueue => ContinueStrip.Where(c => !ReferenceEquals(c, ContinueHero)).Take(ContinueQueueLimit).ToList();

    public bool HasContinueQueue => ContinueStrip.Count > 1;

    public bool ShowContinueStrip =>
        !IsStageHidden && ContinueStrip.Count > 0 && ActiveLens == LibraryLens.All && !HasActiveFilters && IsAllSeriesActive
        && string.IsNullOrWhiteSpace(SearchQuery) && !IsCollectionView;

    private void RefreshContinueStrip()
    {
        var cards = _projection is null
            ? new List<SeriesCardSample>()
            : _projection.Entries
                .Select(e => e.Card)
                .Where(c => c.ContinueReadingPage is not null && c.ReadingStatusLabel != nameof(ReadingStatus.Dropped))
                .OrderByDescending(c => c.LastOpenedTime ?? DateTime.MinValue)
                .Take(ContinueStripLimit)
                .ToList();

        if (!cards.SequenceEqual(ContinueStrip))
        {
            ContinueStrip.ReplaceAll(cards);
            OnPropertyChanged(nameof(ContinueHero));
            OnPropertyChanged(nameof(ContinueQueue));
            OnPropertyChanged(nameof(HasContinueQueue));
            OnPropertyChanged(nameof(HeroTimeLeft));
        }

        OnPropertyChanged(nameof(ShowContinueStrip));
    }

    public void PreviewContinueCard(SeriesCardSample card)
    {
        if (IsSeriesGranularity)
        {
            PreviewSeries = card;
        }
        else
        {
            PreviewIssue = PreviewSeriesRows(card.SeriesId).FirstOrDefault(r => r.Id == card.ContinueReadingIssueId) ?? PreviewIssue;
        }
    }

    [ObservableProperty]
    private string? _publisherFilter;

    partial void OnPublisherFilterChanged(string? value)
    {
        OnPropertyChanged(nameof(HasPublisherFilter));
        OnPropertyChanged(nameof(PublisherChipLabel));
        RaiseChipAndEmptyState();
        RebuildView(ViewTrigger.Filter);
    }

    public bool HasPublisherFilter => PublisherFilter is not null;

    public string PublisherChipLabel => PublisherFilter ?? "Publisher";

    public IReadOnlyList<string> PublisherOptions { get; private set; } = Array.Empty<string>();

    public bool IsPublisherChipOpen => ActiveDropdown == "publisherChip";

    [RelayCommand]
    private void TogglePublisherChip()
    {
        if (ActiveDropdown == "publisherChip")
        {
            ActiveDropdown = null;
            return;
        }

        PublisherOptions = _projection is null
            ? Array.Empty<string>()
            : _projection.Entries
                .Select(e => e.Card.Publisher)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        OnPropertyChanged(nameof(PublisherOptions));
        ActiveDropdown = "publisherChip";
    }

    [RelayCommand]
    private void SetPublisherFilter(string? publisher)
    {
        PublisherFilter = string.IsNullOrWhiteSpace(publisher) ? null : publisher;
        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
    }

    [RelayCommand] private void ClearPublisherFilter() => PublisherFilter = null;

    public bool HasContentTypeFilter => _activeContentType is not null;

    public string ContentTypeChipLabel => _activeContentType?.ToString() ?? "Content type";

    public bool IsContentTypeChipOpen => ActiveDropdown == "contentTypeChip";

    [RelayCommand]
    private void ToggleContentTypeChip() => ActiveDropdown = ActiveDropdown == "contentTypeChip" ? null : "contentTypeChip";

    [RelayCommand]
    private void SetContentTypeFilter(ContentTypeSummary? summary)
    {
        SelectContentType(summary);
        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
    }

    [RelayCommand]
    private void ClearContentTypeFilter()
    {
        if (_activeContentType is not null)
        {
            SelectAllSeries();
        }

        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
    }

    public bool IsSourceChipOpen => ActiveDropdown == "sourceChip";

    [RelayCommand]
    private void ToggleSourceChip() => ActiveDropdown = ActiveDropdown == "sourceChip" ? null : "sourceChip";

    public bool ShowClearChip => HasActiveFilters || HasContentTypeFilter;

    public bool ShowAlphabetIndex =>
        IssueList.SortField == IssueListSortField.Series && (!IssueList.IsGrouped || GroupsAreLetterBuckets);

    public bool GroupsAreLetterBuckets => IsSeriesGranularity
        ? Groups.Count > 0 && Groups.All(g => g.Header.Length == 1)
        : IssueList.Groups.Count > 0 && IssueList.Groups.All(g => g.Header.Length == 1);

    public IReadOnlyList<AlphabetIndexEntry> AlphabetIndex
    {
        get
        {
            if (!ShowAlphabetIndex)
            {
                return AlphabetIndexEntry.Build(Array.Empty<string>());
            }

            if (IsGrouped)
            {
                return AlphabetIndexEntry.Build(IsSeriesGranularity
                    ? Groups.Select(g => g.Header)
                    : IssueList.Groups.Select(g => g.Header));
            }

            return AlphabetIndexEntry.Build(IsSeriesGranularity
                ? Covers.Select(c => c.Name)
                : IssueList.Rows.Select(r => r.SeriesName));
        }
    }

    [ObservableProperty]
    private string? _activeDropdown;

    public bool IsDisplayOpen => ActiveDropdown == "display";
    public bool IsSortOpen => ActiveDropdown == "sort";
    public bool IsGroupOpen => ActiveDropdown == "group";
    public bool IsSearchModeOpen => ActiveDropdown == "searchMode";

    public bool IsAddFilterOpen => ActiveDropdown == "addFilter";

    public bool IsAddToListOpen => ActiveDropdown == "addToList";

    partial void OnActiveDropdownChanged(string? value)
    {
        OnPropertyChanged(nameof(IsDisplayOpen));
        OnPropertyChanged(nameof(IsSortOpen));
        OnPropertyChanged(nameof(IsGroupOpen));
        OnPropertyChanged(nameof(IsSearchModeOpen));
        OnPropertyChanged(nameof(IsAddFilterOpen));
        OnPropertyChanged(nameof(IsPublisherChipOpen));
        OnPropertyChanged(nameof(IsContentTypeChipOpen));
        OnPropertyChanged(nameof(IsSourceChipOpen));
        OnPropertyChanged(nameof(IsAddToListOpen));
        OnPropertyChanged(nameof(IsWorkspaceOpen));
        OnPropertyChanged(nameof(IsFiltersOpen));
        OnPropertyChanged(nameof(IsAddMenuOpen));
        OnPropertyChanged(nameof(IsMoreOpen));
    }

    [RelayCommand]
    private void ToggleDisplay()
    {
        OnPropertyChanged(nameof(ShowProgressBar));
        ActiveDropdown = ActiveDropdown == "display" ? null : "display";
    }

    [RelayCommand]
    private void ToggleSort() => ActiveDropdown = ActiveDropdown == "sort" ? null : "sort";

    [RelayCommand]
    private void ToggleGroup() => ActiveDropdown = ActiveDropdown == "group" ? null : "group";

    [RelayCommand]
    private void ToggleSearchMode() => ActiveDropdown = ActiveDropdown == "searchMode" ? null : "searchMode";

    [RelayCommand]
    private void ToggleAddFilter() => ActiveDropdown = ActiveDropdown == "addFilter" ? null : "addFilter";

    [RelayCommand]
    private void ToggleAddToList() => ActiveDropdown = ActiveDropdown == "addToList" ? null : "addToList";

    private readonly WorkspaceService _workspaceService;
    private readonly Action<string?, Action<string>> _promptForName;
    private int? _activeWorkspaceId;

    private bool _suppressWorkspaceTracking;

    public ObservableCollection<WorkspaceRow> Workspaces { get; }

    public bool IsWorkspaceOpen => ActiveDropdown == "workspace";

    public string ActiveWorkspaceLabel =>
        Workspaces.FirstOrDefault(w => w.Id == _activeWorkspaceId)?.Name ?? "Workspace";

    public bool HasReorderableWorkspaces => Workspaces.Count(w => !w.IsBuiltIn) > 1;

    [RelayCommand]
    private void ToggleWorkspace() => ActiveDropdown = ActiveDropdown == "workspace" ? null : "workspace";

    private void RefreshWorkspaces()
    {
        Workspaces.Clear();
        foreach (var w in _workspaceService.List(WorkspaceScreen.Library))
        {
            Workspaces.Add(new WorkspaceRow(w.Id, w.Name, w.IsBuiltIn, w.Id == _activeWorkspaceId));
        }

        OnPropertyChanged(nameof(ActiveWorkspaceLabel));
        OnPropertyChanged(nameof(HasReorderableWorkspaces));
    }

    private void RaiseAllToolbarBindings()
    {
        foreach (var name in new[]
        {
            nameof(Granularity), nameof(IsSeriesGranularity), nameof(IsIssueGranularity),
            nameof(ViewMode), nameof(DisplayModeLabel),
            nameof(IsGrouped), nameof(ActiveSortLabel), nameof(ActiveGroupLabel),
            nameof(ShowAlphabetIndex),
            nameof(GridDensity), nameof(ShowTileTitles),
            nameof(ShowUnreadBadge), nameof(ShowPublisherBadge), nameof(ShowLanguageBadge),
            nameof(UseLanguageIcon), nameof(ShowContinueReadingButton),
            nameof(SearchQuery), nameof(SearchMode), nameof(SearchModeLabel),
            nameof(FilterUnreadOnly), nameof(FilterMissingIssues), nameof(FilterTrackedOnly),
            nameof(ActiveLens),
            nameof(IsAllSeriesActive), nameof(HasContentTypeFilter), nameof(ContentTypeChipLabel),
        })
        {
            OnPropertyChanged(name);
        }

        RaiseCollectionViewChanged();
        RaiseChipAndEmptyState();
    }

    private LibraryWorkspaceState CaptureLibraryState() => new(
        Granularity,
        IssueList.SortField, IssueList.SortDirection, IssueList.GroupField,
        ViewMode, GridDensity, ShowTileTitles,
        ShowUnreadBadge, ShowPublisherBadge, ShowLanguageBadge, UseLanguageIcon, ShowContinueReadingButton,
        string.IsNullOrEmpty(SearchQuery) ? null : SearchQuery, SearchMode,
        _activeContentType, _activeCollectionId,
        FilterUnreadOnly, FilterMissingIssues, FilterTrackedOnly,
        DetailsColumns.Count == 0 ? _detailsColumnsSetting : SerializeDetailsColumns(),
        GridCoverFit,
        ActiveLens);

    [RelayCommand]
    private void ApplyWorkspace(int id)
    {
        var row = _workspaceService.List(WorkspaceScreen.Library).FirstOrDefault(w => w.Id == id);
        if (row is null)
        {
            RefreshWorkspaces();
            return;
        }

        ApplyLibraryState(WorkspaceStateJson.DeserializeLibrary(row.StateJson), id);

        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
    }

    private void ApplyLibraryState(LibraryWorkspaceState s, int workspaceId)
    {
        _suppressWorkspaceTracking = true;
        try
        {
#pragma warning disable MVVMTK0034
            _granularity = s.Granularity;
            _viewMode = s.ViewMode;
            _gridCoverFit = s.GridCoverFit;
            _gridDensity = s.GridDensity;
            _showTileTitles = s.ShowTileTitles;
            _showUnreadBadge = s.ShowUnreadBadge;
            _showPublisherBadge = s.ShowPublisherBadge;
            _showLanguageBadge = s.ShowLanguageBadge;
            _useLanguageIcon = s.UseLanguageIcon;
            _showContinueReadingButton = s.ShowContinueReadingButton;
            _searchQuery = s.SearchQuery ?? string.Empty;
            _searchMode = s.SearchMode;
            _filterUnreadOnly = s.FilterUnreadOnly;
            _filterMissingIssues = s.FilterMissingIssues;
            _filterTrackedOnly = s.FilterTrackedOnly;
            _activeLens = s.Lens;
#pragma warning restore MVVMTK0034

            _activeCollectionMembers = new List<CollectionMember>();
            using (var context = PaperbunkrDb.CreateContext())
            {
                if (s.ActiveCollectionId is int cid && context.Collections.Any(c => c.Id == cid))
                {
                    _activeCollectionId = cid;
                    _activeContentType = null;
                    _activeCollectionMembers = new List<CollectionMember>(CollectionResolver.GetMembers(context, cid));
                }
                else
                {
                    _activeCollectionId = null;
                    _activeContentType = s.ActiveContentType;
                }
            }

            if (!string.Equals(_detailsColumnsSetting, s.DetailsColumns, StringComparison.Ordinal))
            {
                foreach (var column in DetailsColumns)
                {
                    column.PropertyChanged -= OnDetailsColumnChanged;
                }

                DetailsColumns.Clear();
                _detailsColumnsSetting = s.DetailsColumns;
                InitializeDetailsColumns();
            }

            IssueList.ConfigureSortGroup(s.IssueListSortField, s.IssueListSortDirection, s.IssueListGroupField);

            _activeWorkspaceId = workspaceId;

            SaveLibrarySettings();
            LoadFromDatabase();

            RaiseAllToolbarBindings();

            _appliedLayoutKey = LayoutSelectionKey;
            ListLayouts.StoreCurrent();
        }
        finally
        {
            _suppressWorkspaceTracking = false;
        }

        RefreshWorkspaces();
        _browseHistory.AddAtCursor(CurrentBrowseState());
        RaiseBrowseHistoryChanged();
    }

    [RelayCommand]
    private void SaveWorkspaceAs() => _promptForName(null, name =>
    {
        string json = WorkspaceStateJson.Serialize(CaptureLibraryState());
        var existing = _workspaceService.List(WorkspaceScreen.Library)
            .FirstOrDefault(w => !w.IsBuiltIn && string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

        int id;
        if (existing is not null)
        {
            _workspaceService.UpdateState(existing.Id, json);
            id = existing.Id;
        }
        else
        {
            id = _workspaceService.Create(WorkspaceScreen.Library, name, json).Id;
        }

        _activeWorkspaceId = id;
        RefreshWorkspaces();
        PersistActiveWorkspaceId();
    });

    [RelayCommand]
    private void RenameWorkspace(int id)
    {
        var row = Workspaces.FirstOrDefault(w => w.Id == id);
        if (row is null || row.IsBuiltIn)
        {
            return;
        }

        _promptForName(row.Name, name =>
        {
            _workspaceService.Rename(id, name);
            RefreshWorkspaces();
        });
    }

    [RelayCommand]
    private void DeleteWorkspace(int id)
    {
        var row = Workspaces.FirstOrDefault(w => w.Id == id);
        if (row is null || row.IsBuiltIn)
        {
            return;
        }

        _workspaceService.Delete(id);
        if (_activeWorkspaceId == id)
        {
            _activeWorkspaceId = null;
            PersistActiveWorkspaceId();
        }

        Dispatcher.UIThread.Post(RefreshWorkspaces);
    }

    [RelayCommand]
    private void MoveWorkspaceUp(int id) => MoveWorkspace(id, -1);

    [RelayCommand]
    private void MoveWorkspaceDown(int id) => MoveWorkspace(id, +1);

    private void MoveWorkspace(int id, int delta)
    {
        var user = Workspaces.Where(w => !w.IsBuiltIn).Select(w => w.Id).ToList();
        int index = user.IndexOf(id);
        int target = index + delta;
        if (index < 0 || target < 0 || target >= user.Count)
        {
            return;
        }

        (user[index], user[target]) = (user[target], user[index]);
        _workspaceService.Reorder(WorkspaceScreen.Library, user);

        Dispatcher.UIThread.Post(RefreshWorkspaces);
    }

    [RelayCommand]
    private void ResetToDefaultView()
    {
        var allComics = _workspaceService.List(WorkspaceScreen.Library).FirstOrDefault(w => w.IsBuiltIn && w.Name == "All comics");
        if (allComics is not null)
        {
            ApplyWorkspace(allComics.Id);
        }
    }

    private void PersistActiveWorkspaceId()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.LibraryActiveWorkspaceId = _activeWorkspaceId;
        context.SaveChanges();
    }

    [ObservableProperty]
    private bool _isAddIssueOpen;

    [RelayCommand]
    private void OpenAddIssue()
    {
        NewIssueSeriesName = string.Empty;
        NewIssueNumber = string.Empty;
        NewIssueContentType = ContentType.Comic;
        NewIssueReadingMode = ReadingMode.RightToLeft;
        IsAddIssueOpen = true;
    }

    [RelayCommand]
    private void CloseAddIssue() => IsAddIssueOpen = false;

    [ObservableProperty]
    private bool _isResyncingSeries;

    [RelayCommand]
    private async Task ResyncSeriesFromFile()
    {
        if (IsResyncingSeries || _dialogs is null)
        {
            return;
        }

        if (!await _dialogs.ConfirmAsync(
                "Paperbunkr will check the details stored inside every file. An issue whose file names a different series is moved to that series, which can undo changes you made by hand.",
                title: "Re-read series from files?", confirmLabel: "Re-read series"))
        {
            return;
        }

        IsResyncingSeries = true;
        try
        {
            var result = await _libraryScanner.ResyncSeriesFromFileAsync(new Progress<(int Done, int Total)>());
            _showToast(
                "Series resync complete",
                result.IssuesReassigned == 0
                    ? "Every issue's series already matched its file."
                    : $"Reassigned {result.IssuesReassigned} issue{(result.IssuesReassigned == 1 ? "" : "s")} to match its file's embedded series.");
            ReloadAfterChange();
        }
        finally
        {
            IsResyncingSeries = false;
        }
    }

    public bool DragDropImportEnabled
    {
        get
        {
            using var context = PaperbunkrDb.CreateContext();
            return context.GetOrCreateAppSettings().EnableDragDropImport;
        }
    }

    public Task ImportDroppedPathsAsync(IReadOnlyList<string> paths) =>
        DragDropImportEnabled ? ImportPathsAsync(paths, "Importing dropped files") : Task.CompletedTask;

    internal async Task ImportPathsAsync(IReadOnlyList<string> paths, string jobName)
    {
        if (paths.Count == 0)
        {
            return;
        }

        using var job = _activity.StartJob(ActivityJobKind.Import, jobName);
        var result = await new DragImportService(previewReadingLists: RequestReadingListImportReview is not null).ImportAsync(paths);
        if (result.PendingReadingLists is { } pending && RequestReadingListImportReview is not null) await RequestReadingListImportReview(pending);
        ReloadAfterChange();

        var parts = new List<string>();
        if (result.Imported > 0)
        {
            parts.Add($"{result.Imported} comic{(result.Imported == 1 ? "" : "s")} imported");
        }

        if (result.AlreadyInLibrary > 0)
        {
            parts.Add($"{result.AlreadyInLibrary} already in library");
        }

        if (result.SkippedUnsupported > 0)
        {
            parts.Add($"{result.SkippedUnsupported} skipped");
        }

        if (result.ReadingListsImported > 0)
        {
            parts.Add($"{result.ReadingListsImported} reading list{(result.ReadingListsImported == 1 ? "" : "s")} imported");
        }

        if (result.SmartListsImported > 0)
        {
            parts.Add($"{result.SmartListsImported} smart list{(result.SmartListsImported == 1 ? "" : "s")} imported");
        }

        if (result.ProfilesImported > 0)
        {
            parts.Add($"{result.ProfilesImported} organizer profile{(result.ProfilesImported == 1 ? "" : "s")} imported");
        }

        CeImportAlerts.RaiseIfAny(_activity, result.ImportNotes, string.Empty);
        job.Succeed(parts.Count > 0 ? string.Join(", ", parts) + "." : "Nothing to import.");
    }

    public bool HasActiveFilters =>
        FilterUnreadOnly || FilterMissingIssues || FilterTrackedOnly || SearchMode != SearchMode.All || SourceFilter is not null || PublisherFilter is not null;

    public sealed record SourceOption(int? Id, string Label);

    [ObservableProperty]
    private int? _sourceFilter;

    public IReadOnlyList<SourceOption> SourceOptions { get; private set; } = Array.Empty<SourceOption>();

    public bool HasRemoteSources => SourceOptions.Count > 0;

    public string SourceChipLabel => SourceOptions.FirstOrDefault(o => o.Id == SourceFilter)?.Label ?? "Library";

    partial void OnSourceFilterChanged(int? value)
    {
        OnPropertyChanged(nameof(SourceChipLabel));
        RaiseChipAndEmptyState();
        RebuildView(ViewTrigger.Filter);
    }

    [RelayCommand]
    private void SetSourceFilter(int? id)
    {
        SourceFilter = id;
        if (ActiveDropdown == "sourceChip")
        {
            Dispatcher.UIThread.Post(() => ActiveDropdown = null);
        }
    }
    [RelayCommand] private void ClearSourceFilter() => SourceFilter = null;

    private void RefreshSourceOptions()
    {
        var remotes = _allSeries.Where(s => s.RemoteSourceId is not null)
            .GroupBy(s => s.RemoteSourceId!.Value)
            .Select(g => new SourceOption(g.Key, g.First().RemoteSource?.DisplayName ?? "Remote library"))
            .OrderBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        SourceOptions = remotes.Count == 0
            ? Array.Empty<SourceOption>()
            : new[] { new SourceOption(null, "All libraries"), new SourceOption(0, "This computer") }.Concat(remotes).ToList();
        if (SourceFilter is int current && current != 0 && remotes.All(o => o.Id != current))
        {
            SourceFilter = null;
        }

        OnPropertyChanged(nameof(SourceOptions));
        OnPropertyChanged(nameof(HasRemoteSources));
        OnPropertyChanged(nameof(SourceChipLabel));
    }

    public bool IsSortNonDefault =>
        !(IssueList.SortField == IssueListSortField.Added && IssueList.SortDirection == SortDirection.Descending);

    public bool IsGroupNonDefault => IssueList.IsGrouped;

    public bool HasVisibleChips => HasActiveFilters || IsSortNonDefault || IsGroupNonDefault;

    public bool ShowSearchScopeChip => SearchMode != SearchMode.All;
    public string SearchScopeChipLabel => SearchModeLabel;

    private void RaiseChipAndEmptyState()
    {
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(IsSortNonDefault));
        OnPropertyChanged(nameof(IsGroupNonDefault));
        OnPropertyChanged(nameof(HasVisibleChips));
        OnPropertyChanged(nameof(ShowSearchScopeChip));
        OnPropertyChanged(nameof(ShowChipsRow));
        OnPropertyChanged(nameof(SearchScopeChipLabel));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(EmptyStateMessage));
        OnPropertyChanged(nameof(EmptyStateActionLabel));
        OnPropertyChanged(nameof(EmptyStateActionCommand));
        OnPropertyChanged(nameof(ShowNoResultsPreview));
        OnPropertyChanged(nameof(ShowIdlePreview));
        OnPropertyChanged(nameof(ShowClearChip));
        OnPropertyChanged(nameof(ShowContinueStrip));
        RaiseLensBindings();
    }

    [RelayCommand]
    private void ClearAllFilters()
    {
        FilterUnreadOnly = false;
        FilterMissingIssues = false;
        FilterTrackedOnly = false;
        SourceFilter = null;
        PublisherFilter = null;
        SearchMode = SearchMode.All;
    }

    [RelayCommand]
    private void ClearChips()
    {
        ClearAllFilters();
        if (_activeContentType is not null)
        {
            SelectAllSeries();
        }
    }

    [RelayCommand] private void ClearUnreadFilter() => FilterUnreadOnly = false;
    [RelayCommand] private void ClearMissingFilter() => FilterMissingIssues = false;
    [RelayCommand] private void ClearTrackedFilter() => FilterTrackedOnly = false;
    [RelayCommand] private void ClearSearchScope() => SearchMode = SearchMode.All;

    public bool ShowEmptyState => !IsLoadingLibrary && !HasAnyResults && !IsActiveCollectionEmpty;

    public bool ShowCollectionEmptyState => !IsLoadingLibrary && IsActiveCollectionEmpty;

    public string EmptyStateMessage
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                return $"No results for “{SearchQuery.Trim()}”.";
            }

            if (HasActiveFilters)
            {
                return "No comics match this filter.";
            }

            return ActiveLens switch
            {
                LibraryLens.Reading => "Nothing in progress.",
                LibraryLens.Unread => "Nothing unread.",
                LibraryLens.Read => "Nothing read yet.",
                _ => "This library is empty.",
            };
        }
    }

    private bool FiltersOrSearchActive => HasActiveFilters || ActiveLens != LibraryLens.All || !string.IsNullOrWhiteSpace(SearchQuery);

    public string EmptyStateActionLabel => HasActiveFilters ? "Clear filters" : !string.IsNullOrWhiteSpace(SearchQuery) ? "Clear search" : ActiveLens != LibraryLens.All ? "Show all" : "Scan folders";

    public IRelayCommand EmptyStateActionCommand =>
        FiltersOrSearchActive ? ClearFiltersAndSearchCommand : OpenLibraryFoldersCommand;

    [RelayCommand]
    private void ClearFiltersAndSearch()
    {
        ClearAllFilters();
        SearchQuery = string.Empty;
        ActiveLens = LibraryLens.All;
    }

    [RelayCommand]
    private void OpenLibraryFolders() => _goLibraryFolders();

    [ObservableProperty]
    private bool _canWriteMetadataToFiles;

    [RelayCommand]
    private void WriteIssueMetadataToFiles(int issueId)
    {
        foreach (int id in Selection.UnionForAction(issueId))
        {
            _enqueueMetadataWriteBack(id, true);
        }
    }

    public Func<IReadOnlyList<int>, Task<string>>? ScrapeIssues { get; set; }

    [RelayCommand]
    private async Task ScrapeWithComicVine(int issueId)
    {
        if (BlockIfRemote(Selection.UnionForAction(issueId)))
        {
            return;
        }

        if (ScrapeIssues is null)
        {
            return;
        }

        await ScrapeIssues(Selection.UnionForAction(issueId).ToList());
        RefreshAfterScrape();
    }

    [RelayCommand]
    private async Task ScrapeSeriesWithComicVine(int seriesId)
    {
        if (BlockIfRemote(seriesIds: SeriesSelection.UnionForAction(seriesId)))
        {
            return;
        }

        if (ScrapeIssues is null)
        {
            return;
        }

        var seriesIds = SeriesSelection.UnionForAction(seriesId).ToList();
        List<int> ids;
        using (var context = PaperbunkrDb.CreateContext())
        {
            ids = context.Issues.Where(i => seriesIds.Contains(i.SeriesId)).Select(i => i.Id).ToList();
        }

        await ScrapeIssues(ids);
        RefreshAfterScrape();
    }

    public Func<IReadOnlyList<int>, Task<string>>? ScrapeAndOrganizeIssues { get; set; }

    [RelayCommand]
    private async Task ScrapeAndOrganize(int issueId)
    {
        if (BlockIfRemote(Selection.UnionForAction(issueId)) || ScrapeAndOrganizeIssues is null)
        {
            return;
        }

        await ScrapeAndOrganizeIssues(Selection.UnionForAction(issueId).ToList());
        RefreshAfterScrape();
    }

    [RelayCommand]
    private async Task ScrapeAndOrganizeSeries(int seriesId)
    {
        if (BlockIfRemote(seriesIds: SeriesSelection.UnionForAction(seriesId)) || ScrapeAndOrganizeIssues is null)
        {
            return;
        }

        var seriesIds = SeriesSelection.UnionForAction(seriesId).ToList();
        List<int> ids;
        using (var context = PaperbunkrDb.CreateContext())
        {
            ids = context.Issues.Where(i => seriesIds.Contains(i.SeriesId)).Select(i => i.Id).ToList();
        }

        await ScrapeAndOrganizeIssues(ids);
        RefreshAfterScrape();
    }

    public Func<IReadOnlyList<int>, Task<string>>? OrganizeIssues { get; set; }

    [RelayCommand]
    private async Task OrganizeWithProfile(int issueId)
    {
        if (BlockIfRemote(Selection.UnionForAction(issueId)))
        {
            return;
        }

        if (OrganizeIssues is null)
        {
            return;
        }

        await OrganizeIssues(Selection.UnionForAction(issueId).ToList());
        RefreshAfterScrape();
    }

    [RelayCommand]
    private async Task OrganizeSeriesWithProfile(int seriesId)
    {
        if (BlockIfRemote(seriesIds: SeriesSelection.UnionForAction(seriesId)))
        {
            return;
        }

        if (OrganizeIssues is null)
        {
            return;
        }

        var seriesIds = SeriesSelection.UnionForAction(seriesId).ToList();
        List<int> ids;
        using (var context = PaperbunkrDb.CreateContext())
        {
            ids = context.Issues.Where(i => seriesIds.Contains(i.SeriesId)).Select(i => i.Id).ToList();
        }

        await OrganizeIssues(ids);
        RefreshAfterScrape();
    }

    private void RefreshAfterScrape() => Avalonia.Threading.Dispatcher.UIThread.Post(() => LoadFromDatabase());

    public string? NameBeforeScrape(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var title = context.SeriesTitles.Where(t => t.SeriesId == seriesId && t.Type == SeriesTitleType.BeforeScrape).Select(t => t.Value).FirstOrDefault();
        string? current = context.Series.Where(s => s.Id == seriesId).Select(s => s.Name).FirstOrDefault();
        return title is null || string.Equals(title, current, StringComparison.Ordinal) ? null : title;
    }

    public bool IsKeptTogether(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var locks = context.Series.Where(s => s.Id == seriesId).Select(s => s.LockedFields).FirstOrDefault();
        return Paperbunkr.Data.Metadata.Manga.MangaFieldLocks.Parse(locks).Contains(Paperbunkr.Data.ComicVine.Scraping.SeriesSplit.KeepTogetherKey);
    }

    [RelayCommand]
    private void RestoreSeriesName(int seriesId)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var series = context.Series.Include(s => s.Titles).FirstOrDefault(s => s.Id == seriesId);
            var before = series?.Titles.FirstOrDefault(t => t.Type == SeriesTitleType.BeforeScrape);
            if (series is null || before is null)
            {
                return;
            }

            series.Name = before.Value;
            series.Titles.Remove(before);
            context.SaveChanges();
            foreach (var issueId in context.Issues.Where(i => i.SeriesId == seriesId).Select(i => i.Id).ToList())
            {
                _enqueueMetadataWriteBack(issueId, false);
            }
        }

        RefreshAfterScrape();
    }

    [RelayCommand]
    private void AllowSeriesSplit(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        if (context.Series.Find(seriesId) is { } series)
        {
            Paperbunkr.Data.ComicVine.Scraping.SeriesSplit.SetKeepTogether(series, keep: false);
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void WriteSeriesMetadataToFiles(int seriesId)
    {
        var seriesIds = SeriesSelection.UnionForAction(seriesId).ToList();
        using var context = PaperbunkrDb.CreateContext();
        foreach (int id in context.Issues.Where(i => seriesIds.Contains(i.SeriesId)).Select(i => i.Id).ToList())
        {
            _enqueueMetadataWriteBack(id, true);
        }
    }

    [RelayCommand]
    private void RevealIssue(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            RevealInExplorerHelper.RevealIssue(issue, _activity);
        }
    }

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
        RaiseToolbarPluginCommandsChanged();
        host.CommandsChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(RaiseToolbarPluginCommandsChanged);
    }

    private void RaiseToolbarPluginCommandsChanged()
    {
        OnPropertyChanged(nameof(ToolbarPluginCommands));
        OnPropertyChanged(nameof(HasToolbarPluginCommands));
    }

    public IReadOnlyList<Command> ToolbarPluginCommands => LibraryPluginCommands.Where(c => c.Toolbar).ToList();

    public bool HasToolbarPluginCommands => ToolbarPluginCommands.Count > 0;

    public bool HasPluginHost => _pluginHost is not null;

    public IReadOnlyList<Command> NewBooksPluginCommands => _pluginHost?.GetNewBooksCommands().ToList() ?? new List<Command>();

    public bool HasNewBooksPluginCommands => NewBooksPluginCommands.Count > 0;

    [RelayCommand]
    private async Task RunNewBooksPlugin(Command command)
    {
        if (_pluginHost is null)
        {
            return;
        }

        IsAddIssueOpen = false;
        var issue = await _pluginHost.RunNewBooksCommandAsync(command);
        if (issue is not null)
        {
            _goToNewIssueProperties(issue.Id, issue.SeriesId, true);
        }
    }

    public IReadOnlyList<Command> LibraryPluginCommands => _pluginHost?.GetLibraryCommands().ToList() ?? new List<Command>();

    public bool HasLibraryPluginCommands => LibraryPluginCommands.Count > 0;

    [ObservableProperty]
    private bool _isLibraryPluginMenuOpen;

    [RelayCommand]
    private void ToggleLibraryPluginMenu() => IsLibraryPluginMenuOpen = !IsLibraryPluginMenuOpen;

    [RelayCommand]
    private async Task RunLibraryPlugin((int IssueId, Command Command) args) =>
        await RunLibraryPluginOn(Selection.UnionForAction(args.IssueId), args.Command);

    [RelayCommand]
    private async Task RunLibraryPluginOnSelection(Command command)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => IsLibraryPluginMenuOpen = false);
        await RunLibraryPluginOn(Selection.SelectedIds.ToList(), command);
    }

    public bool RunPluginAction(string actionId)
    {
        var command = LibraryPluginCommands.FirstOrDefault(c => Services.Input.PluginInputActions.IdFor(c) == actionId);
        var ids = SelectionBarIssueIds();
        if (command is null || ids.Count == 0)
        {
            return false;
        }

        _ = RunLibraryPluginOn(ids, command);
        return true;
    }

    private async Task RunLibraryPluginOn(IReadOnlyList<int> issueIds, Command command)
    {
        if (_pluginHost is null || issueIds.Count == 0)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var issues = context.Issues.Where(i => issueIds.Contains(i.Id)).ToList();
        if (issues.Count == 0)
        {
            return;
        }

        await _pluginHost.RunLibraryCommandAsync(command, issues);
    }

    [RelayCommand]
    private void GoToSeries(int seriesId) => _goDetail(seriesId);

    [RelayCommand]
    private void MarkIssueRead(int issueId) => MarkIssuesRead(Selection.UnionForAction(issueId));

    [RelayCommand]
    private void MarkSelectionRead() => MarkIssuesRead(SelectionBarIssueIds());

    internal IReadOnlyList<int> SelectionBarIssueIds()
    {
        if (Selection.Count > 0)
        {
            return Selection.SelectedIds.ToList();
        }

        return ExpandSeriesToIssueIds(SeriesSelection.SelectedIds.ToList());
    }

    internal IReadOnlyList<int> ExpandSeriesToIssueIds(IReadOnlyList<int> seriesIds)
    {
        if (seriesIds.Count == 0)
        {
            return Array.Empty<int>();
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issues = context.Issues.Where(i => seriesIds.Contains(i.SeriesId)).ToList();
        var seriesOrder = new Dictionary<int, int>();
        for (int index = 0; index < Covers.Count; index++)
        {
            seriesOrder.TryAdd(Covers[index].SeriesId, index);
        }

        return issues
            .OrderBy(i => seriesOrder.GetValueOrDefault(i.SeriesId, int.MaxValue))
            .ThenBy(i => i.SeriesId)
            .ThenBy(i => i.NumberSortKey() ?? float.MaxValue)
            .ThenBy(i => i.Id)
            .Select(i => i.Id)
            .ToList();
    }

    private void MarkIssuesRead(IReadOnlyList<int> issueIds)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        int marked = 0;
        var seriesIds = new HashSet<int>();
        var before = new Dictionary<int, int?>();
        foreach (int issueId in issueIds)
        {
            var issue = context.Issues.Find(issueId);
            if (issue is null)
            {
                continue;
            }

            before[issue.Id] = issue.LastPageRead;
            IssueReadStateResolver.MarkAsRead(issue);
            seriesIds.Add(issue.SeriesId);
            marked++;
        }

        context.SaveChanges();
        bool offered = OfferUndoRead(before, seriesIds);
        ReloadAfterChange();

        _ = _trackerAutoSync.OnIssuesMarkedReadAsync(seriesIds);

        if (marked > 1 && !offered)
        {
            _showToast("Marked as read", $"Marked {marked} issues as read.");
        }
    }

    [RelayCommand]
    private void MarkIssueUnread(int issueId) => MarkIssuesUnread(Selection.UnionForAction(issueId));

    [RelayCommand]
    private void MarkSelectionUnread() => MarkIssuesUnread(SelectionBarIssueIds());

    private void MarkIssuesUnread(IReadOnlyList<int> issueIds)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        int marked = 0;
        foreach (int issueId in issueIds)
        {
            var issue = context.Issues.Find(issueId);
            if (issue is null)
            {
                continue;
            }

            IssueReadStateResolver.MarkAsUnread(issue);
            marked++;
        }

        context.SaveChanges();
        ReloadAfterChange();

        if (marked > 1)
        {
            _showToast("Marked as unread", $"Marked {marked} issues as unread.");
        }
    }

    [RelayCommand]
    private void AddSelectionToReadingList(int readingListId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = context.ReadingLists.Find(readingListId);
        if (list is null)
        {
            return;
        }

        AddIssuesToReadingList(context, list, SelectionBarIssueIds());
        context.SaveChanges();

        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
    }

    [RelayCommand]
    private void AddIssueToReadingList((int IssueId, int ReadingListId) target)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = context.ReadingLists.Find(target.ReadingListId);
        if (list is null)
        {
            return;
        }

        AddIssuesToReadingList(context, list, Selection.UnionForAction(target.IssueId));
        context.SaveChanges();
    }

    [RelayCommand]
    private void CreateReadingListAndAddIssue(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var now = DateTime.UtcNow;
        var list = new ReadingList
        {
            Name = "New Reading List",
            SortOrder = context.ReadingLists.Count(),
            Type = ReadingListType.User,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.ReadingLists.Add(list);
        context.SaveChanges();

        AddIssuesToReadingList(context, list, Selection.UnionForAction(issueId));
        context.SaveChanges();
        ReloadAfterChange();
    }

    [RelayCommand]
    private void AddIssueToCollection((int IssueId, int CollectionId) target)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = context.Collections.Find(target.CollectionId);
        if (collection is null)
        {
            return;
        }

        AddTargetsToCollection(context, collection, issueIds: Selection.UnionForAction(target.IssueId));
    }

    [RelayCommand]
    private void CreateCollectionAndAddIssue(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = CollectionService.Create(context, "New Collection");
        AddTargetsToCollection(context, collection, issueIds: Selection.UnionForAction(issueId));
        ReloadAfterChange();
    }

    [RelayCommand]
    private void AddSeriesToCollection((int SeriesId, int CollectionId) target)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = context.Collections.Find(target.CollectionId);
        if (collection is null)
        {
            return;
        }

        AddTargetsToCollection(context, collection, seriesIds: SeriesSelection.UnionForAction(target.SeriesId));
    }

    [RelayCommand]
    private void CreateCollectionAndAddSeries(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = CollectionService.Create(context, "New Collection");
        AddTargetsToCollection(context, collection, seriesIds: SeriesSelection.UnionForAction(seriesId));
        ReloadAfterChange();
    }

    private void AddTargetsToCollection(PaperbunkrDbContext context, Collection collection, IReadOnlyList<int>? seriesIds = null, IReadOnlyList<int>? issueIds = null)
    {
        int requested = (seriesIds?.Count ?? 0) + (issueIds?.Count ?? 0);
        int before = context.CollectionItems.Count(ci => ci.CollectionId == collection.Id);
        CollectionService.AddItems(context, collection.Id, seriesIds: seriesIds, issueIds: issueIds);
        int added = context.CollectionItems.Count(ci => ci.CollectionId == collection.Id) - before;
        int skipped = requested - added;
        string message = (added, skipped) switch
        {
            (0, > 0) => $"All {skipped} already in \"{collection.Name}\".",
            (_, 0) => $"Added {added} to \"{collection.Name}\".",
            _ => $"Added {added} to \"{collection.Name}\" ({skipped} already in collection).",
        };
        _showToast("Added to collection", message);
        if (collection.Id == _activeCollectionId && added > 0)
        {
            Dispatcher.UIThread.Post(ReloadAfterChange);
        }
    }

    [RelayCommand]
    private void CreateReadingListAndAddSelection()
    {
        using var context = PaperbunkrDb.CreateContext();
        var now = DateTime.UtcNow;
        var list = new ReadingList
        {
            Name = "New Reading List",
            SortOrder = context.ReadingLists.Count(),
            Type = ReadingListType.User,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.ReadingLists.Add(list);
        context.SaveChanges();

        AddIssuesToReadingList(context, list, SelectionBarIssueIds());
        context.SaveChanges();

        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
        ReloadAfterChange();
    }

    private void AddIssuesToReadingList(PaperbunkrDbContext context, ReadingList list, IReadOnlyList<int> issueIds)
    {
        var result = ReadingListManager.AddIssues(context, list.Id, issueIds);
        int added = result.Added;
        int skipped = result.Skipped;

        string message = (added, skipped) switch
        {
            (0, > 0) => $"All {skipped} already in \"{list.Name}\".",
            (_, 0) => $"Added {added} to \"{list.Name}\".",
            _ => $"Added {added} to \"{list.Name}\" ({skipped} already in list).",
        };
        _showToast("Added to reading list", message);
    }

    [RelayCommand]
    private void OpenQuickRate(int issueId)
    {
        if (!BlockIfRemote(new[] { issueId }))
        {
            _onQuickRate(issueId);
        }
    }

    [RelayCommand]
    private void RevealSeries(SeriesCardSample card)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == card.SeriesId);
        if (series is not null)
        {
            RevealInExplorerHelper.RevealSeries(series, _activity);
        }
    }

    [RelayCommand]
    private void DeleteIssue(int issueId) => DeleteIssues(Selection.UnionForAction(issueId));

    [RelayCommand]
    private void RemoveIssueKeepFile(int issueId) => DeleteIssues(Selection.UnionForAction(issueId), deleteFile: false);

    private void DeleteIssues(IReadOnlyList<int> issueIds, bool deleteFile = true)
    {
        issueIds = LocalIssuesOnly(issueIds);
        using var context = PaperbunkrDb.CreateContext();
        foreach (int issueId in issueIds)
        {
            var issue = context.Issues.Find(issueId);
            if (issue is null)
            {
                continue;
            }

            LibraryDeletionHelper.RemoveIssue(context, issue, deleteFile);
        }

        context.SaveChanges();
        Selection.Clear();
        SelectionCount = 0;
        LoadFromDatabase();
    }

    [RelayCommand]
    private void EditIssueProperties(int issueId) => OpenIssueEditor(Selection.UnionForAction(issueId));

    [RelayCommand]
    private void BulkEditSelection() => OpenIssueEditor(Selection.SelectedIds.ToList());

    [RelayCommand]
    private void BulkEditCurrentSelection()
    {
        if (IsSeriesGranularity)
        {
            BulkEditSeriesSelection();
        }
        else
        {
            BulkEditSelection();
        }
    }

    private void OpenIssueEditor(IReadOnlyList<int> issueIds)
    {
        issueIds = LocalIssuesOnly(issueIds);
        if (issueIds.Count == 0)
        {
            return;
        }

        if (issueIds.Count == 1)
        {
            _goIssueProperties(issueIds[0]);
        }
        else
        {
            _goBulkIssueProperties(issueIds);
        }
    }

    public void ToggleIssueSelection(IssueListRow row, bool isShiftHeld)
    {
        Selection.Toggle(GetOrderedVisibleIssueRows(), row, isShiftHeld);
        SelectionCount = Selection.Count;
    }

    [RelayCommand]
    private void ToggleIssueSelectionCheckbox(IssueListRow row) => ToggleIssueSelection(row, isShiftHeld: false);

    [RelayCommand]
    private void ClearSelection()
    {
        Selection.Clear(GetOrderedVisibleIssueRows());
        SelectionCount = 0;
    }

    [RelayCommand]
    private void SelectAllVisibleIssues()
    {
        Selection.SelectAll(GetOrderedVisibleIssueRows());
        SelectionCount = Selection.Count;
    }

    private IList<IssueListRow> GetOrderedVisibleIssueRows() =>
        IssueList.IsGrouped
            ? IssueList.Groups.SelectMany(g => g.Items).ToList()
            : IssueList.Rows;

    [ObservableProperty]
    private int _selectionCount;

    public bool HasSelection => SelectionCount > 0;

    public bool HasAnySelection => HasSelection || HasSeriesSelection || HasMemberSelection;

    public string RemoveKeepFileLabel => SelectionCount > 1 ? $"Remove {SelectionCount} from the library, keep the files" : "Remove from the library, keep the file";

    public string DeleteConfirmLabel => SelectionCount > 1 ? $"Yes, delete {SelectionCount} issues" : "Yes, delete this issue";

    partial void OnSelectionCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasAnySelection));
        OnPropertyChanged(nameof(DeleteConfirmLabel));
        OnPropertyChanged(nameof(RemoveKeepFileLabel));
        RaisePreviewSelectionStrip();
        RaiseBarItems();
    }

    public void ToggleSeriesSelection(SeriesCardSample card, bool isShiftHeld)
    {
        SeriesSelection.Toggle(GetOrderedVisibleSeriesCards(), card, isShiftHeld);
        SeriesSelectionCount = SeriesSelection.Count;
    }

    [RelayCommand]
    private void ToggleSeriesSelectionCheckbox(SeriesCardSample card) => ToggleSeriesSelection(card, isShiftHeld: false);

    [RelayCommand]
    private void ClearSeriesSelection()
    {
        SeriesSelection.Clear(GetOrderedVisibleSeriesCards());
        SeriesSelectionCount = 0;
    }

    [RelayCommand]
    private void SelectAllVisibleSeries()
    {
        SeriesSelection.SelectAll(GetOrderedVisibleSeriesCards());
        SeriesSelectionCount = SeriesSelection.Count;
    }

    private IList<SeriesCardSample> GetOrderedVisibleSeriesCards() =>
        IsGrouped ? Groups.SelectMany(g => g.Items).ToList() : Covers;

    [ObservableProperty]
    private int _seriesSelectionCount;

    public bool HasSeriesSelection => SeriesSelectionCount > 0;

    public string RemoveSeriesKeepFilesLabel => SeriesSelectionCount > 1 ? $"Remove {SeriesSelectionCount} series from the library, keep the files" : "Remove from the library, keep the files";

    public string DeleteSeriesConfirmLabel => SeriesSelectionCount > 1 ? $"Yes, delete {SeriesSelectionCount} series" : "Yes, delete this series";

    partial void OnSeriesSelectionCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasSeriesSelection));
        OnPropertyChanged(nameof(HasAnySelection));
        OnPropertyChanged(nameof(DeleteSeriesConfirmLabel));
        OnPropertyChanged(nameof(RemoveSeriesKeepFilesLabel));
        RaisePreviewSelectionStrip();
        RaiseBarItems();
    }

    [RelayCommand]
    private void BulkEditSeriesSelection()
    {
        var local = LocalSeriesOnly(SeriesSelection.SelectedIds.ToList());
        if (local.Count > 0)
        {
            _goBulkSeriesProperties(local);
        }
    }

    [RelayCommand]
    private void SelectAllVisible()
    {
        if (IsCollectionView)
        {
            _memberSelectionCollectionId = _activeCollectionId;
            MemberSelection.SelectAll(CollectionTiles);
            MemberSelectionCount = MemberSelection.Count;
            RaiseBarItems();
        }
        else if (IsSeriesGranularity)
        {
            SelectAllVisibleSeries();
        }
        else
        {
            SelectAllVisibleIssues();
        }
    }

    private bool _isConfirmingDelete;

    [RelayCommand]
    private async Task DeleteCurrentSelection()
    {
        if (_activeCollectionId is not null)
        {
            _ = RemoveSelectionFromActiveCollectionAsync();
            return;
        }

        if (_dialogs is null || _isConfirmingDelete)
        {
            return;
        }

        _isConfirmingDelete = true;
        try
        {
            if (IsSeriesGranularity)
            {
                await ConfirmAndDeleteSeries(_dialogs);
            }
            else
            {
                await ConfirmAndDeleteIssues(_dialogs);
            }
        }
        finally
        {
            _isConfirmingDelete = false;
        }
    }

    private async Task ConfirmAndDeleteIssues(IDialogService dialogs)
    {
        var ids = LocalIssuesOnly(Selection.SelectedIds.ToList());
        if (ids.Count == 0)
        {
            return;
        }

        string title = ids.Count == 1 ? "Delete comic" : "Delete comics";
        if (await DeleteConfirmation.AskAsync(dialogs, title, DeleteConfirmation.Count(ids.Count, "comic"), ids.Count))
        {
            DeleteIssues(ids);
        }
    }

    private async Task ConfirmAndDeleteSeries(IDialogService dialogs)
    {
        var selected = LocalSeriesOnly(SeriesSelection.SelectedIds.ToList());
        List<int> ids;
        int comics;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var found = context.Series.Where(s => selected.Contains(s.Id)).Select(s => new { s.Id, Comics = s.Issues.Count }).ToList();
            ids = found.Select(s => s.Id).ToList();
            comics = found.Sum(s => s.Comics);
        }

        if (ids.Count == 0)
        {
            return;
        }

        string subject = $"{ids.Count} series ({DeleteConfirmation.Count(comics, "comic")})";
        if (await DeleteConfirmation.AskAsync(dialogs, "Delete series", subject, comics))
        {
            DeleteSeriesList(ids);
        }
    }

    [RelayCommand]
    private void DeleteSeries(int seriesId) => DeleteSeriesList(SeriesSelection.UnionForAction(seriesId));

    [RelayCommand]
    private void RemoveSeriesKeepFiles(int seriesId) => DeleteSeriesList(SeriesSelection.UnionForAction(seriesId), deleteFile: false);

    private void DeleteSeriesList(IReadOnlyList<int> seriesIds, bool deleteFile = true)
    {
        seriesIds = LocalSeriesOnly(seriesIds);
        using var context = PaperbunkrDb.CreateContext();
        foreach (int seriesId in seriesIds)
        {
            var series = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == seriesId);
            if (series is null)
            {
                continue;
            }

            LibraryDeletionHelper.RemoveSeries(context, series, deleteFile);
        }

        context.SaveChanges();
        LoadFromDatabase();
    }

    [RelayCommand]
    private void SelectCard(SeriesCardSample? card)
    {
        if (card is not null)
        {
            _goDetail(card.SeriesId);
        }
    }

    private void SetSeriesContentType(int seriesId, ContentType type)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            SeriesContentTypeEditor.SetManual(series, type);
            context.SaveChanges();
            ReloadAfterChange();
        }
    }

    [RelayCommand] private void SetSeriesContentTypeComic(int seriesId) => SetSeriesContentType(seriesId, ContentType.Comic);
    [RelayCommand] private void SetSeriesContentTypeManga(int seriesId) => SetSeriesContentType(seriesId, ContentType.Manga);
    [RelayCommand] private void SetSeriesContentTypeManhua(int seriesId) => SetSeriesContentType(seriesId, ContentType.Manhua);
    [RelayCommand] private void SetSeriesContentTypeManhwa(int seriesId) => SetSeriesContentType(seriesId, ContentType.Manhwa);

    private void SetSeriesStatus(int seriesId, SeriesStatus status)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            series.Status = status;
            context.SaveChanges();
            InvalidateSeriesProjection(seriesId, s => s.Status = status);
        }
    }

    [RelayCommand] private void SetSeriesStatusUnknown(int seriesId) => SetSeriesStatus(seriesId, SeriesStatus.Unknown);
    [RelayCommand] private void SetSeriesStatusOngoing(int seriesId) => SetSeriesStatus(seriesId, SeriesStatus.Ongoing);
    [RelayCommand] private void SetSeriesStatusCompleted(int seriesId) => SetSeriesStatus(seriesId, SeriesStatus.Completed);
    [RelayCommand] private void SetSeriesStatusCancelled(int seriesId) => SetSeriesStatus(seriesId, SeriesStatus.Cancelled);
    [RelayCommand] private void SetSeriesStatusHiatus(int seriesId) => SetSeriesStatus(seriesId, SeriesStatus.Hiatus);

    private void SetSeriesReadingStatus(int seriesId, ReadingStatus status)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            series.ReadingStatus = status;
            context.SaveChanges();
            InvalidateSeriesProjection(seriesId, s => s.ReadingStatus = status);
        }
    }

    [RelayCommand] private void SetSeriesReadingStatusUnknown(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.Unknown);
    [RelayCommand] private void SetSeriesReadingStatusPlanned(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.Planned);
    [RelayCommand] private void SetSeriesReadingStatusReading(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.Reading);
    [RelayCommand] private void SetSeriesReadingStatusCompleted(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.Completed);
    [RelayCommand] private void SetSeriesReadingStatusPaused(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.Paused);
    [RelayCommand] private void SetSeriesReadingStatusDropped(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.Dropped);
    [RelayCommand] private void SetSeriesReadingStatusReReading(int seriesId) => SetSeriesReadingStatus(seriesId, ReadingStatus.ReReading);

    private void SetSeriesReadingMode(int seriesId, ReadingMode mode)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            series.ReadingMode = mode;
            context.SaveChanges();
            InvalidateSeriesProjection(seriesId, s => s.ReadingMode = mode);
        }
    }

    [RelayCommand] private void SetSeriesReadingModeLeftToRight(int seriesId) => SetSeriesReadingMode(seriesId, ReadingMode.LeftToRight);
    [RelayCommand] private void SetSeriesReadingModeRightToLeft(int seriesId) => SetSeriesReadingMode(seriesId, ReadingMode.RightToLeft);

    [RelayCommand]
    private void CreatePlaceholderIssue()
    {
        if (string.IsNullOrWhiteSpace(NewIssueSeriesName) || string.IsNullOrWhiteSpace(NewIssueNumber))
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        string trimmedSeriesName = NewIssueSeriesName.Trim();

        bool seriesIsNew = !context.Series.Any(s => s.Name.ToLower() == trimmedSeriesName.ToLower());

        var issue = ReadingListMatcher.ResolveOrCreatePlaceholder(
            context, trimmedSeriesName, NewIssueNumber.Trim(), null, null, null, out bool wasCreated);

        if (seriesIsNew && issue.Series is { } newSeries)
        {
            SeriesContentTypeEditor.SetManual(newSeries, NewIssueContentType);
            if (ShowAddReadingModePicker)
            {
                newSeries.ReadingMode = NewIssueReadingMode;
            }

            context.SaveChanges();
        }

        ActiveDropdown = null;
        NewIssueSeriesName = string.Empty;
        NewIssueNumber = string.Empty;
        NewIssueContentType = ContentType.Comic;
        NewIssueReadingMode = ReadingMode.RightToLeft;
        _goToNewIssueProperties(issue.Id, issue.SeriesId, wasCreated);
    }

    [ObservableProperty]
    private LibraryViewMode _viewMode = LibraryViewMode.PosterGrid;

    [ObservableProperty]
    private LibraryGridCoverFit _gridCoverFit = LibraryGridCoverFit.Poster;

    [ObservableProperty]
    private bool _playEntranceAnimation;

    public bool IsGridView => ViewMode == LibraryViewMode.PosterGrid && !IsCollectionView;
    public bool IsListView => ViewMode == LibraryViewMode.List && !IsCollectionView;
    public bool IsDetailsTableView => ViewMode == LibraryViewMode.DetailsTable && !IsCollectionView;

    public bool IsBookshelfView => ViewMode == LibraryViewMode.Bookshelf && !IsCollectionView;

    public bool IsPosterGrid => IsGridView && GridCoverFit == LibraryGridCoverFit.Poster;
    public bool IsPanoramaGrid => IsGridView && GridCoverFit == LibraryGridCoverFit.Panorama;
    public bool IsTilesView => IsGridView && GridCoverFit == LibraryGridCoverFit.Tiles;

    public bool IsGridDogEarScope => IsCoverOverlayScope;

    public bool IsCoverOverlayScope => IsPosterGrid || IsPanoramaGrid;

    public bool IsOverlayBadgeScope => !IsDetailsTableView && !IsBookshelfView;

    public bool IsLanguageBadgeScope => IsListView || IsTilesView;

    public bool IsContinueReadingScope => IsSeriesGranularity && (IsPosterGrid || IsPanoramaGrid || IsTilesView);

    public bool IsGridDensityScope => IsPosterGrid || IsTilesView;

    private void RaiseToggleScopesChanged()
    {
        OnPropertyChanged(nameof(IsGridDensityScope));
        OnPropertyChanged(nameof(IsGridDogEarScope));
        OnPropertyChanged(nameof(IsCoverOverlayScope));
        OnPropertyChanged(nameof(IsOverlayBadgeScope));
        OnPropertyChanged(nameof(IsLanguageBadgeScope));
        OnPropertyChanged(nameof(IsContinueReadingScope));
    }

    public bool ShowPreviewPanelColumn => IsLibraryPreviewPanelVisible && !IsDetailsTableView;

    partial void OnViewModeChanged(LibraryViewMode value)
    {
        RaiseViewModeDerivedChanged();
        OnPropertyChanged(nameof(DisplayModeLabel));
        PlayEntranceAnimation = false;
        PlayEntranceAnimation = true;
        SaveLibrarySettings();
    }

    public event Action? GridCoverFitChanging;

    public event Action? GridCoverFitChanged;

    partial void OnGridCoverFitChanging(LibraryGridCoverFit oldValue, LibraryGridCoverFit newValue) =>
        GridCoverFitChanging?.Invoke();

    partial void OnGridCoverFitChanged(LibraryGridCoverFit value)
    {
        OnPropertyChanged(nameof(IsPosterGrid));
        OnPropertyChanged(nameof(IsPanoramaGrid));
        OnPropertyChanged(nameof(IsTilesView));
        OnPropertyChanged(nameof(DisplayModeLabel));
        RaiseToggleScopesChanged();
        SaveLibrarySettings();
        GridCoverFitChanged?.Invoke();
    }

    private void RaiseViewModeDerivedChanged()
    {
        OnPropertyChanged(nameof(IsGridView));
        OnPropertyChanged(nameof(IsGridDogEarScope));
        OnPropertyChanged(nameof(IsPosterGrid));
        OnPropertyChanged(nameof(IsPanoramaGrid));
        OnPropertyChanged(nameof(IsTilesView));
        OnPropertyChanged(nameof(IsListView));
        OnPropertyChanged(nameof(IsDetailsTableView));
        OnPropertyChanged(nameof(IsBookshelfView));
        OnPropertyChanged(nameof(ShowPreviewPanelColumn));
        RaiseToggleScopesChanged();
    }

    private void RaiseCollectionViewChanged()
    {
        OnPropertyChanged(nameof(IsCollectionView));
        RaiseViewModeDerivedChanged();
    }

    [RelayCommand]
    private void SetViewMode(LibraryViewMode mode) => ViewMode = mode;

    [RelayCommand]
    private void SetGridCoverFit(LibraryGridCoverFit fit) => GridCoverFit = fit;

    [RelayCommand]
    private void SelectPosterGrid()
    {
        ViewMode = LibraryViewMode.PosterGrid;
        GridCoverFit = LibraryGridCoverFit.Poster;
    }

    [RelayCommand]
    private void SelectPanoramaGrid()
    {
        ViewMode = LibraryViewMode.PosterGrid;
        GridCoverFit = LibraryGridCoverFit.Panorama;
    }

    [RelayCommand]
    private void SelectTilesGrid()
    {
        ViewMode = LibraryViewMode.PosterGrid;
        GridCoverFit = LibraryGridCoverFit.Tiles;
    }

    public string DisplayModeLabel => ViewMode switch
    {
        LibraryViewMode.PosterGrid => GridCoverFit switch
        {
            LibraryGridCoverFit.Panorama => "Panorama grid",
            LibraryGridCoverFit.Tiles => "Tiles",
            _ => "Poster grid",
        },
        LibraryViewMode.List => "List",
        LibraryViewMode.DetailsTable => "Details",
        LibraryViewMode.Bookshelf => "Bookshelf",
        _ => "Display",
    };

    [ObservableProperty]
    private bool _isLibraryPreviewPanelVisible = true;

    partial void OnIsLibraryPreviewPanelVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowPreviewPanelColumn));
        MarkPreviewed();
        SaveLibrarySettings();
    }

    [RelayCommand]
    private void ToggleLibraryPreviewPanel()
    {
        if (!IsLibraryPreviewPanelVisible && IsSeriesGranularity && PreviewSeries is null)
        {
            PreviewSeries = ContinueHero ?? Covers.FirstOrDefault();
        }

        IsLibraryPreviewPanelVisible = !IsLibraryPreviewPanelVisible;
    }

    [ObservableProperty]
    private double _libraryPreviewPanelWidth = 320;

    partial void OnLibraryPreviewPanelWidthChanged(double value) => SaveLibrarySettings();

    [ObservableProperty]
    private IssueListRow? _previewIssue;

    [ObservableProperty]
    private SeriesCardSample? _previewSeries;

    [ObservableProperty]
    private IssueListRow? _previewDrillIssue;

    public bool ShowSeriesPreview => PreviewDrillIssue is null && IsSeriesGranularity && PreviewSeries is not null;
    public bool ShowIssuePreview => PreviewDrillIssue is not null || (IsIssueGranularity && PreviewIssue is not null);

    public IssueListRow? ActivePreviewIssue => PreviewDrillIssue ?? PreviewIssue;

    public bool HasPreviewDrill => PreviewDrillIssue is not null;

    private ReadingPace _previewPace = ReadingPace.Unknown;
    private DateTime _previewPaceLoadedUtc = DateTime.MinValue;

    public string? PreviewTimeLeft
    {
        get
        {
            if (ActivePreviewIssue is not { IsRead: false, PageCount: int pages and > 0 } row)
            {
                return null;
            }

            if (DateTime.UtcNow - _previewPaceLoadedUtc > TimeSpan.FromMinutes(5))
            {
                _previewPaceLoadedUtc = DateTime.UtcNow;
                try
                {
                    using var context = PaperbunkrDb.CreateContext();
                    _previewPace = ReadingPaceResolver.Load(context);
                }
                catch (Exception)
                {
                    _previewPace = ReadingPace.Unknown;
                }
            }

            int pagesLeft = (int)Math.Ceiling(pages * (1 - row.ReadFraction));
            return TimeLeftFormatter.Left(_previewPace.TimeFor(ReadingItemType.Comic, pagesLeft));
        }
    }

    public bool HasPreviewTimeLeft => PreviewTimeLeft is not null;

    public string PreviewBackLabel => PreviewSeries is { } series ? $"← {series.Name}" : "← Back";

    partial void OnPreviewDrillIssueChanged(IssueListRow? value) => RaisePreviewStateChanged();

    [RelayCommand]
    private void DrillIntoIssue(IssueListRow? row)
    {
        if (row is not null)
        {
            PreviewDrillIssue = row;
        }
    }

    [RelayCommand]
    public void ClearPreviewDrill() => PreviewDrillIssue = null;

    private void RaisePreviewStateChanged()
    {
        OnPropertyChanged(nameof(ShowSeriesPreview));
        OnPropertyChanged(nameof(ShowIssuePreview));
        OnPropertyChanged(nameof(ShowIdlePreview));
        OnPropertyChanged(nameof(ActivePreviewIssue));
        OnPropertyChanged(nameof(PreviewTimeLeft));
        OnPropertyChanged(nameof(HasPreviewTimeLeft));
        OnPropertyChanged(nameof(HasPreviewDrill));
        OnPropertyChanged(nameof(PreviewBackLabel));
    }

    private bool _reResolvingPreview;

    private void ReResolvePreview()
    {
        if (PreviewIssue is null && PreviewSeries is null && PreviewDrillIssue is null)
        {
            return;
        }

        _reResolvingPreview = true;
        try
        {
            IssueListRow? Fresh(IssueListRow? old) =>
                old is null ? null : IssueList.Rows.FirstOrDefault(r => r.Id == old.Id)
                    ?? IssueList.Groups.SelectMany(g => g.Items).FirstOrDefault(r => r.Id == old.Id)
                    ?? old;

            PreviewIssue = Fresh(PreviewIssue);
            PreviewDrillIssue = Fresh(PreviewDrillIssue);
            if (PreviewSeries is { } series)
            {
                PreviewSeries = GetOrderedVisibleSeriesCards().FirstOrDefault(c => c.SeriesId == series.SeriesId) ?? series;
            }
        }
        finally
        {
            _reResolvingPreview = false;
        }
    }

    private IReadOnlyList<IssueListRow> PreviewSeriesRows(int seriesId)
    {
        if (_projection is { } projection)
        {
            foreach (var entry in projection.Entries)
            {
                if (entry.Series.Id == seriesId)
                {
                    return entry.IssueRows;
                }
            }
        }

        return IssueList.Rows.Where(r => r.SeriesId == seriesId).ToList();
    }

    public string PreviewSeriesReadLabel => PreviewSeries is { } s ? $"{s.IssueCount - s.UnreadCount} of {s.IssueCount} read" : string.Empty;

    public string PreviewSeriesPrimaryLabel
    {
        get
        {
            if (PreviewSeries is not { } s || !s.HasContinueReading || (s.UnreadCount >= s.IssueCount && s.ContinueReadingPage is null))
            {
                return "▶ Read";
            }

            string label = s.ContinueReadingNumber is { } number ? $"▶ Continue #{number}" : "▶ Continue";
            return s.ContinueReadingPage is int page ? $"{label} · p. {page}" : label;
        }
    }

    [RelayCommand]
    private void PreviewSeriesPrimary()
    {
        if (PreviewSeries is not { } series)
        {
            return;
        }

        int? issueId = series.ContinueReadingIssueId
            ?? PreviewSeriesRows(series.SeriesId).OrderBy(r => r.NumberSortKey ?? float.MaxValue).Select(r => (int?)r.Id).FirstOrDefault();
        if (issueId is int id)
        {
            _goReaderForIssue(id);
        }
    }

    [RelayCommand]
    private void MarkPreviewIssueRead(int issueId) => MarkIssuesRead(new[] { issueId });

    [RelayCommand]
    private void MarkPreviewIssueUnread(int issueId) => MarkIssuesUnread(new[] { issueId });

    [RelayCommand]
    private void MarkPreviewSeriesRead() => MarkIssuesRead(PreviewSeriesIssueIds());

    [RelayCommand]
    private void MarkPreviewSeriesUnread() => MarkIssuesUnread(PreviewSeriesIssueIds());

    private List<int> PreviewSeriesIssueIds() =>
        PreviewSeries is { } series ? PreviewSeriesRows(series.SeriesId).Select(r => r.Id).ToList() : new List<int>();

    public bool ShowPreviewSelectionStrip => PreviewSelectedCount > 1;

    private int PreviewSelectedCount => IsSeriesGranularity ? SeriesSelectionCount : SelectionCount;

    public string PreviewSelectionStripText => $"{PreviewSelectedCount} selected · showing focused";

    private void RaisePreviewSelectionStrip()
    {
        OnPropertyChanged(nameof(ShowPreviewSelectionStrip));
        OnPropertyChanged(nameof(PreviewSelectionStripText));
    }

    private HashSet<string> _collapsedPreviewSections = new(StringComparer.Ordinal);

    public bool IsPreviewCreditsOpen => !_collapsedPreviewSections.Contains("credits");
    public bool IsPreviewStoryOpen => !_collapsedPreviewSections.Contains("story");
    public bool IsPreviewFileOpen => !_collapsedPreviewSections.Contains("file");
    public bool IsPreviewDetailsOpen => !_collapsedPreviewSections.Contains("details");
    public bool IsPreviewStoryCollapsed => !IsPreviewStoryOpen;
    public bool IsPreviewFileCollapsed => !IsPreviewFileOpen;
    public bool IsPreviewDetailsCollapsed => !IsPreviewDetailsOpen;

    [RelayCommand]
    private void TogglePreviewSection(string key)
    {
        if (!_collapsedPreviewSections.Remove(key))
        {
            _collapsedPreviewSections.Add(key);
        }

        RaisePreviewSectionsChanged();

        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().LibraryPreviewCollapsedSections = string.Join(',', _collapsedPreviewSections.OrderBy(k => k, StringComparer.Ordinal));
        context.SaveChanges();
    }

    private void RaisePreviewSectionsChanged()
    {
        OnPropertyChanged(nameof(IsPreviewCreditsOpen));
        OnPropertyChanged(nameof(IsPreviewStoryOpen));
        OnPropertyChanged(nameof(IsPreviewFileOpen));
        OnPropertyChanged(nameof(IsPreviewDetailsOpen));
        OnPropertyChanged(nameof(IsPreviewStoryCollapsed));
        OnPropertyChanged(nameof(IsPreviewFileCollapsed));
        OnPropertyChanged(nameof(IsPreviewDetailsCollapsed));
    }

    private static HashSet<string> ParseCollapsedSections(string? text) =>
        new((text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);

    public bool ShowNoResultsPreview => ShowEmptyState;

    public bool ShowIdlePreview => !ShowSeriesPreview && !ShowIssuePreview && !ShowNoResultsPreview;

    partial void OnPreviewIssueChanged(IssueListRow? value)
    {
        if (!_reResolvingPreview)
        {
            PreviewDrillIssue = null;
        }

        RaisePreviewStateChanged();
    }

    partial void OnPreviewSeriesChanged(SeriesCardSample? value)
    {
        if (!_reResolvingPreview)
        {
            PreviewDrillIssue = null;
        }

        RaisePreviewStateChanged();
        OnPropertyChanged(nameof(PreviewSeriesReadLabel));
        OnPropertyChanged(nameof(PreviewSeriesPrimaryLabel));

        PreviewSeriesIssueRail.Clear();
        RebuildPreviewIssueChips(value);
        if (value is not null)
        {
            foreach (var row in PreviewSeriesRows(value.SeriesId)
                .OrderBy(r => r.NumberSortKey ?? float.MaxValue))
            {
                PreviewSeriesIssueRail.Add(new PosterRailItem
                {
                    Id = row.Id,
                    Name = row.Number is { Length: > 0 } number ? $"#{number}" : row.Title,
                    CoverBrush = row.CoverBrush,
                    CoverKey = row.CoverKey,
                    IsRead = row.IsRead,
                    Payload = row,
                });
            }
        }
    }

    public ObservableCollection<PosterRailItem> PreviewSeriesIssueRail { get; } = new();

    internal const int PreviewIssueChipLimit = 150;

    public BulkObservableCollection<PreviewIssueChip> PreviewSeriesIssueChips { get; } = new();

    public string PreviewIssueChipsCaption { get; private set; } = string.Empty;

    public bool HasPreviewIssueChipsCaption => PreviewIssueChipsCaption.Length > 0;

    private void RebuildPreviewIssueChips(SeriesCardSample? series)
    {
        var chips = new List<PreviewIssueChip>();
        string caption = string.Empty;
        if (series is not null)
        {
            var rows = PreviewSeriesRows(series.SeriesId).OrderBy(r => r.NumberSortKey ?? float.MaxValue).ToList();
            int missing = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.IsMissing)
                {
                    missing++;
                }

                if (i >= PreviewIssueChipLimit)
                {
                    continue;
                }

                string label = row.Number is { Length: > 0 } number ? number : (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
                bool isNext = row.Id == series.ContinueReadingIssueId;
                bool inProgress = !row.IsRead && row.ReadFraction > 0;
                chips.Add(new PreviewIssueChip
                {
                    Row = row,
                    Label = label,
                    IsRead = row.IsRead,
                    IsNext = isNext,
                    IsMissing = row.IsMissing,
                    Title = string.IsNullOrWhiteSpace(row.Title) || string.Equals(row.Title, row.SeriesName, StringComparison.OrdinalIgnoreCase)
                        ? $"#{label}"
                        : $"#{label} {row.Title}",
                    StateLabel = row.IsMissing ? "File missing"
                        : isNext ? (inProgress ? "Next to read, in progress" : "Next to read")
                        : row.IsRead ? "Read"
                        : inProgress ? "In progress"
                        : "Unread",
                });
            }

            caption = missing > 0 ? $"{missing} {(missing == 1 ? "file" : "files")} missing"
                : rows.Count > PreviewIssueChipLimit ? $"first {PreviewIssueChipLimit} of {rows.Count}"
                : string.Empty;
        }

        PreviewSeriesIssueChips.ReplaceAll(chips);
        PreviewIssueChipsCaption = caption;
        OnPropertyChanged(nameof(PreviewIssueChipsCaption));
        OnPropertyChanged(nameof(HasPreviewIssueChipsCaption));
    }

    private void RaisePreviewGranularityChanged()
    {
        RaisePreviewStateChanged();
        RaisePreviewSelectionStrip();
    }

    private double _gridDensity = 1.0;

    public double GridDensity
    {
        get => _gridDensity;
        set
        {
            double clamped = Math.Clamp(value, 0.6, 1.6);
            if (SetProperty(ref _gridDensity, clamped))
            {
                OnPropertyChanged(nameof(PosterCardWidth));
                OnPropertyChanged(nameof(PosterCoverHeight));
                OnPropertyChanged(nameof(PosterCardHeight));
                OnPropertyChanged(nameof(EffectiveShowTileTitles));
                OnPropertyChanged(nameof(TilesThumbWidth));
                OnPropertyChanged(nameof(TilesThumbHeight));
                OnPropertyChanged(nameof(TilesCardWidth));
                OnPropertyChanged(nameof(TilesCardHeight));
                SaveLibrarySettings();
            }
        }
    }

    private double PosterTitleRowHeight => 8 + (17 * Math.Max(1, CaptionLineCount));

    public double PosterTitleTextHeight => PosterTitleRowHeight - 8;

    private const double PosterCoverGutterVertical = 15;

    private const double PosterTitleHideThreshold = 108;

    private double EffectiveDensity => GridDensity * Services.TileScale.Factor;

    private void RaiseTileSizes()
    {
        OnPropertyChanged(nameof(PosterCardWidth));
        OnPropertyChanged(nameof(PosterCoverHeight));
        OnPropertyChanged(nameof(PosterCardHeight));
        OnPropertyChanged(nameof(EffectiveShowTileTitles));
        OnPropertyChanged(nameof(TilesThumbWidth));
        OnPropertyChanged(nameof(TilesThumbHeight));
        OnPropertyChanged(nameof(TilesCardWidth));
        OnPropertyChanged(nameof(TilesCardHeight));
    }

    private IDisposable? _tileScaleSubscription;

    public double PosterCardWidth => 150 * EffectiveDensity;

    public double PosterCoverHeight => 216 * EffectiveDensity;

    public double PosterCardHeight => PosterCoverHeight + PosterCoverGutterVertical + (EffectiveShowTileTitles ? PosterTitleRowHeight : 0);

    private const double TilesRingGutterTotal = 8;

    public double TilesThumbWidth => 48 * EffectiveDensity;
    public double TilesThumbHeight => 68 * EffectiveDensity;
    public double TilesCardWidth => (260 * EffectiveDensity) + TilesRingGutterTotal;

    public double TilesCardHeight => TilesThumbHeight + 18 + TilesRingGutterTotal;

    [ObservableProperty]
    private bool _showTileTitles = true;

    partial void OnShowTileTitlesChanged(bool value)
    {
        OnPropertyChanged(nameof(EffectiveShowTileTitles));
        OnPropertyChanged(nameof(PosterCardHeight));
        SaveLibrarySettings();
    }

    public bool EffectiveShowTileTitles => ShowTileTitles && CaptionLineCount > 0 && PosterCardWidth >= PosterTitleHideThreshold;

    public double PanoramaCardHeight => SeriesCardSample.PanoramaHeight;

    public double PanoramaTileWidth => SeriesCardSample.ComputePanoramaWidth(SeriesCardSample.DefaultCoverAspectRatio) + (2 * SeriesCardSample.PanoramaRingGutter);

    public double PanoramaGridItemHeight => PanoramaCardHeight + 42 + (2 * SeriesCardSample.PanoramaRingGutter);

    [ObservableProperty]
    private bool _showUnreadBadge = true;

    partial void OnShowUnreadBadgeChanged(bool value) => SaveLibrarySettings();

    [ObservableProperty]
    private bool _showCollectionBadges;

    partial void OnShowCollectionBadgesChanged(bool value)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.GetOrCreateAppSettings().ShowCollectionBadges = value;
            context.SaveChanges();
        }

        ReloadAfterChange();
    }

    [ObservableProperty]
    private bool _showPublisherBadge;

    partial void OnShowPublisherBadgeChanged(bool value) => SaveLibrarySettings();

    [ObservableProperty]
    private bool _showLanguageBadge;

    partial void OnShowLanguageBadgeChanged(bool value)
    {
        RaiseLanguageDisplayChanged();
        SaveLibrarySettings();
    }

    [ObservableProperty]
    private bool _useLanguageIcon;

    partial void OnUseLanguageIconChanged(bool value)
    {
        RaiseLanguageDisplayChanged();
        SaveLibrarySettings();
    }

    public bool IsLanguageOff => !ShowLanguageBadge;
    public bool IsLanguageText => ShowLanguageBadge && !UseLanguageIcon;
    public bool IsLanguageFlag => ShowLanguageBadge && UseLanguageIcon;

    private void RaiseLanguageDisplayChanged()
    {
        OnPropertyChanged(nameof(IsLanguageOff));
        OnPropertyChanged(nameof(IsLanguageText));
        OnPropertyChanged(nameof(IsLanguageFlag));
    }

    [RelayCommand]
    private void SetLanguageDisplay(string? mode)
    {
        switch (mode)
        {
            case "Text":
                UseLanguageIcon = false;
                ShowLanguageBadge = true;
                break;
            case "Flag":
                UseLanguageIcon = true;
                ShowLanguageBadge = true;
                break;
            default:
                ShowLanguageBadge = false;
                break;
        }
    }

    public bool ShowProgressBar
    {
        get => CosmeticThumbnailSettings.ProgressRing;
        set
        {
            if (CosmeticThumbnailSettings.ProgressRing == value)
            {
                return;
            }

            CosmeticThumbnailSettings.ProgressRing = value;
            using (var context = PaperbunkrDb.CreateContext())
            {
                context.GetOrCreateAppSettings().ProgressRing = value;
                context.SaveChanges();
            }

            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    private bool _showContinueReadingButton;

    partial void OnShowContinueReadingButtonChanged(bool value) => SaveLibrarySettings();

    [ObservableProperty]
    private bool _dogEarThumbnails = true;

    partial void OnDogEarThumbnailsChanged(bool value)
    {
        CosmeticThumbnailSettings.DogEarThumbnails = value;
        SaveLibrarySettings();
    }

    [ObservableProperty]
    private bool _numericRatingThumbnails = true;

    partial void OnNumericRatingThumbnailsChanged(bool value)
    {
        CosmeticThumbnailSettings.NumericRatingThumbnails = value;
        SaveLibrarySettings();
    }

    [RelayCommand]
    private void ContinueReading(SeriesCardSample? card)
    {
        if (card?.ContinueReadingIssueId is int issueId)
        {
            _goReaderForIssue(issueId);
        }
    }
}
