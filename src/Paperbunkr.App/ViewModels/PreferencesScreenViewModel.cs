using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using NetSparkleUpdater.Enums;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Tracking;
using Paperbunkr.Data.Tracking.Adapters;
using Paperbunkr.Data.VirtualTags;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel : ViewModelBase
{
    private readonly ThemeService _themeService;
    private readonly IFilePickerService _filePicker;
    private readonly LibraryFolderScanner _libraryScanner;
    private readonly LibraryHealthService _libraryHealth;
    private readonly Action<int, int> _openIssueAtPage;
    private readonly FileAssociationService _fileAssociationService;
    private readonly BackupService _backupService;
    private readonly UpdateService _updateService;
    private readonly Action<string, string> _showToast;
    private readonly Action<int, bool> _enqueueMetadataWriteBack;
    private readonly Action _openMigration;
    private readonly Action _openDesignShowcase;
    private readonly IActivityService _activity;
    private readonly IDialogService _dialogService;
    private readonly Action _reloadFolderWatch;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private bool _isLoaded;
    private bool _suppressFontApply;
    private bool _suppressMotionApply;
    private bool _suppressBehaviorApply;
    private bool _suppressVirtualTagApply;
    private bool _suppressBackupSettingsApply;
    private bool _suppressThemeOptionsApply;
    private readonly IInputService _input;
    private Issue _previewIssue = SampleIssue();
    private Series? _previewSeries = new() { Name = "Sample Series" };

    public PreferencesScreenViewModel(
        ThemeService themeService,
        IFilePickerService filePicker,
        LibraryFolderScanner libraryScanner,
        FileAssociationService fileAssociationService,
        BackupService backupService,
        IInputService input,
        Action<string, string> showToast,
        NeedsReviewViewModel needsReview,
        PluginScreenViewModel plugin,
        Action openMigration,
        IActivityService activity,
        IDialogService dialogService,
        Action reloadFolderWatch,
        Action openDesignShowcase,
        UpdateService updateService,
        Action<int, bool>? enqueueMetadataWriteBack = null,
        LibraryHealthService? libraryHealth = null,
        Action<int, int>? openIssueAtPage = null)
        : this(themeService, filePicker, libraryScanner, fileAssociationService, backupService, input, showToast, needsReview, plugin, openMigration, activity, dialogService, reloadFolderWatch, openDesignShowcase, updateService, PaperbunkrDb.CreateContext, enqueueMetadataWriteBack, libraryHealth, openIssueAtPage)
    {
    }

    internal PreferencesScreenViewModel(
        ThemeService themeService,
        IFilePickerService filePicker,
        LibraryFolderScanner libraryScanner,
        FileAssociationService fileAssociationService,
        BackupService backupService,
        IInputService input,
        Action<string, string> showToast,
        NeedsReviewViewModel needsReview,
        PluginScreenViewModel plugin,
        Action openMigration,
        IActivityService activity,
        IDialogService dialogService,
        Action reloadFolderWatch,
        Action openDesignShowcase,
        UpdateService updateService,
        Func<PaperbunkrDbContext> contextFactory,
        Action<int, bool>? enqueueMetadataWriteBack = null,
        LibraryHealthService? libraryHealth = null,
        Action<int, int>? openIssueAtPage = null)
    {
        TextureChoices = ReaderBackgroundTextures.All
            .Select(t => new ReaderTextureChoice(t.Id, t.DisplayName, SetBackgroundTexture))
            .ToList();
        RefreshTextureChoices(null);
        _openIssueAtPage = openIssueAtPage ?? ((_, _) => { });
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack ?? ((_, _) => { });
        _openDesignShowcase = openDesignShowcase;
        _themeService = themeService;
        _filePicker = filePicker;
        _libraryScanner = libraryScanner;
        _libraryHealth = libraryHealth ?? new LibraryHealthService(contextFactory);
        _fileAssociationService = fileAssociationService;
        _backupService = backupService;
        Shortcuts = new ShortcutsEditorViewModel(input, filePicker, showToast);

        ScrollToAnchorRequested += anchor =>
        {
            if (anchor.StartsWith("shortcuts.", StringComparison.Ordinal))
            {
                Shortcuts.SelectGroupByTag(anchor);
            }
        };

        _input = input;
        _updateService = updateService;
        _showToast = showToast;
        NeedsReview = needsReview;
        InitLibraryHealthTabs();
        Plugin = plugin;
        _openMigration = openMigration;
        _activity = activity;
        _dialogService = dialogService;
        _reloadFolderWatch = reloadFolderWatch;
        _contextFactory = contextFactory;
        Themes = new ObservableCollection<ThemeSummary>();
        FontFamilies = new ObservableCollection<string>();
        VirtualTags = new ObservableCollection<VirtualTagSummary>();
        WatchedFolders = new ObservableCollection<WatchedFolderSummary>();
        BookFolders = new ObservableCollection<BookFolderSummary>();
        FileAssociations = new ObservableCollection<FileAssociationSummary>();
        Backups = new ObservableCollection<BackupRowViewModel>();
        ScheduledTasks = new ObservableCollection<ScheduledTaskRow>();
        MissingFileItems = new ObservableCollection<MissingFileRowViewModel>();
        PageReportItems = new ObservableCollection<PageReportRowViewModel>();
        RecentlyRemovedItems = new ObservableCollection<RemovedLibraryEntryRowViewModel>();
        SimilarSeriesCandidates = new ObservableCollection<SeriesConflictRowViewModel>();
        SimilarSeriesCandidates.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasSimilarSeriesCandidates));
            OnPropertyChanged(nameof(NoSimilarSeriesCandidates));
        };
        EmptySeriesItems = new ObservableCollection<EmptySeriesRowViewModel>();
        EmptyIssueItems = new ObservableCollection<MissingFileRowViewModel>();
        DismissedMissingFileItems = new ObservableCollection<MissingFileRowViewModel>();
        DismissedEmptySeriesItems = new ObservableCollection<EmptySeriesRowViewModel>();
        DismissedEmptyIssueItems = new ObservableCollection<MissingFileRowViewModel>();

        SourceProviderRows = new ObservableCollection<ConnectionProviderRow>(ConnectionProviderRow.CreateSourceProviders());
        TrackerProviderRows = new ObservableCollection<ConnectionProviderRow>(ConnectionProviderRow.CreateTrackerProviders());
        DownloadProviderRows = new ObservableCollection<ConnectionProviderRow>(ConnectionProviderRow.CreateDownloadProviders());

        Acquisition = new AcquisitionSettingsViewModel(_contextFactory, () => ActiveSection = PreferencesSection.Connections);
        GcdData = new GcdDataSettingsViewModel(_contextFactory, _activity);
        MetronSync = new MetronSyncSettingsViewModel(_contextFactory, _activity);
        VerseDbSync = new VerseDbSyncSettingsViewModel(_contextFactory, _activity);
        OrganizeScrape = new OrganizeScrapeSettingsViewModel(
            _contextFactory, () => ActiveSection = PreferencesSection.Connections,
            new Scraper.ProfileManagerViewModel(
                new Paperbunkr.Data.Organizing.OrganizerProfileStore(_contextFactory),
                organizerService: Scraper.OrganizeCoordinator.CreateService(_contextFactory),
                createDbContext: _contextFactory,
                activity: _activity,
                filePicker: _filePicker));
        Acquisition.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AcquisitionSettingsViewModel.IsProwlarrConnected) or nameof(AcquisitionSettingsViewModel.IsQBittorrentConnected))
            {
                SyncDownloadRowsFromViewModel();
            }
        };

        ComicVineRow.SaveCommand = SaveComicVineCredentialsCommand;
        ComicVineRow.DisconnectCommand = DisconnectComicVineCommand;
        VerseDBRow.SaveCommand = SaveVerseDBCredentialsCommand;
        VerseDBRow.TestCommand = TestVerseDBConnectionCommand;
        VerseDBRow.DisconnectCommand = DisconnectVerseDBCommand;
        MetronRow.PrimaryCommand = SaveMetronCredentialsCommand;
        MetronRow.TestCommand = TestMetronConnectionCommand;
        MetronRow.DisconnectCommand = DisconnectMetronCommand;

        AniListRow.ConnectCommand = ConnectAniListCommand;
        AniListRow.CompleteCommand = CompleteAniListConnectCommand;
        AniListRow.DisconnectCommand = DisconnectAniListCommand;
        MyAnimeListRow.ConnectCommand = ConnectMyAnimeListCommand;
        MyAnimeListRow.CompleteCommand = CompleteMyAnimeListConnectCommand;
        MyAnimeListRow.DisconnectCommand = DisconnectMyAnimeListCommand;
        ShikimoriRow.ConnectCommand = ConnectShikimoriCommand;
        ShikimoriRow.CompleteCommand = CompleteShikimoriConnectCommand;
        ShikimoriRow.DisconnectCommand = DisconnectShikimoriCommand;
        BangumiRow.SaveCommand = SaveBangumiTokenCommand;
        BangumiRow.DisconnectCommand = DisconnectBangumiCommand;
        MangaBakaRow.SaveCommand = SaveMangaBakaTokenCommand;
        MangaBakaRow.DisconnectCommand = DisconnectMangaBakaCommand;
        MangaUpdatesRow.PrimaryCommand = ConnectMangaUpdatesCommand;
        MangaUpdatesRow.DisconnectCommand = DisconnectMangaUpdatesCommand;
        KitsuRow.PrimaryCommand = ConnectKitsuCommand;
        KitsuRow.DisconnectCommand = DisconnectKitsuCommand;
        MangaDexRow.PrimaryCommand = ConnectMangaDexCommand;
        MangaDexRow.DisconnectCommand = DisconnectMangaDexCommand;

        InitConnectionTiles();
        InitShell();

        ClearComicCoverCacheConfirm = new TwoStepConfirm(
            onConfirmed: () => _ = ClearComicCoverCacheAsync(),
            idleLabel: "Clear Comic Cover Cache",
            armedLabel: "Confirm clear?");
        ClearBookCoverCacheConfirm = new TwoStepConfirm(
            onConfirmed: () => _ = ClearBookCoverCacheAsync(),
            idleLabel: "Clear Book Cover Cache",
            armedLabel: "Confirm clear?");

        ClearRemovedFilesListConfirm = new TwoStepConfirm(
            onConfirmed: ClearRemovedFilesList,
            idleLabel: "Clear Removed-Files List",
            armedLabel: "Confirm clear?");
    }

    private static Issue SampleIssue() => new()
    {
        Number = "1",
        Volume = "1",
        Year = 2024,
        Title = "Sample Issue",
        Publisher = "Sample Publisher",
        Writer = "Sample Writer",
        Penciller = "Sample Penciller",
    };

    public ObservableCollection<ThemeSummary> Themes { get; }

    public ObservableCollection<string> FontFamilies { get; }

    public string DefaultPageFitModeText
    {
        get => DefaultPageFitMode.ToString();
        set { if (Enum.TryParse<ImageFitMode>(value, out var parsed)) DefaultPageFitMode = parsed; }
    }

    public string[] FitModeNames { get; } = Enum.GetNames<ImageFitMode>();

    public string DefaultPageLayoutModeText
    {
        get => DefaultPageLayoutMode.ToString();
        set { if (Enum.TryParse<PageLayoutMode>(value, out var parsed)) DefaultPageLayoutMode = parsed; }
    }

    public string[] PageLayoutModeNames { get; } = Enum.GetNames<PageLayoutMode>();

    public string PageTransitionStyleText
    {
        get => PageTransitionStyle.ToString();
        set { if (Enum.TryParse<PageTransitionStyle>(value, out var parsed)) PageTransitionStyle = parsed; }
    }

    public string[] PageTransitionStyleNames { get; } = Enum.GetNames<PageTransitionStyle>();

    public string ReaderPageFrameStyleText
    {
        get => ReaderPageFrameStyle.ToString();
        set { if (Enum.TryParse<ReaderPageFrameStyle>(value, out var parsed)) ReaderPageFrameStyle = parsed; }
    }

    public string[] ReaderPageFrameStyleNames { get; } = Enum.GetNames<ReaderPageFrameStyle>();

    public string ImageBackgroundModeText
    {
        get => ImageBackgroundMode.ToString();
        set { if (Enum.TryParse<ImageBackgroundMode>(value, out var parsed)) ImageBackgroundMode = parsed; }
    }

    public string[] BackgroundModeNames { get; } = Enum.GetNames<ImageBackgroundMode>();

    public string RenderingBackendText
    {
        get => RenderingBackend.ToString();
        set { if (Enum.TryParse<RenderBackend>(value, out var parsed)) RenderingBackend = parsed; }
    }

    public string[] RenderBackendNames { get; } = Enum.GetNames<RenderBackend>();

    public string[] BackgroundColorPresetNames => BackgroundColorPresets;

    public string CurrentVersion => ReleaseVersion.DisplayString;

    public string? BuildLabel => ReleaseVersion.BuildMetadata;

    [ObservableProperty]
    private string? _updateCheckResultText;

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        UpdateCheckResultText = "Checking...";
        try
        {
            var info = await _updateService.CheckForUpdatesAsync();
            if (info.Status == UpdateStatus.UpdateAvailable
                && info.Updates is { Count: > 0 } updates
                && updates[0] is { Version: { } version } update)
            {
                UpdateCheckResultText = $"Update available: v{version}";
                RaiseUpdateAvailableAlert(version.ToString());
            }
            else
            {
                UpdateCheckResultText = "You're up to date.";
            }
        }
        catch (Exception ex)
        {
            UpdateCheckResultText = $"Check failed: {ex.Message}";
        }
    }

    internal static void RaiseUpdateAvailableAlert(IActivityService activity, string version)
    {
        activity.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Info,
            Title = $"Update available: v{version}",
            Detail = "A new version of Paperbunkr is available.",
            ActionLabel = "View release",
            ActionLink = new Paperbunkr.App.Models.ActivityLink(ActivityLinkKind.ExternalUrl, ProjectLinks.Releases),
            DedupeKey = "update-available",
        });
    }

    private void RaiseUpdateAvailableAlert(string version) => RaiseUpdateAvailableAlert(_activity, version);

    public ObservableCollection<VirtualTagSummary> VirtualTags { get; }

    public ObservableCollection<WatchedFolderSummary> WatchedFolders { get; }

    public ObservableCollection<BookFolderSummary> BookFolders { get; }

    public NeedsReviewViewModel NeedsReview { get; }

    public PluginScreenViewModel Plugin { get; }

    [RelayCommand]
    private void OpenMigration() => _openMigration();

    [RelayCommand]
    private void OpenDesignShowcase() => _openDesignShowcase();

#if DEBUG
    public bool IsDebugBuild => true;
#else
    public bool IsDebugBuild => false;
#endif

    [ObservableProperty]
    private PreferencesSection _activeSection = PreferencesSection.General;

    public bool IsGeneralSection => ActiveSection == PreferencesSection.General;
    public bool IsAppearanceSection => ActiveSection == PreferencesSection.Appearance;
    public bool IsLibrarySection => ActiveSection == PreferencesSection.Library;
    public bool IsAutomationSection => ActiveSection == PreferencesSection.Automation;
    public bool IsReaderSection => ActiveSection == PreferencesSection.Reader;
    public bool IsKeyboardShortcutsSection => ActiveSection == PreferencesSection.KeyboardShortcuts;
    public bool IsConnectionsSection => ActiveSection == PreferencesSection.Connections;

    public bool IsAcquisitionSection => ActiveSection == PreferencesSection.Acquisition;

    public bool IsOrganizeScrapeSection => ActiveSection == PreferencesSection.OrganizeScrape;

    public bool IsSharingSection => ActiveSection == PreferencesSection.Sharing;

    [ObservableProperty]
    private SharingSettingsViewModel? _sharing;

    public OrganizeScrapeSettingsViewModel OrganizeScrape { get; }

    public AcquisitionSettingsViewModel Acquisition { get; }

    public GcdDataSettingsViewModel GcdData { get; }

    public MetronSyncSettingsViewModel MetronSync { get; }

    public VerseDbSyncSettingsViewModel VerseDbSync { get; }
    public bool IsPluginsSection => ActiveSection == PreferencesSection.Plugins;
    public bool IsAdvancedSection => ActiveSection == PreferencesSection.Advanced;
    public bool IsAboutSection => ActiveSection == PreferencesSection.About;

    public static IReadOnlyList<PreferencesSection> Sections => PreferencesSectionMeta.Order;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    public ObservableCollection<PreferenceSearchResultViewModel> SearchResults { get; } = new();

    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchQuery);

    public bool NoSearchResults => IsSearching && SearchResults.Count == 0;

    public event Action<string>? ScrollToAnchorRequested;

    public void RequestScrollToAnchor(string anchorKey)
    {
        RevealSubTab(anchorKey);
        ScrollToAnchorRequested?.Invoke(anchorKey);
    }

    public event Action? WhatsNewRequested;

    [RelayCommand]
    private void OpenWhatsNew() => WhatsNewRequested?.Invoke();

    partial void OnSearchQueryChanged(string value)
    {
        OnPropertyChanged(nameof(IsSearching));

        SearchResults.Clear();
        string q = value?.Trim() ?? string.Empty;
        if (q.Length > 0)
        {
            foreach (var entry in PreferenceIndex.Entries)
            {
                if (MatchesSearch(entry, q))
                {
                    SearchResults.Add(new PreferenceSearchResultViewModel(entry));
                }
            }
        }

        OnPropertyChanged(nameof(NoSearchResults));
    }

    private static bool MatchesSearch(PreferenceIndexEntry entry, string query)
    {
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;
        if (PreferencesSectionMeta.Label(entry.Section).Contains(query, ci)
            || entry.GroupTitle.Contains(query, ci)
            || entry.Title.Contains(query, ci))
        {
            return true;
        }

        foreach (string keyword in entry.Keywords)
        {
            if (keyword.Contains(query, ci))
            {
                return true;
            }
        }

        return false;
    }

    [RelayCommand]
    private void OpenSearchResult(PreferenceSearchResultViewModel? result)
    {
        if (result is null)
        {
            return;
        }

        ActiveSection = result.Section;
        SearchQuery = string.Empty;
        RevealLibraryHealthAnchor(result.AnchorKey);
        RevealSubTab(result.AnchorKey);
        ScrollToAnchorRequested?.Invoke(result.AnchorKey);
    }

    [RelayCommand]
    private void ClearSearch() => SearchQuery = string.Empty;

    [ObservableProperty]
    private string? _selectedFontFamily;

    private string _motionPreferenceText = MotionPreferenceMode.System.ToString();

    public string MotionPreferenceText
    {
        get => _motionPreferenceText;
        set
        {
            if (SetProperty(ref _motionPreferenceText, value) && Enum.TryParse(value, true, out MotionPreferenceMode mode))
            {
                if (!_suppressMotionApply)
                {
                    _themeService.ApplyMotionPreference(mode);
                    OnPropertyChanged(nameof(ReducedMotion));
                    OnPropertyChanged(nameof(MotionPreferenceDescription));
                }
            }
        }
    }

    public string[] MotionPreferenceModeNames { get; } = Enum.GetNames<MotionPreferenceMode>();

    public bool ReducedMotion => _themeService.GetReducedMotion();

    public string MotionPreferenceDescription => MotionPreferenceText switch
    {
        nameof(MotionPreferenceMode.System) when !_themeService.IsSystemMotionPreferenceAvailable =>
            "Follow Windows' \"Show animations\" setting. It could not be read here, so motion stays Full.",
        nameof(MotionPreferenceMode.System) => "Follow Windows' \"Show animations\" setting: on is Full, off is Reduced.",
        nameof(MotionPreferenceMode.Reduced) => "Short fades only: nothing slides, scales or flies, and continuous effects stop.",
        nameof(MotionPreferenceMode.Off) => "No animation at all. Every change applies immediately.",
        _ => "The full motion style, subject to the effect quality and battery settings.",
    };

    [ObservableProperty]
    private bool _openLastPage;

    [ObservableProperty]
    private bool _autoNavigateComics;

    [ObservableProperty]
    private bool _reverseRtlNavigation;

    [ObservableProperty]
    private bool _restoreSessionOnStartup;

    [ObservableProperty]
    private bool _promptReviewOnFinish;

    [ObservableProperty]
    private bool _trackerAutoOpenLinkPanel = true;

    [ObservableProperty]
    private bool _askBeforeClassifying;

    [ObservableProperty]
    private bool _refreshProviderDataOnComplete = true;

    [ObservableProperty]
    private bool _trackerUpdateAfterReading = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrackerUpdateOnMarkReadText))]
    private TrackerAutoUpdateMode _trackerUpdateOnMarkRead = TrackerAutoUpdateMode.Always;

    public string TrackerUpdateOnMarkReadText
    {
        get => TrackerUpdateOnMarkRead.ToString();
        set { if (Enum.TryParse<TrackerAutoUpdateMode>(value, out var parsed)) TrackerUpdateOnMarkRead = parsed; }
    }

    public string[] TrackerUpdateModeNames { get; } = Enum.GetNames<TrackerAutoUpdateMode>();

    [ObservableProperty]
    private bool _trackerAutoSyncFromTrackers;

    [ObservableProperty]
    private bool _trackerUseSourceMetadata = true;

    [ObservableProperty]
    private bool _enableDragDropImport;

    [ObservableProperty]
    private bool _navRailHoverExpandEnabled;

    [ObservableProperty]
    private bool _checkForUpdatesOnStartup;

    [ObservableProperty]
    private bool _minimizeToTray;

    [ObservableProperty]
    private bool _showTaskbarBadge = true;

    [ObservableProperty]
    private bool _confirmBeforeClose;

    [ObservableProperty]
    private bool _highQualityPageDisplay;

    [ObservableProperty]
    private bool _readerAutoHideChrome;

    [ObservableProperty]
    private bool _readerAmbientMotion;

    [ObservableProperty]
    private bool _readerBookLook = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReaderChromeHoverModeText))]
    private ReaderChromeHoverMode _readerChromeHoverMode = ReaderChromeHoverMode.PerCluster;

    public string ReaderChromeHoverModeText
    {
        get => ReaderChromeHoverMode.ToString();
        set { if (Enum.TryParse<ReaderChromeHoverMode>(value, out var parsed)) ReaderChromeHoverMode = parsed; }
    }

    public string[] ReaderChromeHoverModeNames { get; } = Enum.GetNames<ReaderChromeHoverMode>();

    [ObservableProperty]
    private bool _resetZoomOnPageChange;

    [ObservableProperty]
    private bool _skipDeletedPages = true;

    [ObservableProperty]
    private bool _skipAdvertisementPages;

    [ObservableProperty]
    private bool _preOpenNextIssue = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PagedTapZoneLayoutText))]
    private TapZoneLayout _pagedTapZoneLayout = TapZoneLayout.Default;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PagedTapZoneInvertText))]
    private TapZoneInvert _pagedTapZoneInvert = TapZoneInvert.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContinuousTapZoneLayoutText))]
    private TapZoneLayout _continuousTapZoneLayout = TapZoneLayout.Disabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContinuousTapZoneInvertText))]
    private TapZoneInvert _continuousTapZoneInvert = TapZoneInvert.None;

    [ObservableProperty]
    private bool _tapZonesForMouse = true;

    [ObservableProperty]
    private bool _extraMouseButtonsTurnPages = true;

    [ObservableProperty]
    private bool _gamepadEnabled = true;

    public string PagedTapZoneLayoutText
    {
        get => PagedTapZoneLayout.ToString();
        set { if (Enum.TryParse<TapZoneLayout>(value, out var parsed)) PagedTapZoneLayout = parsed; }
    }

    public string PagedTapZoneInvertText
    {
        get => PagedTapZoneInvert.ToString();
        set { if (Enum.TryParse<TapZoneInvert>(value, out var parsed)) PagedTapZoneInvert = parsed; }
    }

    public string ContinuousTapZoneLayoutText
    {
        get => ContinuousTapZoneLayout.ToString();
        set { if (Enum.TryParse<TapZoneLayout>(value, out var parsed)) ContinuousTapZoneLayout = parsed; }
    }

    public string ContinuousTapZoneInvertText
    {
        get => ContinuousTapZoneInvert.ToString();
        set { if (Enum.TryParse<TapZoneInvert>(value, out var parsed)) ContinuousTapZoneInvert = parsed; }
    }

    public string[] TapZoneLayoutNames { get; } = Enum.GetNames<TapZoneLayout>();

    public string[] TapZoneInvertNames { get; } = Enum.GetNames<TapZoneInvert>();

    [ObservableProperty]
    private double _mouseWheelSpeed = 2.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultPageFitModeText))]
    private ImageFitMode _defaultPageFitMode = ImageFitMode.FitWidth;

    [ObservableProperty]
    private bool _defaultAutoRotate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultPageLayoutModeText))]
    private PageLayoutMode _defaultPageLayoutMode = PageLayoutMode.Single;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTransitionStyleText))]
    private PageTransitionStyle _pageTransitionStyle = PageTransitionStyle.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReaderPageFrameStyleText))]
    private ReaderPageFrameStyle _readerPageFrameStyle = ReaderPageFrameStyle.None;

    [ObservableProperty]
    private int _pageTransitionDurationMs = 250;

    [ObservableProperty]
    private int _bookPageWordsMin = 250;

    [ObservableProperty]
    private int _bookPageWordsMax = 300;

    [ObservableProperty]
    private double _defaultBrightness;

    [ObservableProperty]
    private double _defaultContrast;

    [ObservableProperty]
    private double _defaultSaturation;

    [ObservableProperty]
    private double _defaultGamma;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageBackgroundModeText))]
    private ImageBackgroundMode _imageBackgroundMode = ImageBackgroundMode.Color;

    [ObservableProperty]
    private string _backgroundColor = "WhiteSmoke";

    [ObservableProperty]
    private string? _backgroundTexture;

    public IReadOnlyList<ReaderTextureChoice> TextureChoices { get; }

    partial void OnBackgroundTextureChanged(string? value) => RefreshTextureChoices(value);

    private void RefreshTextureChoices(string? id)
    {
        string active = ReaderBackgroundTextures.Resolve(id).Id;
        foreach (var choice in TextureChoices)
        {
            choice.IsActive = choice.Id == active;
        }
    }

    [RelayCommand]
    private void SetBackgroundTexture(string id)
    {
        if (BackgroundTexture == id)
        {
            return;
        }

        BackgroundTexture = id;
        PersistBehaviorSetting(s => s.BackgroundTexture = id);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    [ObservableProperty]
    private bool _pageMarginEnabled;

    [ObservableProperty]
    private double _pageMarginPercentWidth = 0.05;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RenderingBackendText))]
    private RenderBackend _renderingBackend = RenderBackend.Auto;

    [ObservableProperty]
    private bool _preferNativeOpenGl;

    public static readonly string[] BackgroundColorPresets = ["White", "WhiteSmoke", "Beige", "Wheat", "LightGray", "Gray", "DarkSlateGray", "Black"];

    public ShortcutsEditorViewModel Shortcuts { get; }

    [ObservableProperty]
    private string? _installSkinError;

    public bool HasInstallSkinError => !string.IsNullOrEmpty(InstallSkinError);

    partial void OnInstallSkinErrorChanged(string? value) => OnPropertyChanged(nameof(HasInstallSkinError));

    partial void OnActiveSectionChanged(PreferencesSection value)
    {
        OnPropertyChanged(nameof(IsGeneralSection));
        OnPropertyChanged(nameof(IsAppearanceSection));
        OnPropertyChanged(nameof(IsLibrarySection));
        OnPropertyChanged(nameof(IsAutomationSection));
        OnPropertyChanged(nameof(IsReaderSection));
        OnPropertyChanged(nameof(IsKeyboardShortcutsSection));
        OnPropertyChanged(nameof(IsConnectionsSection));
        if (value == PreferencesSection.Connections)
        {
            GcdData?.Refresh();
            MetronSync?.Refresh();
            VerseDbSync?.Refresh();
            if (Acquisition is not null)
            {
                _ = CheckLocalServicesAsync();
            }
        }

        OnPropertyChanged(nameof(IsAcquisitionSection));
        OnPropertyChanged(nameof(IsOrganizeScrapeSection));
        OnPropertyChanged(nameof(IsSharingSection));
        OnPropertyChanged(nameof(IsPluginsSection));
        OnPropertyChanged(nameof(IsAdvancedSection));
        OnPropertyChanged(nameof(IsAboutSection));
    }

    [RelayCommand]
    private void GoGeneral() => ActiveSection = PreferencesSection.General;

    [RelayCommand]
    private void GoAppearance() => ActiveSection = PreferencesSection.Appearance;

    [RelayCommand]
    private void GoLibrary() => ActiveSection = PreferencesSection.Library;

    [RelayCommand]
    private void GoAutomation() => ActiveSection = PreferencesSection.Automation;

    [RelayCommand]
    private void GoOrganizeScrape()
    {
        OrganizeScrape.Load();
        ActiveSection = PreferencesSection.OrganizeScrape;
    }

    [RelayCommand]
    private void GoSharing()
    {
        Sharing?.Load();
        if (Sharing is { IsHostRunning: true })
        {
            _ = Sharing.RefreshNetworkWarningAsync();
        }
        ActiveSection = PreferencesSection.Sharing;
    }

    [RelayCommand]
    private void GoAcquisition()
    {
        Acquisition.Load();
        ActiveSection = PreferencesSection.Acquisition;
    }

    [RelayCommand]
    private void GoLibraryHealth() => OpenLibraryHealth();

    [RelayCommand]
    private void GoReader() => ActiveSection = PreferencesSection.Reader;

    [RelayCommand]
    private void GoKeyboardShortcuts() => ActiveSection = PreferencesSection.KeyboardShortcuts;

    [RelayCommand]
    private void GoConnections() => ActiveSection = PreferencesSection.Connections;

    [RelayCommand]
    private void GoPlugins() => ActiveSection = PreferencesSection.Plugins;

    [RelayCommand]
    private void GoAdvanced() => ActiveSection = PreferencesSection.Advanced;

    [RelayCommand]
    private void GoAbout() => ActiveSection = PreferencesSection.About;

    public void EnsureLoaded()
    {
        if (_isLoaded)
        {
            return;
        }

        _isLoaded = true;
        Reload();
    }

    private void Reload()
    {
        RefreshChangelog();
        RefreshThemes();

        FontFamilies.Clear();
        foreach (string family in _themeService.GetInstalledFontFamilies())
        {
            FontFamilies.Add(family);
        }

        _suppressFontApply = true;
        SelectedFontFamily = _themeService.GetSelectedFontFamily() ?? "System Default";
        _suppressFontApply = false;

        _suppressMotionApply = true;
        MotionPreferenceText = _themeService.GetMotionPreference().ToString();
        _suppressMotionApply = false;

        _suppressThemeOptionsApply = true;
        TrueBlackDark = _themeService.GetTrueBlackDark();
        MatrixRainEnabled = _themeService.GetMatrixRainEnabled();
        ThemeAutoModeText = ThemeAutoModeToText(_themeService.GetThemeAutoMode());
        var (darkHour, lightHour) = _themeService.GetThemeScheduleHours();
        ThemeScheduledDarkHour = darkHour;
        ThemeScheduledLightHour = lightHour;
        TrueBlackAutoHourText = _themeService.GetTrueBlackAutoHour()?.ToString() ?? string.Empty;
        AccentOverrideHexText = _themeService.GetAccentOverrideHex() ?? string.Empty;
        GlowTierText = GlowTierToText(_themeService.GetGlowTier());
        _personalize?.Refresh();
        DensityText = DensityPresets.NameOf(_themeService.GetDensityPreset());
        _suppressThemeOptionsApply = false;

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        _suppressBehaviorApply = true;
        BindingSpine = settings.BindingSpine;
        ProgressRing = settings.ProgressRing;
        FadeInThumbnails = settings.FadeInThumbnails;
        ShowToolTips = settings.ShowToolTips;
        SmoothScrolling = settings.SmoothScrolling;
        ReadingListMosaic = settings.ReadingListMosaic;
        ShowCollectionProgress = settings.ShowCollectionProgress;
        CollectionDotShapeText = CollectionDotShapeOptions[(int)settings.CollectionDotShape == 1 ? 1 : 0];
        SplashAmbientMotion = settings.SplashAmbientMotion;
        ShowSelectionCheckbox = settings.ShowSelectionCheckbox;
        HeroBackdrop = settings.HeroBackdrop;
        SeriesAccentColor = settings.SeriesAccentColor;
        HomePrefs.Load();
        OpenLastPage = settings.OpenLastPage;
        AutoNavigateComics = settings.AutoNavigateComics;
        ReverseRtlNavigation = settings.ReverseRtlNavigation;
        RestoreSessionOnStartup = settings.RestoreSessionOnStartup;
        PromptReviewOnFinish = settings.PromptReviewOnFinish;
        TrackerAutoOpenLinkPanel = settings.TrackerAutoOpenLinkPanel;
        AskBeforeClassifying = settings.AskBeforeClassifying;
        RefreshProviderDataOnComplete = settings.RefreshProviderDataOnComplete;
        TrackerUpdateAfterReading = settings.TrackerUpdateAfterReading;
        TrackerUpdateOnMarkRead = settings.TrackerUpdateOnMarkRead;
        TrackerAutoSyncFromTrackers = settings.TrackerAutoSyncFromTrackers;
        TrackerUseSourceMetadata = settings.TrackerUseSourceMetadata;
        EnableDragDropImport = settings.EnableDragDropImport;
        NavRailHoverExpandEnabled = settings.NavRailHoverExpandEnabled;
        CheckForUpdatesOnStartup = settings.CheckForUpdatesOnStartup;
        MinimizeToTray = settings.MinimizeToTray;
        ShowTaskbarBadge = settings.ShowTaskbarBadge;
        ConfirmBeforeClose = settings.ConfirmBeforeClose;
        HighQualityPageDisplay = settings.HighQualityPageDisplay;
        ReaderAutoHideChrome = settings.ReaderAutoHideChrome;
        ReaderAmbientMotion = settings.ReaderAmbientMotion;
        ReaderBookLook = settings.ReaderBookLook;
        ReaderChromeHoverMode = settings.ReaderChromeHoverMode;
        ResetZoomOnPageChange = settings.ResetZoomOnPageChange;
        SkipDeletedPages = settings.SkipDeletedPages;
        SkipAdvertisementPages = settings.SkipAdvertisementPages;
        PreOpenNextIssue = settings.PreOpenNextIssue;
        PagedTapZoneLayout = settings.PagedTapZoneLayout;
        PagedTapZoneInvert = settings.PagedTapZoneInvert;
        ContinuousTapZoneLayout = settings.ContinuousTapZoneLayout;
        ContinuousTapZoneInvert = settings.ContinuousTapZoneInvert;
        TapZonesForMouse = settings.TapZonesForMouse;
        ExtraMouseButtonsTurnPages = settings.ExtraMouseButtonsTurnPages;
        GamepadEnabled = settings.GamepadEnabled;
        MouseWheelSpeed = settings.MouseWheelSpeed;
        DefaultPageFitMode = settings.DefaultPageFitMode;
        DefaultAutoRotate = settings.DefaultAutoRotate;
        DefaultPageLayoutMode = settings.DefaultPageLayoutMode;
        PageTransitionStyle = settings.PageTransitionStyle;
        ReaderPageFrameStyle = settings.ReaderPageFrameStyle;
        PageTransitionDurationMs = settings.PageTransitionDurationMs;
        BookPageWordsMin = settings.BookPageWordsMin;
        BookPageWordsMax = settings.BookPageWordsMax;
        DefaultBrightness = settings.DefaultBrightness;
        DefaultContrast = settings.DefaultContrast;
        DefaultSaturation = settings.DefaultSaturation;
        DefaultGamma = settings.DefaultGamma;
        ImageBackgroundMode = settings.ImageBackgroundMode;
        BackgroundColor = settings.BackgroundColor;
        BackgroundTexture = settings.BackgroundTexture;
        PageMarginEnabled = settings.PageMarginEnabled;
        PageMarginPercentWidth = settings.PageMarginPercentWidth;
        RenderingBackend = settings.RenderingBackend;
        PreferNativeOpenGl = settings.PreferNativeOpenGl;
        WriteMetadataToFiles = settings.WriteMetadataToFiles;
        WriteMetadataAutomatically = settings.WriteMetadataAutomatically;
        WriteNativeSidecar = settings.WriteNativeSidecar;
        WriteMetronInfo = settings.WriteMetronInfo;
        AutoRemoveMissingOnScan = settings.AutoRemoveMissingOnScan;
        FindRelatedSeriesAutomatically = settings.FindRelatedSeriesAutomatically;
        DontReimportRemovedFiles = settings.DontReimportRemovedFiles;
        ExportedListsContainFilenames = settings.ExportedListsContainFilenames;
        LibraryHealthConfirmedMissingThreshold = settings.LibraryHealthConfirmedMissingThreshold;
        LoadComfortSettings(settings);
        LoadImageQualitySettings(settings);
        LoadLibraryHealthTab(settings);
        _suppressBehaviorApply = false;
        RefreshReaderProfiles();

        var firstIssue = context.Issues.Include(i => i.Series).OrderBy(i => i.Id).FirstOrDefault();
        if (firstIssue is not null)
        {
            _previewIssue = firstIssue;
            _previewSeries = firstIssue.Series;
        }

        RefreshVirtualTags();
        RefreshWatchedFolders();
        RefreshBookFolders();
        RefreshFileAssociations();

        _suppressBackupSettingsApply = true;
        BackupLocation = _backupService.GetBackupLocation();
        BackupsToKeep = _backupService.GetBackupsToKeep();
        AutoBackupEnabled = _backupService.GetAutoBackupEnabled();
        AutoBackupMinIntervalHours = _backupService.GetAutoBackupMinIntervalHours();
        _suppressBackupSettingsApply = false;
        RefreshBackups();

        Shortcuts.Refresh();
        RefreshSourceCredentials(context);
        RefreshTrackerConnectionState(context);
        LoadStoredChecks();
        RefreshLibraryHealth(context);
    }

    private void RefreshThemes()
    {
        Themes.Clear();
        foreach (var theme in _themeService.GetAvailableThemes())
        {
            Themes.Add(theme);
        }
        OnPropertyChanged(nameof(IsActiveThemeDarkMode));
        OnPropertyChanged(nameof(IsActiveThemeMatrix));
        RefreshThemeGallery();
    }

    public bool IsActiveThemeMatrix => ThemeService.IsMatrixRainTheme(Themes.FirstOrDefault(t => t.IsActive)?.Key);

    public bool IsActiveThemeDarkMode => Themes.FirstOrDefault(t => t.IsActive)?.Mode == "Dark";

    [RelayCommand]
    private void SelectTheme(ThemeSummary theme)
    {
        _themeService.ApplyTheme(theme.Key);

        var fresh = _themeService.GetAvailableThemes();
        if (fresh.Count != Themes.Count || !fresh.Select(f => f.Key).SequenceEqual(Themes.Select(t => t.Key), StringComparer.OrdinalIgnoreCase))
        {
            RefreshThemes();
            return;
        }

        for (int i = 0; i < fresh.Count; i++)
        {
            Themes[i].IsActive = fresh[i].IsActive;
        }

        OnPropertyChanged(nameof(IsActiveThemeDarkMode));
        OnPropertyChanged(nameof(IsActiveThemeMatrix));
        RefreshThemeGallery();
    }

    partial void OnSelectedFontFamilyChanged(string? value)
    {
        if (_suppressFontApply || value is null)
        {
            return;
        }

        _themeService.ApplyFont(value);
    }

    [ObservableProperty]
    private bool _bindingSpine = true;

    partial void OnBindingSpineChanged(bool value)
    {
        CosmeticThumbnailSettings.BindingSpine = value;
        PersistBehaviorSetting(s => s.BindingSpine = value);
    }

    [ObservableProperty]
    private bool _progressRing = true;

    partial void OnProgressRingChanged(bool value)
    {
        CosmeticThumbnailSettings.ProgressRing = value;
        PersistBehaviorSetting(s => s.ProgressRing = value);
    }

    [ObservableProperty]
    private bool _fadeInThumbnails = true;

    partial void OnFadeInThumbnailsChanged(bool value)
    {
        CosmeticThumbnailSettings.FadeInThumbnails = value;
        PersistBehaviorSetting(s => s.FadeInThumbnails = value);
    }

    [ObservableProperty]
    private bool _showToolTips;

    partial void OnShowToolTipsChanged(bool value)
    {
        CosmeticThumbnailSettings.ShowToolTips = value;
        PersistBehaviorSetting(s => s.ShowToolTips = value);
    }

    [ObservableProperty]
    private bool _smoothScrolling = true;

    partial void OnSmoothScrollingChanged(bool value)
    {
        SmoothScrollSettings.Enabled = value;
        PersistBehaviorSetting(s => s.SmoothScrolling = value);
    }

    public Home.HomePreferencesViewModel HomePrefs => _homePrefs ??= new Home.HomePreferencesViewModel(_contextFactory);

    private Home.HomePreferencesViewModel? _homePrefs;

    [ObservableProperty]
    private bool _heroBackdrop = true;

    partial void OnHeroBackdropChanged(bool value)
    {
        CosmeticThumbnailSettings.HeroBackdrop = value;
        PersistBehaviorSetting(s => s.HeroBackdrop = value);
    }

    [ObservableProperty]
    private bool _seriesAccentColor;

    partial void OnSeriesAccentColorChanged(bool value)
    {
        CosmeticThumbnailSettings.SeriesAccentColor = value;
        PersistBehaviorSetting(s => s.SeriesAccentColor = value);
    }

    [ObservableProperty]
    private bool _showSelectionCheckbox;

    partial void OnShowSelectionCheckboxChanged(bool value)
    {
        CosmeticThumbnailSettings.ShowSelectionCheckbox = value;
        PersistBehaviorSetting(s => s.ShowSelectionCheckbox = value);
    }

    [ObservableProperty]
    private bool _readingListMosaic = true;

    partial void OnReadingListMosaicChanged(bool value) => PersistBehaviorSetting(s => s.ReadingListMosaic = value);

    [ObservableProperty]
    private bool _showCollectionProgress;

    partial void OnShowCollectionProgressChanged(bool value) => PersistBehaviorSetting(s => s.ShowCollectionProgress = value);

    private static readonly string[] CollectionDotShapeOptions = { "Circle", "Squircle" };

    public IReadOnlyList<string> CollectionDotShapeOptionsList => CollectionDotShapeOptions;

    [ObservableProperty]
    private string _collectionDotShapeText = CollectionDotShapeOptions[0];

    partial void OnCollectionDotShapeTextChanged(string value)
    {
        var shape = value == CollectionDotShapeOptions[1] ? CollectionDotShape.Squircle : CollectionDotShape.Circle;
        PersistBehaviorSetting(s => s.CollectionDotShape = shape);
    }

    [ObservableProperty]
    private bool _splashAmbientMotion = true;

    partial void OnSplashAmbientMotionChanged(bool value) => PersistBehaviorSetting(s => s.SplashAmbientMotion = value);

    public IReadOnlyList<string> DensityOptionsList => DensityPresets.Names;

    [ObservableProperty]
    private string _densityText = "Comfortable";

    partial void OnDensityTextChanged(string value)
    {
        RefreshAppearanceSamples();
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.ApplyDensity(DensityPresets.FromName(value));
    }

    private static readonly string[] GlowTierOptions = { "Off", "Subtle", "Normal", "Vivid" };

    public IReadOnlyList<string> GlowTierOptionsList => GlowTierOptions;

    [ObservableProperty]
    private string _glowTierText = "Normal";

    partial void OnGlowTierTextChanged(string value)
    {
        RefreshAppearanceSamples();
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.ApplyGlowTier(GlowTierFromText(value));
    }

    private static string GlowTierToText(int tier) => GlowTierOptions[ThemeService.NormalizeGlowTier(tier)];

    private static int GlowTierFromText(string? text)
    {
        int index = Array.IndexOf(GlowTierOptions, text);
        return index >= 0 ? index : ThemeService.GlowTierNormal;
    }

    [ObservableProperty]
    private bool _trueBlackDark;

    partial void OnTrueBlackDarkChanged(bool value)
    {
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.SetTrueBlackDark(value);
    }

    [ObservableProperty]
    private bool _matrixRainEnabled = true;

    partial void OnMatrixRainEnabledChanged(bool value)
    {
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.SetMatrixRainEnabled(value);
    }

    private static readonly string[] ThemeAutoModeOptions = { "Off", "Follow System", "Scheduled" };

    public IReadOnlyList<string> ThemeAutoModeOptionsList => ThemeAutoModeOptions;

    [ObservableProperty]
    private string _themeAutoModeText = "Off";

    partial void OnThemeAutoModeTextChanged(string value)
    {
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.SetThemeAutoMode(ThemeAutoModeFromText(value));
        OnPropertyChanged(nameof(IsThemeScheduledMode));
    }

    public bool IsThemeScheduledMode => ThemeAutoModeText == "Scheduled";

    private static string ThemeAutoModeToText(ThemeAutoMode mode) => mode switch
    {
        ThemeAutoMode.FollowSystem => "Follow System",
        ThemeAutoMode.Scheduled => "Scheduled",
        _ => "Off",
    };

    private static ThemeAutoMode ThemeAutoModeFromText(string text) => text switch
    {
        "Follow System" => ThemeAutoMode.FollowSystem,
        "Scheduled" => ThemeAutoMode.Scheduled,
        _ => ThemeAutoMode.Off,
    };

    [ObservableProperty]
    private int _themeScheduledDarkHour = 20;

    [ObservableProperty]
    private int _themeScheduledLightHour = 7;

    partial void OnThemeScheduledDarkHourChanged(int value) => ApplyThemeScheduleHoursIfNotSuppressed();

    partial void OnThemeScheduledLightHourChanged(int value) => ApplyThemeScheduleHoursIfNotSuppressed();

    private void ApplyThemeScheduleHoursIfNotSuppressed()
    {
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.SetThemeScheduleHours(ThemeScheduledDarkHour, ThemeScheduledLightHour);
    }

    [ObservableProperty]
    private string _trueBlackAutoHourText = string.Empty;

    partial void OnTrueBlackAutoHourTextChanged(string value)
    {
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        int? hour = int.TryParse(value, out int parsed) ? Math.Clamp(parsed, 0, 23) : null;
        _themeService.SetTrueBlackAutoHour(hour);
    }

    [ObservableProperty]
    private string _accentOverrideHexText = string.Empty;

    partial void OnAccentOverrideHexTextChanged(string value)
    {
        if (_suppressThemeOptionsApply)
        {
            return;
        }

        _themeService.SetAccentOverrideHex(value);
        _themeCustomization?.Refresh();
        _personalize?.Refresh();
    }

    partial void OnOpenLastPageChanged(bool value) => PersistBehaviorSetting(s => s.OpenLastPage = value);

    partial void OnAutoNavigateComicsChanged(bool value) => PersistBehaviorSetting(s => s.AutoNavigateComics = value);

    partial void OnReverseRtlNavigationChanged(bool value) => PersistBehaviorSetting(s => s.ReverseRtlNavigation = value);

    partial void OnRestoreSessionOnStartupChanged(bool value) => PersistBehaviorSetting(s => s.RestoreSessionOnStartup = value);

    partial void OnPromptReviewOnFinishChanged(bool value) => PersistBehaviorSetting(s => s.PromptReviewOnFinish = value);

    partial void OnTrackerAutoOpenLinkPanelChanged(bool value) => PersistBehaviorSetting(s => s.TrackerAutoOpenLinkPanel = value);

    partial void OnAskBeforeClassifyingChanged(bool value) => PersistBehaviorSetting(s => s.AskBeforeClassifying = value);

    partial void OnRefreshProviderDataOnCompleteChanged(bool value) => PersistBehaviorSetting(s => s.RefreshProviderDataOnComplete = value);

    partial void OnTrackerUpdateAfterReadingChanged(bool value) => PersistBehaviorSetting(s => s.TrackerUpdateAfterReading = value);

    partial void OnTrackerUpdateOnMarkReadChanged(TrackerAutoUpdateMode value) => PersistBehaviorSetting(s => s.TrackerUpdateOnMarkRead = value);

    partial void OnTrackerAutoSyncFromTrackersChanged(bool value) => PersistBehaviorSetting(s => s.TrackerAutoSyncFromTrackers = value);

    partial void OnTrackerUseSourceMetadataChanged(bool value) => PersistBehaviorSetting(s => s.TrackerUseSourceMetadata = value);

    partial void OnEnableDragDropImportChanged(bool value) => PersistBehaviorSetting(s => s.EnableDragDropImport = value);

    partial void OnNavRailHoverExpandEnabledChanged(bool value) => PersistBehaviorSetting(s => s.NavRailHoverExpandEnabled = value);

    partial void OnCheckForUpdatesOnStartupChanged(bool value) => PersistBehaviorSetting(s => s.CheckForUpdatesOnStartup = value);

    partial void OnShowTaskbarBadgeChanged(bool value) => PersistBehaviorSetting(s => s.ShowTaskbarBadge = value);

    [ObservableProperty]
    private bool _themedTitleBar = UiSettingsStore.Current.ThemedTitleBar;

    partial void OnThemedTitleBarChanged(bool value) => UiSettingsStore.Update(s => s with { ThemedTitleBar = value });

    [ObservableProperty]
    private string _tileSizeText = UiSettingsStore.Current.TileSize;

    public IReadOnlyList<string> TileSizeOptions => TileScale.Choices;

    partial void OnTileSizeTextChanged(string value)
    {
        if (TileScale.Choices.Contains(value))
        {
            UiSettingsStore.Update(s => s with { TileSize = value });
        }
    }

    [ObservableProperty]
    private bool _notifyWhenInTray = UiSettingsStore.Current.NotifyWhenInTray;

    partial void OnNotifyWhenInTrayChanged(bool value) => UiSettingsStore.Update(s => s with { NotifyWhenInTray = value });

    [ObservableProperty]
    private bool _holdToastsWhileReading = UiSettingsStore.Current.HoldToastsWhileReading;

    partial void OnHoldToastsWhileReadingChanged(bool value) => UiSettingsStore.Update(s => s with { HoldToastsWhileReading = value });

    [ObservableProperty]
    private bool _keepReadyInTray = UiSettingsStore.Current.KeepReadyInTray;

    partial void OnKeepReadyInTrayChanged(bool value) => UiSettingsStore.Update(s => s with { KeepReadyInTray = value });

    partial void OnMinimizeToTrayChanged(bool value) => PersistBehaviorSetting(s => s.MinimizeToTray = value);

    partial void OnConfirmBeforeCloseChanged(bool value) => PersistBehaviorSetting(s => s.ConfirmBeforeClose = value);

    partial void OnHighQualityPageDisplayChanged(bool value) => PersistBehaviorSetting(s => s.HighQualityPageDisplay = value);

    partial void OnReaderAutoHideChromeChanged(bool value) => PersistBehaviorSetting(s => s.ReaderAutoHideChrome = value);

    partial void OnReaderAmbientMotionChanged(bool value) => PersistBehaviorSetting(s => s.ReaderAmbientMotion = value);

    partial void OnReaderBookLookChanged(bool value) => PersistBehaviorSetting(s => s.ReaderBookLook = value);

    partial void OnReaderChromeHoverModeChanged(ReaderChromeHoverMode value) => PersistBehaviorSetting(s => s.ReaderChromeHoverMode = value);

    partial void OnResetZoomOnPageChangeChanged(bool value) => PersistBehaviorSetting(s => s.ResetZoomOnPageChange = value);

    partial void OnSkipDeletedPagesChanged(bool value) => PersistBehaviorSetting(s => s.SkipDeletedPages = value);

    partial void OnSkipAdvertisementPagesChanged(bool value) => PersistBehaviorSetting(s => s.SkipAdvertisementPages = value);

    partial void OnPreOpenNextIssueChanged(bool value) => PersistBehaviorSetting(s => s.PreOpenNextIssue = value);

    partial void OnPagedTapZoneLayoutChanged(TapZoneLayout value)
    {
        PersistBehaviorSetting(s => s.PagedTapZoneLayout = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnPagedTapZoneInvertChanged(TapZoneInvert value)
    {
        PersistBehaviorSetting(s => s.PagedTapZoneInvert = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnContinuousTapZoneLayoutChanged(TapZoneLayout value)
    {
        PersistBehaviorSetting(s => s.ContinuousTapZoneLayout = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnContinuousTapZoneInvertChanged(TapZoneInvert value)
    {
        PersistBehaviorSetting(s => s.ContinuousTapZoneInvert = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnTapZonesForMouseChanged(bool value)
    {
        PersistBehaviorSetting(s => s.TapZonesForMouse = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnExtraMouseButtonsTurnPagesChanged(bool value)
    {
        PersistBehaviorSetting(s => s.ExtraMouseButtonsTurnPages = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnGamepadEnabledChanged(bool value)
    {
        PersistBehaviorSetting(s => s.GamepadEnabled = value);
        _input.GamepadEnabled = value;
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnMouseWheelSpeedChanged(double value) => PersistBehaviorSetting(s => s.MouseWheelSpeed = value);

    partial void OnDefaultAutoRotateChanged(bool value) => PersistBehaviorSetting(s => s.DefaultAutoRotate = value);

    partial void OnDefaultPageLayoutModeChanged(PageLayoutMode value) => PersistBehaviorSetting(s => s.DefaultPageLayoutMode = value);

    partial void OnPageTransitionStyleChanged(PageTransitionStyle value)
    {
        PersistBehaviorSetting(s => s.PageTransitionStyle = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnReaderPageFrameStyleChanged(ReaderPageFrameStyle value)
    {
        PersistBehaviorSetting(s => s.ReaderPageFrameStyle = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnBookPageWordsMinChanged(int value)
    {
        int clamped = Math.Clamp(value, 100, 580);
        if (clamped != value)
        {
            BookPageWordsMin = clamped;
            return;
        }

        if (BookPageWordsMax < value + 20)
        {
            BookPageWordsMax = value + 20;
        }

        PersistBehaviorSetting(s => s.BookPageWordsMin = value);
    }

    partial void OnBookPageWordsMaxChanged(int value)
    {
        int clamped = Math.Clamp(value, 120, 600);
        if (clamped != value)
        {
            BookPageWordsMax = clamped;
            return;
        }

        if (BookPageWordsMin > value - 20)
        {
            BookPageWordsMin = value - 20;
        }

        PersistBehaviorSetting(s => s.BookPageWordsMax = value);
    }

    partial void OnPageTransitionDurationMsChanged(int value)
    {
        PersistBehaviorSetting(s => s.PageTransitionDurationMs = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnDefaultBrightnessChanged(double value) => PersistBehaviorSetting(s => s.DefaultBrightness = value);

    partial void OnDefaultContrastChanged(double value) => PersistBehaviorSetting(s => s.DefaultContrast = value);

    partial void OnDefaultSaturationChanged(double value) => PersistBehaviorSetting(s => s.DefaultSaturation = value);

    partial void OnDefaultGammaChanged(double value) => PersistBehaviorSetting(s => s.DefaultGamma = value);

    public event Action? ReaderDisplaySettingsChanged;

    partial void OnImageBackgroundModeChanged(ImageBackgroundMode value)
    {
        PersistBehaviorSetting(s => s.ImageBackgroundMode = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnBackgroundColorChanged(string value)
    {
        PersistBehaviorSetting(s => s.BackgroundColor = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnPageMarginEnabledChanged(bool value)
    {
        PersistBehaviorSetting(s => s.PageMarginEnabled = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnPageMarginPercentWidthChanged(double value)
    {
        PersistBehaviorSetting(s => s.PageMarginPercentWidth = value);
        ReaderDisplaySettingsChanged?.Invoke();
    }

    partial void OnDefaultPageFitModeChanged(ImageFitMode value) => PersistBehaviorSetting(s => s.DefaultPageFitMode = value);

    private void PersistBehaviorSetting(Action<AppSettings> apply)
    {
        if (_suppressBehaviorApply)
        {
            return;
        }

        using var context = _contextFactory();
        apply(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    partial void OnRenderingBackendChanged(RenderBackend value) => PersistRenderingSetting();

    partial void OnPreferNativeOpenGlChanged(bool value) => PersistRenderingSetting();

    [ObservableProperty]
    private bool _writeMetadataToFiles;

    [ObservableProperty]
    private bool _writeMetadataAutomatically;

    [ObservableProperty]
    private bool _writeNativeSidecar;

    [ObservableProperty]
    private bool _writeMetronInfo;

    [ObservableProperty]
    private string _writeAllMetadataStatus = string.Empty;

    partial void OnWriteMetadataToFilesChanged(bool value) => PersistBehaviorSetting(s => s.WriteMetadataToFiles = value);

    partial void OnWriteMetadataAutomaticallyChanged(bool value) => PersistBehaviorSetting(s => s.WriteMetadataAutomatically = value);

    partial void OnWriteNativeSidecarChanged(bool value) => PersistBehaviorSetting(s => s.WriteNativeSidecar = value);

    partial void OnWriteMetronInfoChanged(bool value) => PersistBehaviorSetting(s => s.WriteMetronInfo = value);

    [ObservableProperty]
    private bool _exportedListsContainFilenames;

    partial void OnExportedListsContainFilenamesChanged(bool value) => PersistBehaviorSetting(s => s.ExportedListsContainFilenames = value);

    [RelayCommand]
    private void WriteAllMetadataToFiles()
    {
        if (!WriteMetadataToFiles)
        {
            return;
        }

        int count;
        using (var context = _contextFactory())
        {
            var ids = context.Issues.Where(i => i.FilePath != null && !i.IsPlaceholder).Select(i => i.Id).ToList();
            count = ids.Count;
            foreach (int id in ids)
            {
                _enqueueMetadataWriteBack(id, true);
            }
        }

        WriteAllMetadataStatus = count == 0
            ? "No files to write."
            : $"Queued {count} file{(count == 1 ? "" : "s")} - you'll get a summary when it finishes.";
    }

    private void PersistRenderingSetting()
    {
        if (_suppressBehaviorApply)
        {
            return;
        }

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.RenderingBackend = RenderingBackend;
        settings.PreferNativeOpenGl = PreferNativeOpenGl;
        context.SaveChanges();

        GraphicsBootstrap.SyncCache(RenderingBackend, PreferNativeOpenGl);
    }

    [RelayCommand]
    private async Task BrowseForSkin()
    {
        string? path = await _filePicker.PickOpenFileAsync("Install Skin", "crpck", "Paperbunkr Skin");
        if (path is null)
        {
            return;
        }

        if (_themeService.TryInstallSkin(path, out string? error))
        {
            InstallSkinError = null;
            RefreshThemes();
        }
        else
        {
            InstallSkinError = error;
        }

        RefreshInstallNotes();
    }

    [RelayCommand]
    private void OpenSkinsFolder() => _themeService.OpenSkinsFolder();

    [ObservableProperty]
    private int? _selectedVirtualTagId;

    [ObservableProperty]
    private string _virtualTagName = string.Empty;

    [ObservableProperty]
    private string _virtualTagCaptionFormat = string.Empty;

    [ObservableProperty]
    private bool _virtualTagIsEnabled = true;

    [ObservableProperty]
    private string _virtualTagPreview = string.Empty;

    public bool HasSelectedVirtualTag => SelectedVirtualTagId is not null;

    public bool HasVirtualTags => VirtualTags.Count > 0;

    partial void OnSelectedVirtualTagIdChanged(int? value) => OnPropertyChanged(nameof(HasSelectedVirtualTag));

    private void RefreshVirtualTags()
    {
        using var context = _contextFactory();
        VirtualTags.Clear();
        foreach (var tag in context.VirtualTagDefinitions.OrderBy(v => v.SortOrder))
        {
            VirtualTags.Add(new VirtualTagSummary
            {
                Id = tag.Id,
                Name = tag.Name,
                IsEnabled = tag.IsEnabled,
                IsSelected = tag.Id == SelectedVirtualTagId,
            });
        }

        OnPropertyChanged(nameof(HasVirtualTags));
    }

    private void RefreshVirtualTagPreview() => VirtualTagPreview = VirtualTagTemplateEvaluator.Evaluate(VirtualTagCaptionFormat, _previewIssue, _previewSeries);

    [RelayCommand]
    private void SelectVirtualTag(VirtualTagSummary tag)
    {
        using var context = _contextFactory();
        var full = context.VirtualTagDefinitions.FirstOrDefault(v => v.Id == tag.Id);
        if (full is null)
        {
            return;
        }

        _suppressVirtualTagApply = true;
        SelectedVirtualTagId = full.Id;
        VirtualTagName = full.Name;
        VirtualTagCaptionFormat = full.CaptionFormat;
        VirtualTagIsEnabled = full.IsEnabled;
        _suppressVirtualTagApply = false;

        RefreshVirtualTagPreview();
        RefreshVirtualTags();
    }

    [RelayCommand]
    private void AddVirtualTag()
    {
        using (var context = _contextFactory())
        {
            int nextSort = context.VirtualTagDefinitions.Any() ? context.VirtualTagDefinitions.Max(v => v.SortOrder) + 1 : 0;
            var tag = new VirtualTagDefinition { Name = "New Tag", CaptionFormat = "{Series}", IsEnabled = true, SortOrder = nextSort };
            context.VirtualTagDefinitions.Add(tag);
            context.SaveChanges();
        }

        RefreshVirtualTags();
        SelectVirtualTag(VirtualTags.Last());
    }

    [RelayCommand]
    private void DeleteVirtualTag()
    {
        if (SelectedVirtualTagId is int id)
        {
            using var context = _contextFactory();
            var tag = context.VirtualTagDefinitions.FirstOrDefault(v => v.Id == id);
            if (tag is not null)
            {
                context.VirtualTagDefinitions.Remove(tag);
                context.SaveChanges();
            }
        }

        _suppressVirtualTagApply = true;
        SelectedVirtualTagId = null;
        VirtualTagName = string.Empty;
        VirtualTagCaptionFormat = string.Empty;
        VirtualTagIsEnabled = true;
        _suppressVirtualTagApply = false;

        RefreshVirtualTagPreview();
        RefreshVirtualTags();
    }

    partial void OnVirtualTagNameChanged(string value) => PersistVirtualTag(v => v.Name = value, refreshList: true);

    partial void OnVirtualTagCaptionFormatChanged(string value)
    {
        PersistVirtualTag(v => v.CaptionFormat = value, refreshList: false);
        RefreshVirtualTagPreview();
    }

    partial void OnVirtualTagIsEnabledChanged(bool value) => PersistVirtualTag(v => v.IsEnabled = value, refreshList: true);

    private void PersistVirtualTag(Action<VirtualTagDefinition> apply, bool refreshList)
    {
        if (_suppressVirtualTagApply || SelectedVirtualTagId is not int id)
        {
            return;
        }

        using var context = _contextFactory();
        var tag = context.VirtualTagDefinitions.FirstOrDefault(v => v.Id == id);
        if (tag is null)
        {
            return;
        }

        apply(tag);
        context.SaveChanges();

        if (refreshList)
        {
            RefreshVirtualTags();
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyComicFolderOperationRunning))]
    private bool _isScanning;

    public bool IsAnyComicFolderOperationRunning =>
        IsScanning || IsGeneratingCovers || IsSyncingMetadata || IsRepairingCovers || IsVerifyingCovers || IsClassifyingLibrary;

    public Task ScanComicFoldersFromToolbarAsync(Action afterScan) => ScanNowAsync(afterScan);

    [ObservableProperty]
    private ActivityJob? _currentComicFolderJob;

    [ObservableProperty]
    private bool _isComicFoldersMaintenanceTabActive;

    public bool HasWatchedFolders => WatchedFolders.Count > 0;

    [RelayCommand]
    private void ShowComicFoldersFoldersTab() => IsComicFoldersMaintenanceTabActive = false;

    [RelayCommand]
    private void ShowComicFoldersMaintenanceTab() => IsComicFoldersMaintenanceTabActive = true;

    [ObservableProperty]
    private bool _autoRemoveMissingOnScan;

    [ObservableProperty]
    private bool _dontReimportRemovedFiles;

    public TwoStepConfirm ClearRemovedFilesListConfirm { get; }

    partial void OnAutoRemoveMissingOnScanChanged(bool value) => PersistBehaviorSetting(s => s.AutoRemoveMissingOnScan = value);

    [ObservableProperty]
    private bool _findRelatedSeriesAutomatically = true;

    partial void OnFindRelatedSeriesAutomaticallyChanged(bool value) => PersistBehaviorSetting(s => s.FindRelatedSeriesAutomatically = value);

    partial void OnDontReimportRemovedFilesChanged(bool value) => PersistBehaviorSetting(s => s.DontReimportRemovedFiles = value);

    partial void OnLibraryHealthConfirmedMissingThresholdChanged(int value)
    {
        _libraryHealth.ConfirmedMissingThreshold = value;
        PersistBehaviorSetting(s => s.LibraryHealthConfirmedMissingThreshold = value);

        if (_suppressBehaviorApply)
        {
            return;
        }

        using var context = _contextFactory();
        RefreshLibraryHealth(context);
    }

    private void ClearRemovedFilesList()
    {
        using var context = _contextFactory();
        context.RemovedFilePaths.RemoveRange(context.RemovedFilePaths);
        context.SaveChanges();
    }

    private void RefreshWatchedFolders()
    {
        using var context = _contextFactory();
        WatchedFolders.Clear();
        foreach (var folder in context.WatchedFolders.OrderBy(w => w.Path))
        {
            WatchedFolders.Add(new WatchedFolderSummary { Id = folder.Id, Path = folder.Path, Watch = folder.Watch });
        }

        OnPropertyChanged(nameof(HasWatchedFolders));
    }

    [RelayCommand]
    private async Task AddFolder()
    {
        string? path = await _filePicker.PickFolderAsync("Add Comic Library Folder");
        if (path is null)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            if (!context.WatchedFolders.Any(w => w.Path == path))
            {
                context.WatchedFolders.Add(new WatchedFolder { Path = path });
                context.SaveChanges();
            }
        }

        RefreshWatchedFolders();
        _reloadFolderWatch();
    }

    [RelayCommand]
    private async Task RemoveFolder(WatchedFolderSummary folder)
    {
        List<int> scopedIssueIds;
        using (var context = _contextFactory())
        {
            scopedIssueIds = context.Issues
                .Where(i => i.FilePath != null && i.FilePath.StartsWith(folder.Path))
                .Select(i => i.Id)
                .ToList();
        }

        if (scopedIssueIds.Count > 0)
        {
            await _libraryHealth.VerifyAsync(scopedIssueIds, new Progress<(int Done, int Total)>());
        }

        using (var context = _contextFactory())
        {
            var entity = context.WatchedFolders.FirstOrDefault(w => w.Id == folder.Id);
            if (entity is not null)
            {
                context.WatchedFolders.Remove(entity);
                context.SaveChanges();
            }
        }

        RefreshWatchedFolders();
        _reloadFolderWatch();

        using var refreshContext = _contextFactory();
        RefreshLibraryHealth(refreshContext);
    }

    [RelayCommand]
    private void ToggleWatch(WatchedFolderSummary folder)
    {
        using (var context = _contextFactory())
        {
            var entity = context.WatchedFolders.FirstOrDefault(w => w.Id == folder.Id);
            if (entity is not null)
            {
                entity.Watch = folder.Watch;
                context.SaveChanges();
            }
        }

        _reloadFolderWatch();
    }

    [RelayCommand]
    private void OpenFolder(WatchedFolderSummary folder)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = folder.Path, UseShellExecute = true });
        }
        catch
        {
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyBookFolderOperationRunning))]
    private bool _isScanningBooks;

    public bool IsAnyBookFolderOperationRunning => IsScanningBooks || IsClearingBookCoverCache;

    public Task ScanBookFoldersFromToolbarAsync(Action afterScan) => ScanBooksNowAsync(afterScan);

    [ObservableProperty]
    private ActivityJob? _currentBookFolderJob;

    [ObservableProperty]
    private bool _isBookFoldersMaintenanceTabActive;

    public bool HasBookFolders => BookFolders.Count > 0;

    [RelayCommand]
    private void ShowBookFoldersFoldersTab() => IsBookFoldersMaintenanceTabActive = false;

    [RelayCommand]
    private void ShowBookFoldersMaintenanceTab() => IsBookFoldersMaintenanceTabActive = true;

    private void RefreshBookFolders()
    {
        using var context = _contextFactory();
        BookFolders.Clear();
        foreach (var folder in context.BookFolders.OrderBy(f => f.Path))
        {
            BookFolders.Add(new BookFolderSummary { Id = folder.Id, Path = folder.Path });
        }

        OnPropertyChanged(nameof(HasBookFolders));
    }

    [RelayCommand]
    private async Task AddBookFolder()
    {
        string? path = await _filePicker.PickFolderAsync("Add Book Folder");
        if (path is null)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            if (!context.BookFolders.Any(f => f.Path == path))
            {
                context.BookFolders.Add(new BookFolder { Path = path });
                context.SaveChanges();
            }
        }

        RefreshBookFolders();
    }

    [RelayCommand]
    private void RemoveBookFolder(BookFolderSummary folder)
    {
        using (var context = _contextFactory())
        {
            var entity = context.BookFolders.FirstOrDefault(f => f.Id == folder.Id);
            if (entity is not null)
            {
                context.BookFolders.Remove(entity);
                context.SaveChanges();
            }
        }

        RefreshBookFolders();
    }

    [RelayCommand]
    private void OpenBookFolder(BookFolderSummary folder)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = folder.Path, UseShellExecute = true });
        }
        catch
        {
        }
    }

    [RelayCommand]
    private Task ScanBooksNow() => ScanBooksNowAsync();

    private async Task ScanBooksNowAsync(Action? afterScan = null)
    {
        if (IsScanningBooks)
        {
            return;
        }

        IsScanningBooks = true;
        using var job = _activity.StartJob(ActivityJobKind.BookScan, "Scanning book folders", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentBookFolderJob = job.Job;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var scanProgress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} files"));
            var result = await new BookFolderScanService().ScanAllAsync(scanProgress, job.CancellationToken);

            if (result.BooksAdded > 0)
            {
                var coverProgress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"Covers {p.Done} / {p.Total}"));
                await new BookCoverThumbnailService(_contextFactory).GenerateAllAsync(coverProgress, job.CancellationToken);
            }

            string summary = result.BooksAdded == 0
                ? "No new books found."
                : $"Added {result.BooksAdded} book{(result.BooksAdded == 1 ? "" : "s")} across {result.SeriesTouched} series.";
            job.Succeed(summary, itemsProcessed: result.BooksAdded);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.BookScan, ScheduledRunStatus.Succeeded);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Book scan failed", ex: ex);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.BookScan, ScheduledRunStatus.Failed);
        }
        finally
        {
            IsScanningBooks = false;
            CurrentBookFolderJob = null;
            try
            {
                RefreshBookFolders();
            }
            finally
            {
                afterScan?.Invoke();
            }
        }
    }

    [RelayCommand]
    private Task ScanNow() => ScanNowAsync();

    private async Task ScanNowAsync(Action? afterScan = null)
    {
        if (IsScanning)
        {
            return;
        }

        IsScanning = true;
        using var job = _activity.StartJob(ActivityJobKind.LibraryScan, "Scanning library folders", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var progress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} files"));
            var result = await _libraryScanner.ScanAllAsync(progress, job.CancellationToken);
            string summary = result.IssuesAdded == 0
                ? "No new issues found."
                : $"Added {result.IssuesAdded} issue{(result.IssuesAdded == 1 ? "" : "s")} across {result.SeriesTouched} series.";
            TimeSpan? coverGenerationDuration = null;
            TimeSpan? verificationDuration = null;

            if (result.IssuesAdded > 0)
            {
                var coverProgress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"Covers {p.Done} / {p.Total}"));
                var coverTimer = Stopwatch.StartNew();
                await new CoverThumbnailService(_contextFactory).GenerateAllAsync(coverProgress, job.CancellationToken);
                coverTimer.Stop();
                coverGenerationDuration = coverTimer.Elapsed;
                DuplicateAlertHelper.RaiseIfAny(_activity, result.AddedIssueIds);
            }

            bool autoRemoveOnScan;
            using (var settingsContext = _contextFactory())
            {
                autoRemoveOnScan = settingsContext.GetOrCreateAppSettings().AutoRemoveMissingOnScan;
            }

            if (autoRemoveOnScan)
            {
                var healthProgress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"Verifying {p.Done} / {p.Total}"));
                var verificationTimer = Stopwatch.StartNew();
                var healthResult = await _libraryHealth.VerifyMissingAsync(
                    result.PresenceSnapshot ?? throw new InvalidOperationException("A completed library scan must provide its presence snapshot."),
                    healthProgress,
                    job.CancellationToken);
                verificationTimer.Stop();
                verificationDuration = verificationTimer.Elapsed;

                using (var healthContext = _contextFactory())
                {
                    healthContext.GetOrCreateAppSettings().LastLibraryHealthVerifyUtc = DateTime.UtcNow;
                    healthContext.SaveChanges();
                }

                if (healthResult.ConfirmedMissingCount > 0)
                {
                    int removedCount;
                    using (var removeContext = _contextFactory())
                    {
                        removedCount = AutoRemoveConfirmedMissing(removeContext);
                    }

                    if (removedCount > 0)
                    {
                        summary += $" Automatically removed {removedCount} confirmed-missing file{(removedCount == 1 ? "" : "s")}.";
                    }
                }

                using var refreshContext = _contextFactory();
                RefreshLibraryHealth(refreshContext);
            }

            if (result.Diagnostics is { } scanDiagnostics)
            {
                summary += $" Scan: {scanDiagnostics.FilePathsEnumerated.ToString("N0", CultureInfo.CurrentCulture)} paths / "
                    + $"{scanDiagnostics.SupportedComicFiles.ToString("N0", CultureInfo.CurrentCulture)} supported / "
                    + $"{scanDiagnostics.AlreadyTrackedPaths.ToString("N0", CultureInfo.CurrentCulture)} already tracked / "
                    + $"{scanDiagnostics.CandidateFiles.ToString("N0", CultureInfo.CurrentCulture)} new; "
                    + $"enumerate {FormatScanDuration(scanDiagnostics.EnumerationAndFiltering)}, "
                    + $"import {FormatScanDuration(scanDiagnostics.ImportProcessing)}";

                if (coverGenerationDuration is { } coverDuration)
                {
                    summary += $"; covers {FormatScanDuration(coverDuration)}";
                }

                if (verificationDuration is { } verifyDuration)
                {
                    summary += $"; verification {FormatScanDuration(verifyDuration)}";
                }

                summary += $"; total {FormatScanDuration(scanDiagnostics.TotalScan)}.";
            }

            job.Succeed(summary, itemsProcessed: result.IssuesAdded);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.LibraryScan, ScheduledRunStatus.Succeeded);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Library scan failed", ex: ex);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.LibraryScan, ScheduledRunStatus.Failed);
        }
        finally
        {
            IsScanning = false;
            CurrentComicFolderJob = null;
            afterScan?.Invoke();
        }
    }

    private static string FormatScanDuration(TimeSpan duration)
        => $"{duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s";

    private int AutoRemoveConfirmedMissing(PaperbunkrDbContext context)
    {
        var eligible = context.Issues
            .Where(i => i.FileIsMissing && i.MissingVerificationCount >= _libraryHealth.ConfirmedMissingThreshold && !i.MissingAcknowledged)
            .Include(i => i.Series)
            .ToList();

        int removed = 0;
        foreach (var issue in eligible)
        {
            if (!LibraryHealthService.IsPathRootReachable(issue.FilePath))
            {
                continue;
            }

            RecordRemoval(context, issue);
            LibraryDeletionHelper.RemoveIssue(context, issue);
            removed++;
        }

        context.SaveChanges();
        return removed;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyComicFolderOperationRunning))]
    private bool _isGeneratingCovers;

    [RelayCommand]
    private async Task GenerateCovers()
    {
        if (IsGeneratingCovers)
        {
            return;
        }

        IsGeneratingCovers = true;
        using var job = _activity.StartJob(ActivityJobKind.GenerateCovers, "Generating covers", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;
        int total = 0;

        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                total = p.Total;
                job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} issues");
            });
            await new CoverThumbnailService(_contextFactory).GenerateAllAsync(progress, job.CancellationToken);
            job.Succeed($"Checked {total} issue{(total == 1 ? "" : "s")}", itemsProcessed: total);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.GenerateCovers, ScheduledRunStatus.Succeeded);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Cover generation failed", ex: ex);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.GenerateCovers, ScheduledRunStatus.Failed);
        }
        finally
        {
            IsGeneratingCovers = false;
            CurrentComicFolderJob = null;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyComicFolderOperationRunning))]
    private bool _isVerifyingCovers;

    [RelayCommand]
    private async Task VerifyCovers()
    {
        if (IsVerifyingCovers)
        {
            return;
        }

        IsVerifyingCovers = true;
        using var job = _activity.StartJob(ActivityJobKind.GenerateCovers, "Verifying covers", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;

        int comicTotal = 0;
        int bookTotal = 0;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var comicProgress = new Progress<(int Done, int Total)>(p =>
            {
                comicTotal = p.Total;
                job.Report(p.Done, comicTotal, $"{p.Done} / {comicTotal} comics");
            });
            await new CoverThumbnailService(_contextFactory).VerifyAllAsync(comicProgress, job.CancellationToken);

            var bookProgress = new Progress<(int Done, int Total)>(p =>
            {
                bookTotal = p.Total;
                job.Report(comicTotal + p.Done, comicTotal + bookTotal, $"{p.Done} / {bookTotal} books");
            });
            await new BookCoverThumbnailService(_contextFactory).VerifyAllAsync(bookProgress, job.CancellationToken);

            int total = comicTotal + bookTotal;
            job.Succeed($"Re-checked {total} cover{(total == 1 ? "" : "s")}", itemsProcessed: total);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.VerifyCovers, ScheduledRunStatus.Succeeded);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Cover verification failed", ex: ex);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.VerifyCovers, ScheduledRunStatus.Failed);
        }
        finally
        {
            IsVerifyingCovers = false;
            CurrentComicFolderJob = null;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyComicFolderOperationRunning))]
    private bool _isRepairingCovers;

    [RelayCommand]
    private async Task RepairMissingCovers()
    {
        if (IsRepairingCovers)
        {
            return;
        }

        IsRepairingCovers = true;
        using var job = _activity.StartJob(ActivityJobKind.GenerateCovers, "Repairing missing covers", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;

        int comicTotal = 0;
        int bookTotal = 0;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var comicProgress = new Progress<(int Done, int Total)>(p =>
            {
                comicTotal = p.Total;
                job.Report(p.Done, comicTotal, $"{p.Done} / {comicTotal} comics");
            });
            await new CoverThumbnailService(_contextFactory).RepairMissingAsync(comicProgress, job.CancellationToken);

            var bookProgress = new Progress<(int Done, int Total)>(p =>
            {
                bookTotal = p.Total;
                job.Report(comicTotal + p.Done, comicTotal + bookTotal, $"{p.Done} / {bookTotal} books");
            });
            await new BookCoverThumbnailService(_contextFactory).RepairMissingAsync(bookProgress, job.CancellationToken);

            int total = comicTotal + bookTotal;
            job.Succeed(
                total == 0 ? "No missing covers to repair" : $"Repaired {total} cover{(total == 1 ? "" : "s")}",
                itemsProcessed: total);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Cover repair failed", ex: ex);
        }
        finally
        {
            IsRepairingCovers = false;
            CurrentComicFolderJob = null;
        }
    }

    public TwoStepConfirm ClearComicCoverCacheConfirm { get; }

    private async Task ClearComicCoverCacheAsync()
    {
        if (IsGeneratingCovers)
        {
            return;
        }

        foreach (string path in CoverThumbnailPaths.EnumerateAll())
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
        }

        IsGeneratingCovers = true;
        using var job = _activity.StartJob(ActivityJobKind.GenerateCovers, "Rebuilding comic covers", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;
        int total = 0;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                total = p.Total;
                job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} issues");
            });
            await new CoverThumbnailService(_contextFactory).GenerateAllAsync(progress, job.CancellationToken);
            job.Succeed($"Regenerated {total} cover{(total == 1 ? "" : "s")}", itemsProcessed: total);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Comic cover rebuild failed", ex: ex);
        }
        finally
        {
            IsGeneratingCovers = false;
            CurrentComicFolderJob = null;
        }
    }

    public TwoStepConfirm ClearBookCoverCacheConfirm { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyBookFolderOperationRunning))]
    private bool _isClearingBookCoverCache;

    private async Task ClearBookCoverCacheAsync()
    {
        if (IsClearingBookCoverCache)
        {
            return;
        }

        foreach (string path in BookCoverThumbnailPaths.EnumerateAll())
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
        }

        IsClearingBookCoverCache = true;
        using var job = _activity.StartJob(ActivityJobKind.GenerateCovers, "Rebuilding book covers", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentBookFolderJob = job.Job;
        int total = 0;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                total = p.Total;
                job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} books");
            });
            await new BookCoverThumbnailService(_contextFactory).GenerateAllAsync(progress, job.CancellationToken);
            job.Succeed($"Regenerated {total} cover{(total == 1 ? "" : "s")}", itemsProcessed: total);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Book cover rebuild failed", ex: ex);
        }
        finally
        {
            IsClearingBookCoverCache = false;
            CurrentBookFolderJob = null;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyComicFolderOperationRunning))]
    private bool _isSyncingMetadata;

    [RelayCommand]
    private async Task SyncMetadata()
    {
        if (IsSyncingMetadata)
        {
            return;
        }

        IsSyncingMetadata = true;
        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, "Syncing metadata", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;

        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var progress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} issues"));
            var result = await _libraryScanner.SyncMetadataAsync(progress, job.CancellationToken);
            job.Succeed(
                result.IssuesUpdated == 0
                    ? "No new metadata found"
                    : $"Updated {result.IssuesUpdated} issue{(result.IssuesUpdated == 1 ? "" : "s")}",
                itemsProcessed: result.IssuesUpdated);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.SyncMetadata, ScheduledRunStatus.Succeeded);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Metadata sync failed", ex: ex);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.SyncMetadata, ScheduledRunStatus.Failed);
        }
        finally
        {
            IsSyncingMetadata = false;
            CurrentComicFolderJob = null;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyComicFolderOperationRunning))]
    private bool _isClassifyingLibrary;

    [RelayCommand]
    private async Task ClassifyLibrary()
    {
        if (IsClassifyingLibrary)
        {
            return;
        }

        IsClassifyingLibrary = true;
        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, "Classifying series", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentComicFolderJob = job.Job;

        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var result = await Services.ContentTypeClassifierRunner.RunAsync(
                Services.ContentTypeClassifierRunner.ManualBudget,
                (done, total) => job.Report(done, total, $"{done} / {total} series"),
                job.CancellationToken,
                contextFactory: _contextFactory);
            job.Succeed(
                Services.ContentTypeClassifierRunner.Summarize(result),
                result.Queued > 0 ? new Models.ActivityLink(ActivityLinkKind.Preferences, "LibraryHealth") : null,
                itemsProcessed: result.Applied + result.Queued);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.ContentTypeTrackerClassify, ScheduledRunStatus.Succeeded);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Classifying series failed", ex: ex);
            _scheduler?.NotifyRan(Services.Scheduling.ScheduledTaskCatalog.ContentTypeTrackerClassify, ScheduledRunStatus.Failed);
        }
        finally
        {
            IsClassifyingLibrary = false;
            CurrentComicFolderJob = null;
        }
    }

    [RelayCommand]
    private async Task RecheckPublisherClassified()
    {
        int changed = await Task.Run(() =>
        {
            using var context = _contextFactory();
            return Paperbunkr.Data.Metadata.SeriesContentTypeEditor.RecheckPublisherClassified(context);
        });
        _activity.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Info,
            Title = changed == 0 ? "No series to re-check" : $"{changed} series will be re-checked",
            Detail = changed == 0 ? "None of the publisher-classified series needed another look." : "Run Classify Library (or wait for the next scheduled run) to look them up.",
            DedupeKey = "content-type-recheck",
        });
    }

    public ObservableCollection<FileAssociationSummary> FileAssociations { get; }

    internal ThumbnailHandlerService ThumbnailHandlers { get; set; } = new ThumbnailHandlerService();

    private void RefreshFileAssociations()
    {
        FileAssociations.Clear();
        foreach (var format in _fileAssociationService.GetAvailableFormats())
        {
            FileAssociations.Add(WithThumbnailState(format));
        }
    }

    private FileAssociationSummary WithThumbnailState(FileAssociationSummary row)
    {
        var thumbnailExtensions = row.Extensions.Where(ThumbnailHandlers.IsSupported).ToList();
        if (thumbnailExtensions.Count == 0)
        {
            return row;
        }

        bool enabled = thumbnailExtensions.All(ThumbnailHandlers.IsEnabled);
        return new FileAssociationSummary
        {
            Name = row.Name,
            ExtensionList = row.ExtensionList,
            Extensions = row.Extensions,
            IsAssociated = row.IsAssociated,
            ThumbnailExtensions = thumbnailExtensions,
            IsThumbnailEnabled = enabled,
            ThumbnailOwner = enabled ? null : thumbnailExtensions.Select(ThumbnailHandlers.GetOtherOwner).FirstOrDefault(o => o is not null),
        };
    }

    [RelayCommand]
    private void ToggleThumbnail(FileAssociationSummary format)
    {
        if (!format.HasThumbnail)
        {
            return;
        }

        try
        {
            ThumbnailHandlers.SetEnabled(format.ThumbnailExtensions, !format.IsThumbnailEnabled);
        }
        catch (Exception ex)
        {
            _showToast("Couldn't update File Explorer thumbnails", ex.Message);
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(RefreshFileAssociations);
    }

    [RelayCommand]
    private void ToggleFileAssociation(FileAssociationSummary format)
    {
        try
        {
            _fileAssociationService.SetAssociated(format.Name, !format.IsAssociated);
            ThumbnailHandlers.ReapplyAfterAssociationChange();
        }
        catch (Exception ex)
        {
            _showToast("Couldn't update file association", ex.Message);
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(RefreshFileAssociations);
    }

    public ObservableCollection<BackupRowViewModel> Backups { get; }

    public bool HasBackups => Backups.Count > 0;

    [ObservableProperty]
    private string _backupLocation = string.Empty;

    [ObservableProperty]
    private int _backupsToKeep;

    [ObservableProperty]
    private bool _autoBackupEnabled;

    [ObservableProperty]
    private int _autoBackupMinIntervalHours;

    [ObservableProperty]
    private string? _backupStatus;

    private void RefreshBackups()
    {
        Backups.Clear();
        foreach (string path in _backupService.GetAvailableBackups())
        {
            Backups.Add(new BackupRowViewModel(path, OnRestoreBackupConfirmed));
        }

        OnPropertyChanged(nameof(HasBackups));
    }

    private void OnRestoreBackupConfirmed(BackupRowViewModel row)
    {
        _backupService.RestoreBackup(row.FilePath);
        BackupStatus = "Restored — restart Paperbunkr for the change to take effect.";
    }

    partial void OnBackupLocationChanged(string value)
    {
        if (_suppressBackupSettingsApply)
        {
            return;
        }

        _backupService.SetBackupLocation(value);
    }

    partial void OnBackupsToKeepChanged(int value)
    {
        if (_suppressBackupSettingsApply)
        {
            return;
        }

        _backupService.SetBackupsToKeep(value);
    }

    partial void OnAutoBackupEnabledChanged(bool value)
    {
        if (_suppressBackupSettingsApply)
        {
            return;
        }

        _backupService.SetAutoBackupEnabled(value);
    }

    partial void OnAutoBackupMinIntervalHoursChanged(int value)
    {
        if (_suppressBackupSettingsApply)
        {
            return;
        }

        _backupService.SetAutoBackupMinIntervalHours(value);
    }

    [RelayCommand]
    private async Task BrowseBackupLocation()
    {
        string? path = await _filePicker.PickFolderAsync("Backup Location");
        if (path is null)
        {
            return;
        }

        BackupLocation = path;
    }

    [RelayCommand]
    private void BackupNow()
    {
        try
        {
            _backupService.BackupNow();
            BackupStatus = "Backup created.";
        }
        catch (Exception ex)
        {
            BackupStatus = $"Backup failed: {ex.Message}";
        }

        RefreshBackups();
    }

    [ObservableProperty]
    private bool _isComicVineConnected;

    [ObservableProperty]
    private bool _isMetronConnected;
    [ObservableProperty] private bool _isVerseDBConnected;

    public ObservableCollection<ConnectionProviderRow> SourceProviderRows { get; }

    public ObservableCollection<ConnectionProviderRow> DownloadProviderRows { get; }

    private void SyncDownloadRowsFromViewModel()
    {
        SyncProviderRowConnectedState(DownloadProviderRows, "Prowlarr", Acquisition.IsProwlarrConnected);
        SyncProviderRowConnectedState(DownloadProviderRows, "qBittorrent", Acquisition.IsQBittorrentConnected);
    }

    private ConnectionProviderRow ComicVineRow => SourceProviderRows.Single(r => r.Id == "ComicVine");
    private ConnectionProviderRow MetronRow => SourceProviderRows.Single(r => r.Id == "Metron");
    private ConnectionProviderRow VerseDBRow => SourceProviderRows.Single(r => r.Id == "VerseDB");

    private void RefreshSourceCredentials(PaperbunkrDbContext context)
    {
        ComicVineRow.SecretValue = CredentialStore.Get(context, "ComicVine", CredentialKind.ApiKey) ?? string.Empty;
        MetronRow.SecretValue = CredentialStore.Get(context, "Metron", CredentialKind.ApiToken) ?? string.Empty;
        MetronRow.Username = CredentialStore.Get(context, "Metron", CredentialKind.Username) ?? string.Empty;
        MetronRow.Password = CredentialStore.Get(context, "Metron", CredentialKind.Password) ?? string.Empty;
        VerseDBRow.SecretValue = CredentialStore.Get(context, VerseDbClient.CredentialProvider, CredentialKind.ApiToken) ?? string.Empty;

        MetronRow.IsLegacyLoginExpanded = MetronAuth.HasLegacyLogin(context) && !MetronAuth.HasToken(context);

        IsComicVineConnected = CredentialStore.HasCredentials(context, "ComicVine", CredentialKind.ApiKey);
        IsMetronConnected = MetronAuth.IsConfigured(context);
        IsVerseDBConnected = CredentialStore.HasCredentials(context, VerseDbClient.CredentialProvider, CredentialKind.ApiToken);

        SyncProviderRowConnectedState(SourceProviderRows, "ComicVine", IsComicVineConnected);
        SyncProviderRowConnectedState(SourceProviderRows, "Metron", IsMetronConnected);
        SyncProviderRowConnectedState(SourceProviderRows, "VerseDB", IsVerseDBConnected);

        Acquisition.Load();
        SyncDownloadRowsFromViewModel();
    }

    [RelayCommand]
    private void SaveComicVineCredentials()
    {
        using var context = _contextFactory();
        CredentialStore.Set(context, "ComicVine", CredentialKind.ApiKey, ComicVineRow.SecretValue);
        ConnectionDialogStatus = "ComicVine API key saved.";
        RefreshSourceCredentials(context);
    }

    [RelayCommand]
    private void SaveVerseDBCredentials()
    {
        using var context = _contextFactory();
        var token = TrackerCredentialSanitizer.SanitizeToken(VerseDBRow.SecretValue);
        if (token.Length == 0)
        {
            ConnectionDialogStatus = "Paste a VerseDB token first.";
            return;
        }

        CredentialStore.Set(context, VerseDbClient.CredentialProvider, CredentialKind.ApiToken, token);
        VerseDBRow.SecretValue = token;
        VerseDBRow.TestStatus = string.Empty;
        ConnectionDialogStatus = "VerseDB token saved.";
        RefreshSourceCredentials(context);
    }

    [RelayCommand]
    private async Task TestVerseDBConnectionAsync()
    {
        var token = TrackerCredentialSanitizer.SanitizeToken(VerseDBRow.SecretValue);
        if (token.Length == 0)
        {
            using var context = _contextFactory();
            token = CredentialStore.Get(context, VerseDbClient.CredentialProvider, CredentialKind.ApiToken) ?? string.Empty;
        }

        if (token.Length == 0)
        {
            VerseDBRow.TestStatus = "Save a VerseDB token first.";
            return;
        }

        VerseDBRow.TestStatus = "Testing…";
        try
        {
            var client = new VerseDbClient(VerseDbHttpClient.Shared, token);
            await client.GetAsync("series?limit=1", CancellationToken.None).ConfigureAwait(true);
            VerseDBRow.TestStatus = "Connected. read:public is available; barcode lookup also needs lookup:barcode.";
        }
        catch (VerseDbApiException ex)
        {
            VerseDBRow.TestStatus = ex.Message;
        }
    }

    [RelayCommand]
    private void SaveMetronCredentials()
    {
        using var context = _contextFactory();
        var token = MetronRow.SecretValue.Trim();
        if (token.Length > 0)
        {
            if (!string.Equals(CredentialStore.Get(context, "Metron", CredentialKind.ApiToken), token, StringComparison.Ordinal))
            {
                CredentialStore.Delete(context, "Metron", CredentialKind.AuthScheme);
            }

            CredentialStore.Set(context, "Metron", CredentialKind.ApiToken, token);
        }
        else
        {
            CredentialStore.Delete(context, "Metron", CredentialKind.ApiToken);
            CredentialStore.Delete(context, "Metron", CredentialKind.AuthScheme);
        }

        if (string.IsNullOrWhiteSpace(MetronRow.Username) || string.IsNullOrEmpty(MetronRow.Password))
        {
            CredentialStore.Delete(context, "Metron", CredentialKind.Username);
            CredentialStore.Delete(context, "Metron", CredentialKind.Password);
        }
        else
        {
            CredentialStore.Set(context, "Metron", CredentialKind.Username, MetronRow.Username);
            CredentialStore.Set(context, "Metron", CredentialKind.Password, MetronRow.Password);
        }

        ConnectionDialogStatus = token.Length > 0 ? "Metron API token saved." : "Metron credentials saved.";
        MetronRow.TestStatus = string.Empty;
        RefreshSourceCredentials(context);
    }

    [RelayCommand]
    private async Task TestMetronConnectionAsync()
    {
        MetronAuth? auth;
        using (var context = _contextFactory())
        {
            auth = MetronAuth.Load(context);
        }

        if (auth is null)
        {
            MetronRow.TestStatus = "Save an API token first.";
            return;
        }

        MetronRow.TestStatus = "Testing…";
        var result = await MetronAuthProbe.ProbeAsync(auth, MetronProbeVerify, CancellationToken.None);
        if (result.Accepted && result.Working is { IsToken: true } working)
        {
            using var context = _contextFactory();
            CredentialStore.Set(context, "Metron", CredentialKind.AuthScheme, working.Scheme);
        }

        MetronRow.TestStatus = result.Message;
    }

    internal Func<MetronAuth, CancellationToken, Task> MetronProbeVerify { get; set; } = (auth, ct) => new MetronClient(auth).VerifyAsync(ct);

    [RelayCommand]
    private void DisconnectComicVine()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, "ComicVine", CredentialKind.ApiKey);
        ComicVineRow.SecretValue = string.Empty;
        ConnectionDialogStatus = "ComicVine disconnected.";
        RefreshSourceCredentials(context);
    }

    [RelayCommand]
    private void DisconnectMetron()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, "Metron", CredentialKind.ApiToken);
        CredentialStore.Delete(context, "Metron", CredentialKind.AuthScheme);
        CredentialStore.Delete(context, "Metron", CredentialKind.Username);
        CredentialStore.Delete(context, "Metron", CredentialKind.Password);
        MetronRow.SecretValue = string.Empty;
        MetronRow.Username = string.Empty;
        MetronRow.Password = string.Empty;
        MetronRow.TestStatus = string.Empty;
        ConnectionDialogStatus = "Metron disconnected.";
        RefreshSourceCredentials(context);
    }

    [RelayCommand]
    private void DisconnectVerseDB()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, VerseDbClient.CredentialProvider, CredentialKind.ApiToken);
        VerseDBRow.SecretValue = string.Empty;
        VerseDBRow.TestStatus = string.Empty;
        ConnectionDialogStatus = "VerseDB disconnected.";
        RefreshSourceCredentials(context);
    }

    [ObservableProperty] private bool _isAniListConnected;
    [ObservableProperty] private bool _isMyAnimeListConnected;
    private string? _myAnimeListCodeVerifier;
    [ObservableProperty] private bool _isShikimoriConnected;
    [ObservableProperty] private bool _isBangumiConnected;
    [ObservableProperty] private bool _isMangaBakaConnected;
    [ObservableProperty] private bool _isMangaUpdatesConnected;
    [ObservableProperty] private bool _isKitsuConnected;
    [ObservableProperty] private bool _isMangaDexConnected;

    public ObservableCollection<ConnectionProviderRow> TrackerProviderRows { get; }

    private ConnectionProviderRow AniListRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.AniList));
    private ConnectionProviderRow MyAnimeListRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.MyAnimeList));
    private ConnectionProviderRow ShikimoriRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.Shikimori));
    private ConnectionProviderRow BangumiRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.Bangumi));
    private ConnectionProviderRow MangaBakaRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.MangaBaka));
    private ConnectionProviderRow MangaUpdatesRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.MangaUpdates));
    private ConnectionProviderRow KitsuRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.Kitsu));
    private ConnectionProviderRow MangaDexRow => TrackerProviderRows.Single(r => r.Id == nameof(TrackingService.MangaDex));

    [ObservableProperty]
    private ConnectionProviderRow? _selectedConnectionProvider;

    [ObservableProperty]
    private bool _isConnectionDialogOpen;

    [ObservableProperty]
    private string? _connectionDialogStatus;

    [RelayCommand]
    private void OpenConnectionDialog(ConnectionProviderRow row)
    {
        AniListRow.PastedValue = string.Empty;
        MyAnimeListRow.PastedValue = string.Empty;
        ShikimoriRow.PastedValue = string.Empty;
        ConnectionDialogStatus = string.Empty;

        SelectedConnectionProvider = row;
        IsConnectionDialogOpen = true;
    }

    [RelayCommand]
    private void CloseConnectionDialog()
    {
        IsConnectionDialogOpen = false;
        SelectedConnectionProvider = null;
    }

    private static void SyncProviderRowConnectedState(ObservableCollection<ConnectionProviderRow> rows, string id, bool isConnected)
    {
        var row = rows.FirstOrDefault(r => r.Id == id);
        if (row is not null)
        {
            row.IsConnected = isConnected;
        }
    }

    private void RefreshTrackerConnectionState(PaperbunkrDbContext context)
    {
        IsAniListConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.AniList), CredentialKind.OAuthAccessToken);
        IsMyAnimeListConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthAccessToken);
        IsShikimoriConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthAccessToken);
        IsBangumiConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.Bangumi), CredentialKind.ApiKey);
        IsMangaBakaConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.MangaBaka), CredentialKind.ApiKey);
        IsMangaUpdatesConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.MangaUpdates), CredentialKind.OAuthAccessToken);
        IsKitsuConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken);
        IsMangaDexConnected = CredentialStore.HasCredentials(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken);

        AniListRow.ClientId = CredentialStore.Get(context, nameof(TrackingService.AniList), CredentialKind.OAuthClientId) ?? string.Empty;
        MyAnimeListRow.ClientId = CredentialStore.Get(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthClientId) ?? string.Empty;
        ShikimoriRow.ClientId = CredentialStore.Get(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthClientId) ?? string.Empty;
        ShikimoriRow.ClientSecret = CredentialStore.Get(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthClientSecret) ?? string.Empty;
        MangaDexRow.ClientId = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthClientId) ?? string.Empty;
        MangaDexRow.ClientSecret = CredentialStore.Get(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthClientSecret) ?? string.Empty;

        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.AniList), IsAniListConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.MyAnimeList), IsMyAnimeListConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.Shikimori), IsShikimoriConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.Bangumi), IsBangumiConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.MangaBaka), IsMangaBakaConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.MangaUpdates), IsMangaUpdatesConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.Kitsu), IsKitsuConnected);
        SyncProviderRowConnectedState(TrackerProviderRows, nameof(TrackingService.MangaDex), IsMangaDexConnected);
    }

    [RelayCommand]
    private void ConnectAniList()
    {
        using var context = _contextFactory();
        CredentialStore.Set(context, nameof(TrackingService.AniList), CredentialKind.OAuthClientId, AniListRow.ClientId);
        Process.Start(new ProcessStartInfo { FileName = AniListTrackerAdapter.BuildAuthorizationUrl(AniListRow.ClientId), UseShellExecute = true });
        ConnectionDialogStatus = "Complete sign-in in your browser, then paste the token back here.";
    }

    [RelayCommand]
    private void CompleteAniListConnect()
    {
        using var context = _contextFactory();
        AniListTrackerAdapter.CompleteConnect(context, AniListRow.PastedValue);
        AniListRow.PastedValue = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "AniList connected.";
    }

    [RelayCommand]
    private void ConnectMyAnimeList()
    {
        using var context = _contextFactory();
        CredentialStore.Set(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthClientId, MyAnimeListRow.ClientId);
        _myAnimeListCodeVerifier = MyAnimeListTrackerAdapter.GenerateCodeVerifier();
        Process.Start(new ProcessStartInfo
        {
            FileName = MyAnimeListTrackerAdapter.BuildAuthorizationUrl(MyAnimeListRow.ClientId, _myAnimeListCodeVerifier),
            UseShellExecute = true,
        });
        ConnectionDialogStatus = "The page after sign-in will fail to load - that's expected. Copy the \"code\" value from its address bar and paste it back here.";
    }

    [RelayCommand]
    private async Task CompleteMyAnimeListConnectAsync()
    {
        if (_myAnimeListCodeVerifier is null)
        {
            ConnectionDialogStatus = "Click Connect first.";
            return;
        }

        using var context = _contextFactory();
        var adapter = new MyAnimeListTrackerAdapter(TrackerHttpClients.MyAnimeList, MyAnimeListRow.ClientId);
        bool connected = await adapter.CompleteConnectAsync(context, MyAnimeListRow.ClientId, _myAnimeListCodeVerifier, MyAnimeListRow.PastedValue, default);

        MyAnimeListRow.PastedValue = string.Empty;
        _myAnimeListCodeVerifier = null;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = connected ? "MyAnimeList connected." : "Couldn't connect to MyAnimeList. Check your Client ID and try again.";
    }

    [RelayCommand]
    private void ConnectShikimori()
    {
        using var context = _contextFactory();
        CredentialStore.Set(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthClientId, ShikimoriRow.ClientId);
        CredentialStore.Set(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthClientSecret, ShikimoriRow.ClientSecret);
        Process.Start(new ProcessStartInfo { FileName = ShikimoriTrackerAdapter.BuildAuthorizationUrl(ShikimoriRow.ClientId), UseShellExecute = true });
        ConnectionDialogStatus = "Shikimori will show you a code to copy - paste it back here.";
    }

    [RelayCommand]
    private async Task CompleteShikimoriConnectAsync()
    {
        using var context = _contextFactory();
        var adapter = new ShikimoriTrackerAdapter(TrackerHttpClients.Shikimori);
        bool connected = await adapter.CompleteConnectAsync(context, ShikimoriRow.ClientId, ShikimoriRow.ClientSecret, ShikimoriRow.PastedValue, default);

        ShikimoriRow.PastedValue = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = connected ? "Shikimori connected." : "Couldn't connect to Shikimori. Check your Client ID/Secret and try again.";
    }

    [RelayCommand]
    private void SaveBangumiToken()
    {
        using var context = _contextFactory();
        BangumiTrackerAdapter.CompleteConnect(context, BangumiRow.SecretValue);
        BangumiRow.SecretValue = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "Bangumi token saved.";
    }

    [RelayCommand]
    private void SaveMangaBakaToken()
    {
        using var context = _contextFactory();
        MangaBakaTrackerAdapter.CompleteConnect(context, MangaBakaRow.SecretValue);
        MangaBakaRow.SecretValue = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "MangaBaka token saved.";
    }

    [RelayCommand]
    private async Task ConnectMangaUpdatesAsync()
    {
        using var context = _contextFactory();
        var adapter = new MangaUpdatesTrackerAdapter(TrackerHttpClients.MangaUpdates);
        bool connected = await adapter.CompleteConnectAsync(context, MangaUpdatesRow.Username, MangaUpdatesRow.Password, default);

        MangaUpdatesRow.Password = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = connected ? "MangaUpdates connected." : "Couldn't connect to MangaUpdates. Check your username/password and try again.";
    }

    [RelayCommand]
    private async Task ConnectKitsuAsync()
    {
        using var context = _contextFactory();
        var adapter = new KitsuTrackerAdapter(TrackerHttpClients.Kitsu, accessToken: null);
        bool connected = await adapter.CompleteConnectAsync(context, KitsuRow.Username, KitsuRow.Password, default);

        KitsuRow.Password = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = connected ? "Kitsu connected." : "Couldn't connect to Kitsu. Check your username/password and try again.";
    }

    [RelayCommand]
    private async Task ConnectMangaDexAsync()
    {
        using var context = _contextFactory();
        CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthClientId, MangaDexRow.ClientId);
        CredentialStore.Set(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthClientSecret, MangaDexRow.ClientSecret);

        var adapter = new MangaDexTrackerAdapter(TrackerHttpClients.MangaDex);
        var (connected, errorDetail) = await adapter.CompleteConnectDetailedAsync(context, MangaDexRow.ClientId, MangaDexRow.ClientSecret, MangaDexRow.Username, MangaDexRow.Password, default);

        MangaDexRow.Password = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = connected ? "MangaDex connected." : $"Couldn't connect to MangaDex: {errorDetail}";
    }

    [RelayCommand]
    private void DisconnectAniList()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.AniList), CredentialKind.OAuthAccessToken);
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "AniList disconnected.";
    }

    [RelayCommand]
    private void DisconnectMyAnimeList()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthAccessToken);
        CredentialStore.Delete(context, nameof(TrackingService.MyAnimeList), CredentialKind.OAuthRefreshToken);
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "MyAnimeList disconnected.";
    }

    [RelayCommand]
    private void DisconnectShikimori()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthAccessToken);
        CredentialStore.Delete(context, nameof(TrackingService.Shikimori), CredentialKind.OAuthRefreshToken);
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "Shikimori disconnected.";
    }

    [RelayCommand]
    private void DisconnectBangumi()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.Bangumi), CredentialKind.ApiKey);
        BangumiRow.SecretValue = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "Bangumi disconnected.";
    }

    [RelayCommand]
    private void DisconnectMangaBaka()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.MangaBaka), CredentialKind.ApiKey);
        MangaBakaRow.SecretValue = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "MangaBaka disconnected.";
    }

    [RelayCommand]
    private void DisconnectMangaUpdates()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.MangaUpdates), CredentialKind.OAuthAccessToken);
        MangaUpdatesRow.Username = string.Empty;
        MangaUpdatesRow.Password = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "MangaUpdates disconnected.";
    }

    [RelayCommand]
    private void DisconnectKitsu()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthAccessToken);
        CredentialStore.Delete(context, nameof(TrackingService.Kitsu), CredentialKind.OAuthRefreshToken);
        KitsuRow.Username = string.Empty;
        KitsuRow.Password = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "Kitsu disconnected.";
    }

    [RelayCommand]
    private void DisconnectMangaDex()
    {
        using var context = _contextFactory();
        CredentialStore.Delete(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthAccessToken);
        CredentialStore.Delete(context, nameof(TrackingService.MangaDex), CredentialKind.OAuthRefreshToken);
        MangaDexRow.Username = string.Empty;
        MangaDexRow.Password = string.Empty;
        RefreshTrackerConnectionState(context);
        ConnectionDialogStatus = "MangaDex disconnected.";
    }

    private Services.Scheduling.ISchedulerService? _scheduler;

    public ObservableCollection<ScheduledTaskRow> ScheduledTasks { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScheduledTaskNotificationLevelText))]
    private ScheduledTaskNotificationLevel _scheduledTaskNotificationLevel = ScheduledTaskNotificationLevel.OnlyFailures;

    public string ScheduledTaskNotificationLevelText
    {
        get => ScheduledTaskNotificationLevel.ToString();
        set { if (Enum.TryParse<ScheduledTaskNotificationLevel>(value, out var parsed)) ScheduledTaskNotificationLevel = parsed; }
    }

    public string[] NotificationLevelNames { get; } = Enum.GetNames<ScheduledTaskNotificationLevel>();

    partial void OnScheduledTaskNotificationLevelChanged(ScheduledTaskNotificationLevel value)
    {
        if (!_isLoaded)
        {
            return;
        }

        try
        {
            using var context = _contextFactory();
            context.GetOrCreateAppSettings().ScheduledTaskNotificationLevel = value;
            context.SaveChanges();
        }
        catch (Exception)
        {
        }
    }

    public void AttachScheduler(Services.Scheduling.ISchedulerService scheduler)
    {
        _scheduler = scheduler;
        MetronSync.SetScheduledTaskEnabled = enabled => scheduler.SetEnabled(Services.Scheduling.ScheduledTaskCatalog.MetronSync, enabled);
        VerseDbSync.SetScheduledTaskEnabled = enabled => scheduler.SetEnabled(Services.Scheduling.ScheduledTaskCatalog.VerseDbSync, enabled);
        scheduler.Changed += (_, _) => RebuildScheduledTasks();
        using (var context = _contextFactory())
        {
            ScheduledTaskNotificationLevel = context.GetOrCreateAppSettings().ScheduledTaskNotificationLevel;
        }

        RebuildScheduledTasks();
    }

    private bool _rebuildingScheduledTasks;

    private void RebuildScheduledTasks()
    {
        if (_scheduler is null || _rebuildingScheduledTasks)
        {
            return;
        }

        void Apply()
        {
            _rebuildingScheduledTasks = true;
            try
            {
                ApplyRows();
            }
            finally
            {
                _rebuildingScheduledTasks = false;
            }
        }

        void ApplyRows()
        {
            var byId = ScheduledTasks.ToDictionary(r => r.TaskId);
            ScheduledTasks.Clear();
            foreach (var source in _scheduler.Tasks)
            {
                var row = byId.TryGetValue(source.TaskId, out var existing) ? existing : source;
                row.Enabled = source.Enabled;
                row.Mode = source.Mode;
                row.IntervalHours = source.IntervalHours;
                row.DailyAtTime = source.DailyAtTime;
                row.LastRunUtc = source.LastRunUtc;
                row.LastRunStatus = source.LastRunStatus;
                row.IsRunning = source.IsRunning;
                row.IsQueued = source.IsQueued;
                row.NextRunLabel = source.NextRunLabel;
                row.RunNowCommand ??= new AsyncRelayCommand(() => _scheduler!.RunNowAsync(row.TaskId));
                WireRowPersistence(row);
                ScheduledTasks.Add(row);
            }
        }

        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(Apply);
        }
    }

    private readonly HashSet<string> _rowPersistenceWired = new();

    private void WireRowPersistence(ScheduledTaskRow row)
    {
        if (!_rowPersistenceWired.Add(row.TaskId))
        {
            return;
        }

        row.PropertyChanged += (_, e) =>
        {
            if (_scheduler is null || _rebuildingScheduledTasks)
            {
                return;
            }

            switch (e.PropertyName)
            {
                case nameof(ScheduledTaskRow.Enabled):
                    _scheduler.SetEnabled(row.TaskId, row.Enabled);
                    break;
                case nameof(ScheduledTaskRow.Mode):
                case nameof(ScheduledTaskRow.IntervalHours):
                case nameof(ScheduledTaskRow.DailyAtTime):
                    _scheduler.SetSchedule(row.TaskId, row.Mode, row.IntervalHours, (int)row.DailyAtTime.TotalMinutes);
                    break;
            }
        };
    }

    private Dictionary<string, bool>? _prePauseEnabledSnapshot;

    public bool IsSchedulerPaused => _prePauseEnabledSnapshot is not null;

    [RelayCommand]
    private void RunAllScheduledTasksNow()
    {
        if (_scheduler is null)
        {
            return;
        }

        foreach (var row in _scheduler.Tasks)
        {
            _ = _scheduler.RunNowAsync(row.TaskId);
        }
    }

    [RelayCommand]
    private void TogglePauseAllScheduledTasks()
    {
        if (_scheduler is null)
        {
            return;
        }

        if (_prePauseEnabledSnapshot is null)
        {
            _prePauseEnabledSnapshot = _scheduler.Tasks.ToDictionary(r => r.TaskId, r => r.Enabled);
            foreach (var row in _scheduler.Tasks)
            {
                _scheduler.SetEnabled(row.TaskId, false);
            }
        }
        else
        {
            foreach (var (taskId, wasEnabled) in _prePauseEnabledSnapshot)
            {
                _scheduler.SetEnabled(taskId, wasEnabled);
            }

            _prePauseEnabledSnapshot = null;
        }

        OnPropertyChanged(nameof(IsSchedulerPaused));
    }

    private const int RecentlyRemovedRetentionDays = 30;

    public ObservableCollection<MissingFileRowViewModel> MissingFileItems { get; }

    public ObservableCollection<RemovedLibraryEntryRowViewModel> RecentlyRemovedItems { get; }

    public ObservableCollection<SeriesConflictRowViewModel> SimilarSeriesCandidates { get; }

    public ObservableCollection<EmptySeriesRowViewModel> EmptySeriesItems { get; }

    public ObservableCollection<MissingFileRowViewModel> EmptyIssueItems { get; }

    public bool HasMissingFileItems => MissingFileItems.Count > 0;

    public ObservableCollection<MissingFileRowViewModel> DismissedMissingFileItems { get; }

    public ObservableCollection<EmptySeriesRowViewModel> DismissedEmptySeriesItems { get; }

    public ObservableCollection<MissingFileRowViewModel> DismissedEmptyIssueItems { get; }

    public bool HasDismissedMissingFileItems => DismissedMissingFileItems.Count > 0;

    public int DismissedEmptyRowCount => DismissedEmptySeriesItems.Count + DismissedEmptyIssueItems.Count;

    public bool HasDismissedEmptyRowItems => DismissedEmptyRowCount > 0;

    public bool CanExpandMissingFiles => HasMissingFileItems || HasDismissedMissingFileItems;

    public bool CanExpandEmptyRows => HasEmptyRowItems || HasDismissedEmptyRowItems;

    public ObservableCollection<PageReportRowViewModel> PageReportItems { get; }

    public bool HasPageReportItems => PageReportItems.Count > 0;

    public bool HasRecentlyRemovedItems => RecentlyRemovedItems.Count > 0;

    public bool HasSimilarSeriesCandidates => SimilarSeriesCandidates.Count > 0;

    public bool NoSimilarSeriesCandidates => HasScannedSimilarSeries && !HasSimilarSeriesCandidates;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoSimilarSeriesCandidates))]
    private bool _hasScannedSimilarSeries;

    public bool HasEmptyRowItems => EmptySeriesItems.Count > 0 || EmptyIssueItems.Count > 0;

    public int EmptyRowCount => EmptySeriesItems.Count + EmptyIssueItems.Count;

    [ObservableProperty]
    private bool _isRecentlyRemovedExpanded;

    [RelayCommand]
    private void ToggleRecentlyRemovedExpanded() => IsRecentlyRemovedExpanded = !IsRecentlyRemovedExpanded;

    [ObservableProperty]
    private int _libraryHealthChecked;

    [ObservableProperty]
    private int _libraryHealthMissingNow;

    [ObservableProperty]
    private int _libraryHealthConfirmedMissing;

    public bool HasConfirmedMissingItems => LibraryHealthConfirmedMissing > 0;

    [ObservableProperty]
    private int _libraryHealthConfirmedMissingThreshold = 2;

    [ObservableProperty]
    private string _libraryHealthLastVerifiedLabel = "Never";

    [ObservableProperty]
    private bool _isVerifyingLibraryHealth;

    [ObservableProperty]
    private ActivityJob? _currentLibraryHealthJob;

    private void RefreshLibraryHealth(PaperbunkrDbContext context)
    {
        LibraryHealthLastVerifiedLabel = context.GetOrCreateAppSettings().LastLibraryHealthVerifyUtc is { } lastVerified
            ? lastVerified.ToLocalTime().ToString("MMM d, yyyy h:mm tt")
            : "Never";

        var trackedIssues = context.Issues.Where(i => !i.IsPlaceholder && i.FilePath != null);
        LibraryHealthChecked = trackedIssues.Count();
        LibraryHealthMissingNow = trackedIssues.Count(i => i.FileIsMissing);
        LibraryHealthConfirmedMissing = trackedIssues.Count(i =>
            i.FileIsMissing && i.MissingVerificationCount >= _libraryHealth.ConfirmedMissingThreshold && !i.MissingAcknowledged);

        MissingFileItems.Clear();
        var missingIssues = trackedIssues.Where(i => i.FileIsMissing && !i.MissingAcknowledged).Include(i => i.Series).OrderBy(i => i.Series!.Name).ToList();
        var matches = FindMissingFileMatches(context, missingIssues);
        foreach (var issue in missingIssues)
        {
            int issueId = issue.Id;
            bool confirmedMissing = issue.MissingVerificationCount >= _libraryHealth.ConfirmedMissingThreshold;
            matches.TryGetValue(issueId, out var match);
            MissingFileItems.Add(new MissingFileRowViewModel(
                issueId,
                $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()}",
                onRelink: RelinkMissingFile,
                onRemove: _ => RemoveMissingFile(issueId),
                onDismiss: _ => DismissMissingFile(issueId),
                severity: confirmedMissing ? HealthSeverity.Error : HealthSeverity.Warning,
                severityLabel: confirmedMissing ? "Confirmed missing" : "Missing")
            {
                Match = match,
                OnRelinkToMatch = match is null ? null : RelinkMissingFileToMatch,
            });
        }

        OnPropertyChanged(nameof(ExactMissingFileMatchCount));
        OnPropertyChanged(nameof(HasExactMissingFileMatches));
        OnPropertyChanged(nameof(RelinkExactMatchesLabel));

        DismissedMissingFileItems.Clear();
        foreach (var issue in trackedIssues.Where(i => i.FileIsMissing && i.MissingAcknowledged).Include(i => i.Series).OrderBy(i => i.Series!.Name))
        {
            int issueId = issue.Id;
            DismissedMissingFileItems.Add(new MissingFileRowViewModel(
                issueId,
                $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()}",
                onRelink: RelinkMissingFile,
                onRemove: _ => RemoveMissingFile(issueId),
                onDismiss: _ => { },
                onRestore: _ => RestoreMissingFiles(new[] { issueId })));
        }

        var cutoff = DateTime.UtcNow.AddDays(-RecentlyRemovedRetentionDays);
        var stale = context.RemovedLibraryEntries.Where(e => e.RemovedAtUtc < cutoff);
        context.RemovedLibraryEntries.RemoveRange(stale);
        context.SaveChanges();

        RecentlyRemovedItems.Clear();
        foreach (var entry in context.RemovedLibraryEntries.OrderByDescending(e => e.RemovedAtUtc).ToList())
        {
            int entryId = entry.Id;
            string label = $"{entry.SeriesName} #{entry.Number ?? "?"}";
            RecentlyRemovedItems.Add(new RemovedLibraryEntryRowViewModel(entryId, label, entry.FilePath, entry.RemovedAtUtc, RestoreRemovedEntry));
        }

        EmptySeriesItems.Clear();
        foreach (var series in context.Series.Where(s => !s.EmptyRowAcknowledged && !s.Issues.Any()).OrderBy(s => s.Name).ToList())
        {
            int seriesId = series.Id;
            EmptySeriesItems.Add(new EmptySeriesRowViewModel(
                seriesId,
                series.Name,
                onRemove: () => RemoveEmptySeries(seriesId),
                onDismiss: () => DismissEmptySeries(seriesId)));
        }

        DismissedEmptySeriesItems.Clear();
        foreach (var series in context.Series.Where(s => s.EmptyRowAcknowledged && !s.Issues.Any()).OrderBy(s => s.Name).ToList())
        {
            int seriesId = series.Id;
            DismissedEmptySeriesItems.Add(new EmptySeriesRowViewModel(
                seriesId,
                series.Name,
                onRemove: () => RemoveEmptySeries(seriesId),
                onDismiss: () => { },
                onRestore: () => RestoreEmptyRows(new[] { seriesId }, Array.Empty<int>())));
        }

        EmptyIssueItems.Clear();
        foreach (var issue in trackedIssues.Where(i => i.IsContentEmpty && !i.EmptyRowAcknowledged).Include(i => i.Series).OrderBy(i => i.Series!.Name).ToList())
        {
            int issueId = issue.Id;
            EmptyIssueItems.Add(new MissingFileRowViewModel(
                issueId,
                $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()}",
                onRelink: RelinkEmptyIssue,
                onRemove: _ => RemoveEmptyIssue(issueId),
                onDismiss: _ => DismissEmptyIssue(issueId),
                severity: HealthSeverity.Error,
                severityLabel: "Unreadable"));
        }

        DismissedEmptyIssueItems.Clear();
        foreach (var issue in trackedIssues.Where(i => i.IsContentEmpty && i.EmptyRowAcknowledged).Include(i => i.Series).OrderBy(i => i.Series!.Name).ToList())
        {
            int issueId = issue.Id;
            DismissedEmptyIssueItems.Add(new MissingFileRowViewModel(
                issueId,
                $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()}",
                onRelink: RelinkEmptyIssue,
                onRemove: _ => RemoveEmptyIssue(issueId),
                onDismiss: _ => { },
                onRestore: _ => RestoreEmptyRows(Array.Empty<int>(), new[] { issueId })));
        }

        PageReportItems.Clear();
        var reports = context.PageReports
            .Where(r => !r.Acknowledged)
            .Include(r => r.Issue).ThenInclude(i => i!.Series)
            .OrderBy(r => r.Issue!.Series!.Name).ThenBy(r => r.IssueId).ThenBy(r => r.PageNumber)
            .ToList();
        foreach (var report in reports)
        {
            PageReportItems.Add(new PageReportRowViewModel(
                report.Id,
                report.IssueId,
                report.PageNumber,
                $"{report.Issue?.Series?.Name ?? "Unknown"} #{report.Issue?.EffectiveNumber() ?? "?"} \u00b7 page {report.PageNumber + 1}",
                report.Reason,
                onOpen: row => _openIssueAtPage(row.IssueId, row.PageNumber),
                onTagDeleted: TagReportedPageDeleted,
                onDismiss: DismissPageReport));
        }

        NotifyLibraryHealthCountsChanged();
    }

    private void TagReportedPageDeleted(PageReportRowViewModel row)
    {
        using (var context = _contextFactory())
        {
            IssuePageTagger.SetPageType(context, row.IssueId, row.PageNumber, PageType.Deleted);
            PageReportService.Acknowledge(context, row.ReportId);
        }

        RefreshLibraryHealthDeferred();
    }

    private void DismissPageReport(PageReportRowViewModel row)
    {
        using (var context = _contextFactory())
        {
            PageReportService.Acknowledge(context, row.ReportId);
        }

        RefreshLibraryHealthDeferred();
    }

    private void RefreshLibraryHealthDeferred() =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });

    private void NotifyLibraryHealthCountsChanged()
    {
        OnPropertyChanged(nameof(HasMissingFileItems));
        OnPropertyChanged(nameof(HasPageReportItems));
        OnPropertyChanged(nameof(HasRecentlyRemovedItems));
        OnPropertyChanged(nameof(HasSimilarSeriesCandidates));
        OnPropertyChanged(nameof(HasEmptyRowItems));
        OnPropertyChanged(nameof(EmptyRowCount));
        OnPropertyChanged(nameof(HasConfirmedMissingItems));
        OnPropertyChanged(nameof(HasDismissedMissingFileItems));
        OnPropertyChanged(nameof(DismissedEmptyRowCount));
        OnPropertyChanged(nameof(HasDismissedEmptyRowItems));
        OnPropertyChanged(nameof(CanExpandMissingFiles));
        OnPropertyChanged(nameof(CanExpandEmptyRows));
    }

    [RelayCommand]
    private async Task VerifyLibraryHealthNow()
    {
        if (IsVerifyingLibraryHealth)
        {
            return;
        }

        IsVerifyingLibraryHealth = true;
        using var job = _activity.StartJob(ActivityJobKind.LibraryVerify, "Verifying library files", startQueued: Services.HeavyJobLane.Shared.WouldWait);
        CurrentLibraryHealthJob = job.Job;
        try
        {
            using var laneSlot = Services.HeavyJobLane.Activate(await Services.HeavyJobLane.Shared.EnterAsync(userStarted: true, job.CancellationToken));
            job.Begin();
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                job.Report(p.Done, p.Total, $"{p.Done} / {p.Total} files");
            });
            var result = await _libraryHealth.VerifyAsync(progress, job.CancellationToken);

            using (var context = _contextFactory())
            {
                context.GetOrCreateAppSettings().LastLibraryHealthVerifyUtc = DateTime.UtcNow;
                context.SaveChanges();
            }

            string summary = result.MissingNow == 0 && result.ContentEmptyNow == 0
                ? $"Checked {result.Checked} issues - all files present and readable."
                : $"Checked {result.Checked} issues - {result.MissingNow} missing ({result.ConfirmedMissingCount} confirmed), {result.ContentEmptyNow} unreadable.";
            job.Succeed(summary, itemsProcessed: result.Checked);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            job.Fail("Library Health verify failed", ex: ex);
        }
        finally
        {
            IsVerifyingLibraryHealth = false;
            CurrentLibraryHealthJob = null;
            using var context = _contextFactory();
            RefreshLibraryHealth(context);
        }
    }

    private static Dictionary<int, MissingFileMatch> FindMissingFileMatches(PaperbunkrDbContext context, IReadOnlyCollection<Issue> missingIssues)
    {
        if (missingIssues.Count == 0)
        {
            return new Dictionary<int, MissingFileMatch>();
        }

        try
        {
            var present = context.Issues.AsNoTracking()
                .Where(i => !i.IsPlaceholder && !i.FileIsMissing && i.FilePath != null)
                .Include(i => i.Series)
                .ToList();
            return MissingFileMatchResolver.Find(missingIssues, present);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Library Health: relink suggestions failed ({ex.GetType().Name}: {ex.Message}).");
            return new Dictionary<int, MissingFileMatch>();
        }
    }

    public int ExactMissingFileMatchCount => MissingFileItems.Count(r => r.HasMatch && r.IsExactMatch);

    public bool HasExactMissingFileMatches => ExactMissingFileMatchCount > 0;

    public string RelinkExactMatchesLabel => ExactMissingFileMatchCount == 1 ? "Relink 1 exact match" : $"Relink {ExactMissingFileMatchCount:N0} exact matches";

    private TwoStepConfirm? _relinkExactMatchesConfirm;

    public TwoStepConfirm RelinkExactMatchesConfirm =>
        _relinkExactMatchesConfirm ??= new TwoStepConfirm(RelinkAllExactMatches, "Relink all exact matches", "Confirm relink?");

    private void RelinkMissingFileToMatch(MissingFileRowViewModel row)
    {
        if (row.Match is { } match)
        {
            RelinkToMatches(new[] { match });
        }
    }

    private void RelinkAllExactMatches() =>
        RelinkToMatches(MissingFileItems.Where(r => r.HasMatch && r.IsExactMatch).Select(r => r.Match!).ToList());

    private void RelinkToMatches(IReadOnlyCollection<MissingFileMatch> matches)
    {
        int relinked = 0;
        var relinkedIssues = new List<(int Id, string Path)>();
        using (var context = _contextFactory())
        {
            foreach (var match in matches)
            {
                if (MissingFileRelinker.RelinkToCandidate(context, match.MissingIssueId, match.CandidateIssueId))
                {
                    relinked++;
                    relinkedIssues.Add((match.MissingIssueId, match.CandidatePath));
                }
            }
        }

        foreach (var (id, path) in relinkedIssues)
        {
            try
            {
                new CoverThumbnailService(_contextFactory).TryGenerateThumbnail(id, path, force: true);
            }
            catch (Exception)
            {
            }
        }

        if (matches.Count > 1 || relinked == 0)
        {
            _showToast("Library Health", relinked == 0
                ? "Nothing was relinked: the matching entries are no longer there."
                : $"Relinked {relinked:N0} of {matches.Count:N0} missing issues.");
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    private async Task RelinkMissingFile(MissingFileRowViewModel row)
    {
        string? path = await _filePicker.PickOpenFileAsync("Locate the file", "cbz", "Comic Archive");
        if (path is null)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            var issue = context.Issues.Find(row.IssueId);
            if (issue is not null)
            {
                issue.FilePath = path;
                issue.FileIsMissing = false;
                issue.IsPlaceholder = false;
                issue.MissingVerificationCount = 0;
                issue.MissingAcknowledged = false;
                context.SaveChanges();
            }
        }

        using var refreshContext = _contextFactory();
        RefreshLibraryHealth(refreshContext);
    }

    private void RemoveMissingFile(int issueId)
    {
        using (var context = _contextFactory())
        {
            var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId);
            if (issue is not null)
            {
                RecordRemoval(context, issue);
                LibraryDeletionHelper.RemoveIssue(context, issue);
                context.SaveChanges();
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    internal void RestoreMissingFiles(IReadOnlyCollection<int> issueIds)
    {
        using (var context = _contextFactory())
        {
            foreach (var issue in context.Issues.Where(i => issueIds.Contains(i.Id)))
            {
                issue.MissingAcknowledged = false;
            }

            context.SaveChanges();
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    [RelayCommand]
    private void RestoreAllDismissedMissingFiles() =>
        RestoreMissingFiles(DismissedMissingFileItems.Select(r => r.IssueId).ToList());

    internal void RestoreEmptyRows(IReadOnlyCollection<int> seriesIds, IReadOnlyCollection<int> issueIds)
    {
        using (var context = _contextFactory())
        {
            foreach (var series in context.Series.Where(s => seriesIds.Contains(s.Id)))
            {
                series.EmptyRowAcknowledged = false;
            }

            foreach (var issue in context.Issues.Where(i => issueIds.Contains(i.Id)))
            {
                issue.EmptyRowAcknowledged = false;
            }

            context.SaveChanges();
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    [RelayCommand]
    private void RestoreAllDismissedEmptyRows() =>
        RestoreEmptyRows(
            DismissedEmptySeriesItems.Select(r => r.SeriesId).ToList(),
            DismissedEmptyIssueItems.Select(r => r.IssueId).ToList());

    private void DismissMissingFile(int issueId)
    {
        using (var context = _contextFactory())
        {
            var issue = context.Issues.Find(issueId);
            if (issue is not null)
            {
                issue.MissingAcknowledged = true;
                context.SaveChanges();
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    [RelayCommand]
    private void FindSimilarSeries()
    {
        LibraryHealthSections.SimilarSeries.IsOpen = true;
        SimilarSeriesCandidates.Clear();

        using var context = _contextFactory();
        var groups = context.Series
            .Select(s => new { s.Id, s.Name, IssueCount = s.Issues.Count })
            .AsEnumerable()
            .GroupBy(s => TitleNormalizer.StripDown(s.Name).ToLowerInvariant())
            .Where(g => g.Count() > 1);

        foreach (var group in groups)
        {
            var ordered = group.OrderByDescending(s => s.IssueCount).ThenBy(s => s.Id).ToList();
            var target = ordered[0];
            foreach (var source in ordered.Skip(1))
            {
                int targetId = target.Id;
                int sourceId = source.Id;
                SimilarSeriesCandidates.Add(new SeriesConflictRowViewModel(
                    source.Name,
                    target.Name,
                    similarity: 1.0,
                    onMerge: row => MergeSimilarSeries(sourceId, targetId, row),
                    onKeepSeparate: row => Avalonia.Threading.Dispatcher.UIThread.Post(() => SimilarSeriesCandidates.Remove(row))));
            }
        }

        HasScannedSimilarSeries = true;
        OnPropertyChanged(nameof(HasSimilarSeriesCandidates));
    }

    private void MergeSimilarSeries(int sourceId, int targetId, SeriesConflictRowViewModel row)
    {
        try
        {
            using var context = _contextFactory();
            var source = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == sourceId);
            var target = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == targetId);
            if (source is null || target is null)
            {
                return;
            }

            var identityBefore = ReadingListHealingCoordinator.Capture(context,
                context.Issues.Where(i => i.SeriesId == sourceId || i.SeriesId == targetId).Select(i => i.Id).ToList(),
                includeSeriesIssues: true);
            SeriesMergeHelper.MergeInto(context, source, target);
            context.SaveChanges();
            var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
            var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
            ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(_contextFactory, changed));
        }
        catch (DbUpdateException ex)
        {
            _showToast("Series merge failed", ex.InnerException?.Message ?? ex.Message);
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() => SimilarSeriesCandidates.Remove(row));
    }

    private void RemoveEmptySeries(int seriesId)
    {
        using (var context = _contextFactory())
        {
            var series = context.Series.Include(s => s.Issues).FirstOrDefault(s => s.Id == seriesId);
            if (series is not null && !series.Issues.Any())
            {
                context.Series.Remove(series);
                context.SaveChanges();
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    private void DismissEmptySeries(int seriesId)
    {
        using (var context = _contextFactory())
        {
            var series = context.Series.Find(seriesId);
            if (series is not null)
            {
                series.EmptyRowAcknowledged = true;
                context.SaveChanges();
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    private async Task RelinkEmptyIssue(MissingFileRowViewModel row)
    {
        string? path = await _filePicker.PickOpenFileAsync("Locate the file", "cbz", "Comic Archive");
        if (path is null)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            var issue = context.Issues.Find(row.IssueId);
            if (issue is not null)
            {
                issue.FilePath = path;
                issue.IsContentEmpty = false;
                issue.EmptyRowAcknowledged = false;
                context.SaveChanges();
            }
        }

        using var refreshContext = _contextFactory();
        RefreshLibraryHealth(refreshContext);
    }

    private void RemoveEmptyIssue(int issueId)
    {
        using (var context = _contextFactory())
        {
            var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId);
            if (issue is not null)
            {
                RecordRemoval(context, issue);
                LibraryDeletionHelper.RemoveIssue(context, issue);
                context.SaveChanges();
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    private void DismissEmptyIssue(int issueId)
    {
        using (var context = _contextFactory())
        {
            var issue = context.Issues.Find(issueId);
            if (issue is not null)
            {
                issue.EmptyRowAcknowledged = true;
                context.SaveChanges();
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }

    [RelayCommand]
    private void BulkDismissMissingFiles()
    {
        using (var context = _contextFactory())
        {
            var ids = MissingFileItems.Select(r => r.IssueId).ToList();
            foreach (var issue in context.Issues.Where(i => ids.Contains(i.Id)))
            {
                issue.MissingAcknowledged = true;
            }

            context.SaveChanges();
        }

        using var refreshContext = _contextFactory();
        RefreshLibraryHealth(refreshContext);
    }

    [RelayCommand]
    private async Task BulkRelinkMissingFiles()
    {
        if (MissingFileItems.Count == 0)
        {
            return;
        }

        string? folder = await _filePicker.PickFolderAsync("Locate the reorganized folder");
        if (folder is null || !Directory.Exists(folder))
        {
            return;
        }

        var byFileName = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key!, g => g.First(), StringComparer.OrdinalIgnoreCase);

        int total = MissingFileItems.Count;
        int relinked = 0;
        using (var context = _contextFactory())
        {
            foreach (int issueId in MissingFileItems.Select(r => r.IssueId).ToList())
            {
                var issue = context.Issues.Find(issueId);
                if (issue?.FilePath is null)
                {
                    continue;
                }

                if (byFileName.TryGetValue(Path.GetFileName(issue.FilePath), out string? matchPath))
                {
                    issue.FilePath = matchPath;
                    issue.FileIsMissing = false;
                    issue.IsPlaceholder = false;
                    issue.MissingVerificationCount = 0;
                    issue.MissingAcknowledged = false;
                    relinked++;
                }
            }

            context.SaveChanges();
        }

        string summary = relinked == 0
            ? $"No matching files found in that folder for {total} missing issue{(total == 1 ? "" : "s")}."
            : $"Relinked {relinked} of {total} missing issue{(total == 1 ? "" : "s")}.";
        _showToast("Library Health", summary);

        using var refreshContext = _contextFactory();
        RefreshLibraryHealth(refreshContext);
    }

    private static void RecordRemoval(PaperbunkrDbContext context, Issue issue)
    {
        context.RemovedLibraryEntries.Add(new RemovedLibraryEntry
        {
            SeriesName = issue.Series?.Name ?? "Unknown",
            SeriesId = issue.SeriesId,
            Number = issue.Number,
            Volume = issue.Volume,
            Title = issue.Title,
            FilePath = issue.FilePath,
            RemovedAtUtc = DateTime.UtcNow,
            Reason = RemovedLibraryEntryReason.MissingFileCleanup,
        });
    }

    [RelayCommand]
    private async Task OpenBulkRemoveConfirm()
    {
        List<Issue> eligible;
        using (var context = _contextFactory())
        {
            eligible = context.Issues.Include(i => i.Series)
                .Where(i => i.FileIsMissing && i.MissingVerificationCount >= _libraryHealth.ConfirmedMissingThreshold && !i.MissingAcknowledged)
                .OrderBy(i => i.Series!.Name)
                .ToList();
        }

        if (eligible.Count == 0)
        {
            return;
        }

        var preview = eligible
            .Select(issue => $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()} — {issue.FilePath}")
            .ToList();

        int answer = await _dialogService.ShowAsync(new ConfirmDialogRequest(
            Message: "Remove every confirmed-missing issue below? This cannot be undone directly, but each one is logged in Recently Removed for 30 days with a Restore option.",
            Items: preview,
            PrimaryLabel: "Confirm Remove All",
            IsDestructive: true));

        if (answer != 0)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            var toRemove = context.Issues
                .Where(i => i.FileIsMissing && i.MissingVerificationCount >= _libraryHealth.ConfirmedMissingThreshold && !i.MissingAcknowledged)
                .Include(i => i.Series)
                .ToList();

            foreach (var issue in toRemove)
            {
                RecordRemoval(context, issue);
                LibraryDeletionHelper.RemoveIssue(context, issue);
            }

            context.SaveChanges();
        }

        using var refreshContext = _contextFactory();
        RefreshLibraryHealth(refreshContext);
    }

    private void RestoreRemovedEntry(RemovedLibraryEntryRowViewModel row)
    {
        using (var context = _contextFactory())
        {
            var entry = context.RemovedLibraryEntries.Find(row.EntryId);
            if (entry is null)
            {
                return;
            }

            var series = (entry.SeriesId is int seriesId ? context.Series.Find(seriesId) : null)
                ?? context.Series.FirstOrDefault(s => s.Name == entry.SeriesName);
            if (series is null)
            {
                series = new Series { Name = entry.SeriesName };
                context.Series.Add(series);
            }

            context.Issues.Add(new Issue
            {
                Series = series,
                Number = entry.Number,
                Volume = entry.Volume,
                Title = entry.Title,
                FilePath = entry.FilePath,
                FileIsMissing = true,
                MissingVerificationCount = 0,
            });

            context.RemovedLibraryEntries.Remove(entry);
            context.SaveChanges();
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            using var refreshContext = _contextFactory();
            RefreshLibraryHealth(refreshContext);
        });
    }
}
