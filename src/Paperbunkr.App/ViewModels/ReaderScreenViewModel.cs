using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Services.Reader.Panels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using SkiaSharp;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel : ViewModelBase, IContextMenuProvider, ITransientScreen
{
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new ReaderPageContextMenuBuilder(this).Build(target);

    private const int MaxThumbnails = 200;

    private readonly Action _goBack;
    private int? _loadedIssueId;
    private int? _loadedSeriesId;

    private bool _reviewPromptShown;

    private readonly IReadingEventRecorder? _readingEventRecorder;
    private int _sessionStartPage;
    private int _sessionMaxPage;
    private bool _finishedEmittedThisSession;
    private int? _sessionSeriesId;
    private string? _sessionPublisher;
    private string? _sessionPrimaryGenre;

    private int? _activeReadingListId;

    private int? _activeStoryEventId;

    private ReadingQueue? _activeQueue;
    private IPageImageDecoder? _decoder;
    private int _currentPageIndex;
    private int _loadGeneration;
    private bool _isRightToLeft;

    private readonly Dictionary<int, IssuePage> _pageOverrides = new();

    private readonly HashSet<int> _bookmarkedPages = new();

    private static readonly TimeSpan PurgeInterval = TimeSpan.FromSeconds(30);
    private DispatcherTimer? _purgeTimer;

    private static readonly TimeSpan ClockRefreshInterval = TimeSpan.FromSeconds(60);
    private DispatcherTimer? _clockTimer;
    private DispatcherTimer? _perfTimer;

    private static readonly TimeSpan PositionSaveDebounce = TimeSpan.FromMilliseconds(500);
    private DispatcherTimer? _positionSaveTimer;
    private int? _pendingPositionSaveIssueId;
    private int _pendingPositionSaveIndex;

    private static readonly TimeSpan AutoScrollTickInterval = TimeSpan.FromMilliseconds(40);
    private DispatcherTimer? _autoScrollTimer;

    private bool _settingScrollOffsetFromAutoScroll;

    private readonly ITrackerAutoSyncService _trackerAutoSync;

    public ReaderScreenViewModel(Action goBack) : this(goBack, (IInputService?)null)
    {
    }

    public ReaderScreenViewModel(Action goBack, IInputService? input, IReadingEventRecorder? readingEventRecorder = null, ITrackerAutoSyncService? trackerAutoSync = null)
        : this(goBack, input, new BatteryStatusService(), readingEventRecorder, trackerAutoSync)
    {
    }

    public ReaderScreenViewModel(Action goBack, IInputService? input, IBatteryStatusService batteryStatusService, IReadingEventRecorder? readingEventRecorder = null, ITrackerAutoSyncService? trackerAutoSync = null)
    {
        _trackerAutoSync = trackerAutoSync ?? NoOpTrackerAutoSyncService.Instance;
        _goBack = goBack;
        Input = input ?? InputServiceLocator.Current;
        HookPinToInfoPanel();
        HookNotes();
        _batteryStatusService = batteryStatusService;
        _readingEventRecorder = readingEventRecorder;
        CoverBrush = SeriesCardSample.Gradient("#442a1c", "#c9803f");
        Thumbnails = new ObservableCollection<ReaderThumbnailSample>();
        Bookmarks = new ObservableCollection<IssueBookmarkSummary>();
    }

    public IInputService Input { get; }

    private readonly IBatteryStatusService _batteryStatusService;

    private ReaderProfileSelector.Context? _profile;

    private int? _sessionProfileId;

    public string GetShortcutHint(string actionId) => Input.ShortcutText(actionId) is { } text ? $"({text})" : string.Empty;

    public string RotateClockwiseHint => GetShortcutHint(InputActionIds.RotateClockwise);
    public string RotateCounterClockwiseHint => GetShortcutHint(InputActionIds.RotateCounterClockwise);
    public string AutoScrollHint => GetShortcutHint(InputActionIds.ToggleAutoScroll);
    public string ZoomInHint => GetShortcutHint(InputActionIds.ZoomIn);
    public string ZoomOutHint => GetShortcutHint(InputActionIds.ZoomOut);
    public string PageTurnLeftHint => GetShortcutHint(InputActionIds.PageTurnLeft);
    public string PageTurnRightHint => GetShortcutHint(InputActionIds.PageTurnRight);
    public string PreviousBookmarkHint => GetShortcutHint(InputActionIds.PreviousBookmark);
    public string NextBookmarkHint => GetShortcutHint(InputActionIds.NextBookmark);
    public string JumpBackHint => GetShortcutHint(InputActionIds.JumpBack);
    public string ReportBadPageHint => GetShortcutHint(InputActionIds.ReportBadPage);

    public void RefreshShortcutHints()
    {
        OnPropertyChanged(nameof(RotateClockwiseHint));
        OnPropertyChanged(nameof(RotateCounterClockwiseHint));
        OnPropertyChanged(nameof(AutoScrollHint));
        OnPropertyChanged(nameof(ZoomInHint));
        OnPropertyChanged(nameof(ZoomOutHint));
        OnPropertyChanged(nameof(PageTurnLeftHint));
        OnPropertyChanged(nameof(PageTurnRightHint));
        OnPropertyChanged(nameof(PreviousBookmarkHint));
        OnPropertyChanged(nameof(NextBookmarkHint));
        OnPropertyChanged(nameof(JumpBackHint));
        OnPropertyChanged(nameof(ReportBadPageHint));
    }

    public ObservableCollection<ReaderThumbnailSample> Thumbnails { get; }

    public ObservableCollection<IssueBookmarkSummary> Bookmarks { get; }

    [ObservableProperty]
    private bool _isCurrentPageBookmarked;

    public IBrush CoverBrush { get; private set; }
    public string BreadcrumbSeries { get; private set; } = string.Empty;
    public string IssueTitle { get; private set; } = string.Empty;
    public string ReadingModeLabel { get; private set; } = "Left to Right";
    public string PageLabel { get; private set; } = string.Empty;

    public string CounterCurrentPage { get; private set; } = string.Empty;
    public string CounterTotalPages { get; private set; } = string.Empty;
    public double ProgressFraction { get; private set; }

    [ObservableProperty]
    private ReadingMode _effectiveReadingMode;

    [ObservableProperty]
    private Bitmap? _currentPage;

    [ObservableProperty]
    private bool _perfOverlayVisible;

    [ObservableProperty]
    private string _perfOverlayText = string.Empty;

    [ObservableProperty]
    private Bitmap? _currentPageSecondary;

    [ObservableProperty]
    private PageLayoutMode _effectivePageLayoutMode = PageLayoutMode.Single;

    public bool IsDoublePageMode => EffectivePageLayoutMode == PageLayoutMode.Double;

    partial void OnEffectivePageLayoutModeChanged(PageLayoutMode value) => OnPropertyChanged(nameof(IsDoublePageMode));

    [ObservableProperty]
    private bool _highQualityPageDisplay = true;

    [ObservableProperty]
    private bool _extraMouseButtonsTurnPages = true;

    [ObservableProperty]
    private TapZoneLayout _pagedTapZoneLayout = TapZoneLayout.Default;

    [ObservableProperty]
    private TapZoneInvert _pagedTapZoneInvert = TapZoneInvert.None;

    [ObservableProperty]
    private TapZoneLayout _continuousTapZoneLayout = TapZoneLayout.Disabled;

    [ObservableProperty]
    private TapZoneInvert _continuousTapZoneInvert = TapZoneInvert.None;

    [ObservableProperty]
    private bool _tapZonesForMouse = true;

    public bool IsSpatialFlipped => _isRightToLeft;

    [ObservableProperty]
    private string? _errorMessage;

    private double _zoomLevel = 1.0;

    public double ZoomLevel
    {
        get => _zoomLevel;
        set
        {
            double clamped = Math.Clamp(value, Views.ZoomPanMath.MinZoom, Views.ZoomPanMath.MaxZoom);
            if (SetProperty(ref _zoomLevel, clamped))
            {
                OnPropertyChanged(nameof(ZoomSlider));

                if (clamped <= Views.ZoomPanMath.FitZoom)
                {
                    PanOffsetX = 0;
                    PanOffsetY = 0;
                }
            }
        }
    }

    [ObservableProperty]
    private double _panOffsetX;

    [ObservableProperty]
    private double _panOffsetY;

    [ObservableProperty]
    private double _scrollOffset;

    partial void OnScrollOffsetChanged(double value)
    {
        if (IsAutoScrolling && !_settingScrollOffsetFromAutoScroll)
        {
            StopAutoScroll();
        }
    }

    [ObservableProperty]
    private bool _isAutoScrolling;

    [ObservableProperty]
    private double _autoScrollSpeed = DefaultAutoScrollSpeed;

    private const double DefaultAutoScrollSpeed = 60;

    [ObservableProperty]
    private int _currentContinuousPageIndex = -1;

    public event Action<int>? ScrollToPageRequested;

    public event Action<Bitmap?, Bitmap?, bool>? ReflowTransitionRequested;

    public event Action<int>? CurrentPageIndexChanged;

    public event Action<Issue>? IssueOpened;

    public event Action<int, int>? CanvasResized;

    public void NotifyCanvasResized(int width, int height) => CanvasResized?.Invoke(width, height);

    public event Action<int>? ReviewPromptRequested;

    public Issue? LoadedIssue { get; private set; }

    public string? SharedElementKey => LoadedIssue is { } issue ? $"issue-cover:{issue.Id}" : null;

    public int CurrentPageIndex => _currentPageIndex;

    [RelayCommand]
    private Task SavePageAsPngAsync() => SavePageAsAsync(PageExportFormat.Png, "png", "PNG Image");

    [RelayCommand]
    private Task SavePageAsJpegAsync() => SavePageAsAsync(PageExportFormat.Jpeg, "jpg", "JPEG Image");

    private Task SavePageAsAsync(PageExportFormat format, string extension, string extensionLabel) =>
        SaveExportAsync(spread: false, format, extension, extensionLabel);

    partial void OnCurrentContinuousPageIndexChanged(int value)
    {
        if (!IsContinuousMode || value < 0 || PageCount <= 0)
        {
            return;
        }

        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        _currentPageIndex = value;
        UpdatePageLabelAndProgress();
        UpdateThumbnailSelection();
        if (_loadedIssueId is int viewedIssueId)
        {
            SessionClock.NotePageViewed(viewedIssueId, value);
        }

        if (_loadedIssueId is int issueId)
        {
            SchedulePositionSave(issueId, value);
        }

        EvaluateNextIssueStaging();
        Services.Reader.ReaderPerfStats.Current.RecordBoundaryHandlerMs(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    [ObservableProperty]
    private bool _isContinuousMode;

    partial void OnIsContinuousModeChanged(bool value)
    {
        if (value)
        {
            IsRailOpen = false;
        }
    }

    public IPageImageDecoder? Decoder => _decoder;

    [ObservableProperty]
    private int _pageCount;

    private const double DotStripTargetWidth = 280.0;
    private const double DotStripBaseWidth = 5.0;
    private const double DotStripBaseSpacing = 3.0;
    private const double DotStripActiveGrowRatio = 12.0 / DotStripBaseWidth;

    private bool DotStripNeedsShrink => PageCount > 0 &&
        PageCount * (DotStripBaseWidth + DotStripBaseSpacing) - DotStripBaseSpacing > DotStripTargetWidth;

    public double DotStripItemWidth => DotStripNeedsShrink
        ? Math.Max(DotStripTargetWidth / PageCount * (DotStripBaseWidth / (DotStripBaseWidth + DotStripBaseSpacing)), 1.0)
        : DotStripBaseWidth;

    public double DotStripActiveItemWidth => DotStripItemWidth * DotStripActiveGrowRatio;

    public double DotStripSpacing => DotStripNeedsShrink
        ? Math.Max(DotStripTargetWidth / PageCount * (DotStripBaseSpacing / (DotStripBaseWidth + DotStripBaseSpacing)), 0.5)
        : DotStripBaseSpacing;

    partial void OnPageCountChanged(int value)
    {
        OnPropertyChanged(nameof(DotStripItemWidth));
        OnPropertyChanged(nameof(DotStripActiveItemWidth));
        OnPropertyChanged(nameof(DotStripSpacing));
    }


    [ObservableProperty]
    private ImageFitMode _fitMode = ImageFitMode.FitWidth;

    public string FitModeLabel => FitMode switch
    {
        ImageFitMode.Fit => "Fit Page",
        ImageFitMode.FitWidth => "Fit Width",
        ImageFitMode.FitHeight => "Fit Height",
        ImageFitMode.BestFit => "Best Fit",
        _ => "Original",
    };

    partial void OnFitModeChanged(ImageFitMode value) => OnPropertyChanged(nameof(FitModeLabel));

    [ObservableProperty]
    private bool _autoRotate;

    [ObservableProperty]
    private int _manualRotationDegrees;

    [ObservableProperty]
    private int _pageRotationOverrideDegrees;

    private bool _resetZoomOnPageChange;

    private bool _skipDeletedPages = true;
    private bool _skipAdvertisementPages;

    [ObservableProperty]
    private double _mouseWheelSpeed = 2.0;

    [ObservableProperty]
    private PageTransitionStyle _pageTransitionStyle = PageTransitionStyle.None;

    [ObservableProperty]
    private int _pageTransitionDurationMs = 250;

    private double _brightnessGlobalDefault;
    private double _contrastGlobalDefault;
    private double _saturationGlobalDefault;
    private double _gammaGlobalDefault;

    private bool _suppressAdjustmentPersist;

    [ObservableProperty]
    private double _brightness;

    [ObservableProperty]
    private double _contrast;

    [ObservableProperty]
    private double _saturation;

    [ObservableProperty]
    private double _gamma;

    private static readonly IBrush DefaultCanvasBackgroundBrush = new ImmutableSolidColorBrush(Color.Parse("#0B0C0F"));

    [ObservableProperty]
    private IBrush _canvasBackgroundBrush = DefaultCanvasBackgroundBrush;

    [ObservableProperty]
    private double _pageMarginMultiplier = 1.0;

    [ObservableProperty]
    private bool _showPageShadow;

    [ObservableProperty]
    private ReaderPageFrameStyle _pageFrameStyle;

    private static IBrush ComputeCanvasBackgroundBrush(ImageBackgroundMode mode, string? colorName, string? textureId)
    {
        switch (mode)
        {
            case ImageBackgroundMode.Texture:
                try
                {
                    var bitmap = Services.Reader.ReaderBackgroundTextures.LoadBitmap(textureId);
                    var tile = new RelativeRect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height, RelativeUnit.Absolute);
                    return new ImageBrush(bitmap) { SourceRect = tile, DestinationRect = tile, Stretch = Stretch.None, TileMode = TileMode.Tile }.ToImmutable();
                }
                catch (Exception)
                {
                    return DefaultCanvasBackgroundBrush;
                }

            case ImageBackgroundMode.Color when !string.IsNullOrWhiteSpace(colorName) && Color.TryParse(colorName, out var color):
                return new ImmutableSolidColorBrush(color);

            default:
                return DefaultCanvasBackgroundBrush;
        }
    }

    public void RefreshDisplaySettings()
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var appSettings = context.GetOrCreateAppSettings();

        var series = _loadedSeriesId is int seriesId ? context.Series.Find(seriesId) : null;
        var issue = _loadedIssueId is int issueId ? context.Issues.Find(issueId) : null;
        _profile = ReaderProfileSelector.Resolve(context, series, appSettings, _sessionProfileId);
        var effective = _profile.Effective;
        NotifyProfileChanged();

        CanvasBackgroundBrush = ComputeCanvasBackgroundBrush(effective.ImageBackgroundMode, effective.BackgroundColor, effective.BackgroundTexture);
        SetAmbientActive(effective.ImageBackgroundMode == ImageBackgroundMode.Ambient);
        AmbientMotionEnabled = appSettings.ReaderAmbientMotion && effective.ImageBackgroundMode == ImageBackgroundMode.Ambient;
        BookLook = effective.ReaderBookLook;
        PageFrameStyle = appSettings.ReaderPageFrameStyle;
        ShowPageShadow = appSettings.ReaderPageFrameStyle == ReaderPageFrameStyle.SoftShadow && !IsContinuousMode;
        PageMarginMultiplier = effective.PageMarginEnabled ? 1.0 - effective.PageMarginPercentWidth : 1.0;
        _preOpenNextIssue = appSettings.PreOpenNextIssue;
        _readerMemoryLimitMb = appSettings.ReaderMemoryLimitMb;
        PagedTapZoneLayout = effective.PagedTapZoneLayout;
        PagedTapZoneInvert = effective.PagedTapZoneInvert;
        ContinuousTapZoneLayout = effective.ContinuousTapZoneLayout;
        ContinuousTapZoneInvert = effective.ContinuousTapZoneInvert;
        TapZonesForMouse = appSettings.TapZonesForMouse;
        ExtraMouseButtonsTurnPages = appSettings.ExtraMouseButtonsTurnPages;
        ApplyComfortSettings(appSettings, effective);
        if (!_preOpenNextIssue)
        {
            NextIssueStager?.Discard();
        }

        PageTransitionStyle = effective.PageTransitionStyle;
        PageTransitionDurationMs = effective.PageTransitionDurationMs;

        EffectivePageLayoutMode = ReaderProfileResolution.LayoutMode(_profile.SessionState, issue, series, effective);
        ApplyPanelSettings(appSettings, effective);
        ApplyImageQualityDefaults(issue, effective, pushIfChanged: true);
    }

    partial void OnBrightnessChanged(double value) => PersistAdjustmentOverride(_brightnessGlobalDefault, value, (issue, delta) => issue.BrightnessOverride = delta);

    partial void OnContrastChanged(double value) => PersistAdjustmentOverride(_contrastGlobalDefault, value, (issue, delta) => issue.ContrastOverride = delta);

    partial void OnSaturationChanged(double value) => PersistAdjustmentOverride(_saturationGlobalDefault, value, (issue, delta) => issue.SaturationOverride = delta);

    partial void OnGammaChanged(double value) => PersistAdjustmentOverride(_gammaGlobalDefault, value, (issue, delta) => issue.GammaOverride = delta);

    [RelayCommand]
    private void TogglePerfOverlay()
    {
        PerfOverlayVisible = !PerfOverlayVisible;
        PerfOverlayText = PerfOverlayVisible ? Services.Reader.ReaderPerfStats.Current.OverlayText() : string.Empty;
    }

    private void PersistAdjustmentOverride(double globalDefault, double effectiveValue, Action<Issue, float> apply)
    {
        if (_suppressAdjustmentPersist || _loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            apply(issue, (float)(effectiveValue - globalDefault));
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void ResetAdjustment()
    {
        _suppressAdjustmentPersist = true;
        Brightness = _brightnessGlobalDefault;
        Contrast = _contrastGlobalDefault;
        Saturation = _saturationGlobalDefault;
        Gamma = _gammaGlobalDefault;
        _suppressAdjustmentPersist = false;

        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            issue.BrightnessOverride = null;
            issue.ContrastOverride = null;
            issue.SaturationOverride = null;
            issue.GammaOverride = null;
            ResetImageQuality(issue);
            context.SaveChanges();
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    public Services.Sharing.RemoteReaderSource? RemoteReader { get; set; }

    public Services.AdDetection.IAdHashSeeder? PageAdSeeder { get; set; }

    public void LoadIssue(int issueId, int? readingListId = null, int? startPage = null, int? storyEventId = null, ReadingQueue? queue = null)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Include(i => i.Series).Include(i => i.MetadataProposals).FirstOrDefault(i => i.Id == issueId);
        if (issue?.Series is null)
        {
            return;
        }

        Load(issue, issue.Series, context, forcedStartPage: startPage, readingListId: readingListId, storyEventId: storyEventId, queue: queue);
        IssueOpened?.Invoke(issue);
    }

    public void EnsureIssueLoaded()
    {
        if (_loadedIssueId is not null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals).OrderBy(s => s.SortName ?? s.Name).FirstOrDefault();
        var issue = series?.Issues.OrderByNumber().FirstOrDefault();
        if (series is not null && issue is not null)
        {
            Load(issue, series, context);
        }
    }

    private void Load(Issue issue, Series series, PaperbunkrDbContext context, int? forcedStartPage = null, int? readingListId = null, int? storyEventId = null, ReadingQueue? queue = null)
    {
        System.Diagnostics.Debug.Assert(readingListId is null || storyEventId is null, "Reader opened with both a reading list and a story event anchor; the reading list wins.");
        FlushPendingPositionSave();

        EndReadingSession();

        int generation = ++_loadGeneration;

        if (_purgeTimer is null)
        {
            _purgeTimer = new DispatcherTimer { Interval = PurgeInterval };
            _purgeTimer.Tick += (_, _) => SKGraphics.PurgeResourceCache();
            _purgeTimer.Start();
        }

        if (_clockTimer is null)
        {
            _clockTimer = new DispatcherTimer { Interval = ClockRefreshInterval };
            _clockTimer.Tick += (_, _) => RefreshClockAndBattery();
            _clockTimer.Start();
        }

        if (_perfTimer is null)
        {
            _perfTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _perfTimer.Tick += (_, _) =>
            {
                if (PerfOverlayVisible)
                {
                    PerfOverlayText = Services.Reader.ReaderPerfStats.Current.OverlayText();
                }
            };
            _perfTimer.Start();
        }

        RefreshClockAndBattery();
        StartSessionTimer();

        _panelDetectionQueue?.SetCurrent(null);
        _decoder?.Dispose();
        _decoder = null;

        CurrentPage = null;
        _loadedIssueId = issue.Id;
        _loadedSeriesId = series.Id;

        LoadedIssue = issue;
        OnPropertyChanged(nameof(SharedElementKey));
        _activeReadingListId = readingListId;
        _activeStoryEventId = readingListId is null ? storyEventId : null;
        _activeQueue = queue is not null && queue.IssueIds.Contains(issue.Id) ? queue : null;
        _reviewPromptShown = false;
        DismissEndCard();
        ClearJumpBack();
        ClearSkippedPagesHint();
        CloseReportPicker();
        ClearPageReportChip();
        RefreshContextStrip(context, issue.Id, readingListId, _activeStoryEventId, _activeQueue);
        RefreshInfoPanel(context, issue, series);

        issue.OpenCount++;
        issue.OpenedTime = DateTime.UtcNow;

        _sessionStartPage = issue.LastPageRead ?? 0;
        _sessionMaxPage = _sessionStartPage;
        _keepReadState = issue.HasBeenRead() && series.ReadingStatus != ReadingStatus.ReReading;
        MarkIssueActiveTimeStart();
        _finishedEmittedThisSession = false;
        _sessionSeriesId = series.Id;
        _sessionPublisher = string.IsNullOrWhiteSpace(issue.Publisher) ? series.Publisher : issue.Publisher;
        _sessionPrimaryGenre = context.IssueTags
            .Where(t => t.IssueId == issue.Id && t.Field == IssueTagField.Genre)
            .Select(t => t.Value)
            .FirstOrDefault();
        _readingEventRecorder?.RecordOpened(ReadingItemType.Comic, issue.Id, series.Id, _sessionPublisher, _sessionPrimaryGenre);

        if (series.ReadingStatus is ReadingStatus.Unknown or ReadingStatus.Planned)
        {
            series.ReadingStatus = ReadingStatus.Reading;
        }

        context.SaveChanges();

        CoverBrush = SeriesCardSample.CoverBrushFor(series.Name);
        BreadcrumbSeries = $"Library / {series.Name} /";
        IssueTitle = string.IsNullOrWhiteSpace(issue.Title)
            ? $"Issue #{issue.EffectiveNumber()}"
            : $"Issue #{issue.EffectiveNumber()} — {issue.Title}";

        var appSettings = context.GetOrCreateAppSettings();
        _profile = ReaderProfileSelector.Resolve(context, series, appSettings, _sessionProfileId);
        var effective = _profile.Effective;
        _seriesProfileId = series.ReaderProfileId;
        OnPropertyChanged(nameof(HasSeriesProfile));
        RefreshProfiles();
        HighQualityPageDisplay = appSettings.HighQualityPageDisplay;
        MouseWheelSpeed = appSettings.MouseWheelSpeed;
        _resetZoomOnPageChange = appSettings.ResetZoomOnPageChange;
        _skipDeletedPages = appSettings.SkipDeletedPages;
        _skipAdvertisementPages = appSettings.SkipAdvertisementPages;
        _preOpenNextIssue = appSettings.PreOpenNextIssue;
        _readerMemoryLimitMb = appSettings.ReaderMemoryLimitMb;
        _autoHideChromeEnabled = effective.ReaderAutoHideChrome;
        ChromeHoverMode = effective.ReaderChromeHoverMode;
        ExtraMouseButtonsTurnPages = appSettings.ExtraMouseButtonsTurnPages;

        ShowChrome = false;
        UpdateReadingModeState(issue.ReadingModeOverride ?? series.ReadingMode, appSettings.ReverseRtlNavigation);

        ErrorMessage = null;
        ZoomLevel = 1.0;
        StopAutoScroll();
        ScrollOffset = 0;
        CurrentContinuousPageIndex = -1;
        ManualRotationDegrees = 0;
        FitMode = ReaderProfileResolution.FitMode(_profile.SessionState, issue, series, effective);
        AutoRotate = ReaderProfileResolution.AutoRotate(_profile.SessionState, issue, series, effective);
        ApplyAdjustmentDefaults(issue, effective);
        ApplyImageQualityDefaults(issue, effective, pushIfChanged: false);
        LoadCropOverrides(context, issue.Id);

        RefreshDisplaySettings();

        int pageCount = issue.PageCount is > 0 ? issue.PageCount.Value : 1;

        var stagedPipeline = NextIssueStager?.TryAdopt(issue.Id, issue.FilePath);

        if (!string.IsNullOrEmpty(issue.FilePath))
        {
            Services.Reader.ReaderPerfStats.Current.Reset();
            _decoder = stagedPipeline ?? Services.Reader.ReaderImagePipeline.TryOpen(issue.FilePath, appSettings.ReaderMemoryLimitMb);
            if (_decoder is null)
            {
                ErrorMessage = "Couldn't open this file — unsupported format or a damaged archive.";
            }
            else
            {
                pageCount = _decoder.PageCount > 0 ? _decoder.PageCount : pageCount;
                if (issue.PageCount != pageCount)
                {
                    issue.PageCount = pageCount;
                    context.SaveChanges();
                }
            }
        }
        else if (issue.RemoteSourceId is not null && RemoteReader is not null)
        {
            Services.Reader.ReaderPerfStats.Current.Reset();
            _decoder = RemoteReader.TryOpen(issue, appSettings.ReaderMemoryLimitMb);
            if (_decoder is null)
            {
                ErrorMessage = "Couldn't open this remote book - its page count isn't known yet. Refresh the remote library and try again.";
            }
            else
            {
                pageCount = _decoder.PageCount > 0 ? _decoder.PageCount : pageCount;
            }
        }
        else
        {
            ErrorMessage = "This issue has no file linked yet.";
        }

        PageCount = pageCount;
        OnPropertyChanged(nameof(Decoder));
        PushImageProcessing(refresh: false);

        if (forcedStartPage is int forced)
        {
            _currentPageIndex = Math.Clamp(forced, 0, pageCount - 1);
        }
        else
        {
            bool openLastPage = appSettings.OpenLastPage;
            _currentPageIndex = Math.Clamp(openLastPage ? issue.LastPageRead ?? 0 : 0, 0, pageCount - 1);
        }

        PageLabel = $"PAGE {_currentPageIndex + 1} / {pageCount}";
        CounterCurrentPage = (_currentPageIndex + 1).ToString(CultureInfo.InvariantCulture);
        CounterTotalPages = pageCount.ToString(CultureInfo.InvariantCulture);
        ProgressFraction = pageCount > 1 ? (double)_currentPageIndex / (pageCount - 1) : 0;

        Bookmarks.Clear();
        _bookmarkedPages.Clear();
        foreach (var bookmark in context.IssueBookmarks.Where(b => b.IssueId == issue.Id).OrderBy(b => b.PageNumber))
        {
            Bookmarks.Add(ToBookmarkSummary(bookmark));
            _bookmarkedPages.Add(bookmark.PageNumber);
        }

        IsCurrentPageBookmarked = _bookmarkedPages.Contains(_currentPageIndex);
        LoadNotes(context, issue.Id);

        _pageOverrides.Clear();
        foreach (var pageOverride in context.IssuePages.Where(p => p.IssueId == issue.Id))
        {
            _pageOverrides[pageOverride.PageNumber] = pageOverride;
        }

        RecomputeStoryEnd();
        PageRotationOverrideDegrees = _pageOverrides.TryGetValue(_currentPageIndex, out var currentOverride) ? currentOverride.RotationDegrees : 0;

        Thumbnails.Clear();
        int thumbnailCount = Math.Min(pageCount, MaxThumbnails);
        for (int page = 0; page < thumbnailCount; page++)
        {
            _pageOverrides.TryGetValue(page, out var pageOverride);
            Thumbnails.Add(new ReaderThumbnailSample
            {
                CoverBrush = CoverBrush, PageNumber = page + 1,
                IsSelected = page == _currentPageIndex,
                IsBookmarked = _bookmarkedPages.Contains(page),
                HasNote = _notedPages.Contains(page),
                PageType = pageOverride?.PageType ?? PageType.Story,
                IsRotated = (pageOverride?.RotationDegrees ?? 0) != 0,
                SpreadHint = pageOverride?.SpreadPosition ?? PageSpreadPosition.Default,
            });
        }

        OnPropertyChanged(nameof(CoverBrush));
        OnPropertyChanged(nameof(BreadcrumbSeries));
        OnPropertyChanged(nameof(IssueTitle));
        OnPropertyChanged(nameof(PageLabel));
        OnPropertyChanged(nameof(BookProgress));
        OnPropertyChanged(nameof(CounterCurrentPage));
        OnPropertyChanged(nameof(CounterTotalPages));
        OnPropertyChanged(nameof(ProgressFraction));

        RefreshCurrentPage();
        StartThumbnailGeneration(generation, thumbnailCount);
        EvaluateNextIssueStaging();

        if (IsContinuousMode)
        {
            ScrollToPageRequested?.Invoke(_currentPageIndex);
        }

        CurrentPageIndexChanged?.Invoke(_currentPageIndex);
        RefreshAmbientBackdrop();
    }

    private void UpdateReadingModeState(ReadingMode effectiveMode, bool reverseRtlNavigation)
    {
        _isRightToLeft = effectiveMode == ReadingMode.RightToLeft && reverseRtlNavigation;
        OnPropertyChanged(nameof(IsSpatialFlipped));
        IsContinuousMode = effectiveMode is ReadingMode.VerticalContinuous or ReadingMode.HorizontalContinuous
            or ReadingMode.HorizontalContinuousRightToLeft or ReadingMode.Webtoon;
        EffectiveReadingMode = effectiveMode;
        ReadingModeLabel = ReadingModeCatalog.LabelFor(effectiveMode);
        OnPropertyChanged(nameof(ReadingModeLabel));
    }

    [RelayCommand]
    private void ToggleReadingMode()
    {
        if (_loadedSeriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        bool oldRenderRtl = EffectiveReadingMode == ReadingMode.RightToLeft;
        var oldPrimary = CurrentPage;
        var oldSecondary = CurrentPageSecondary;

        series.ReadingMode = series.ReadingMode == ReadingMode.RightToLeft ? ReadingMode.LeftToRight : ReadingMode.RightToLeft;
        context.SaveChanges();

        var issue = _loadedIssueId is int issueId ? context.Issues.Find(issueId) : null;
        UpdateReadingModeState(issue?.ReadingModeOverride ?? series.ReadingMode, context.GetOrCreateAppSettings().ReverseRtlNavigation);

        if (CurrentPageSecondary is not null)
        {
            ReflowTransitionRequested?.Invoke(oldPrimary, oldSecondary, oldRenderRtl);
        }
    }

    [RelayCommand]
    private void ToggleDoublePageMode()
    {
        if (_loadedSeriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        bool oldRenderRtl = EffectiveReadingMode == ReadingMode.RightToLeft;
        var oldPrimary = CurrentPage;
        var oldSecondary = CurrentPageSecondary;

        series.PageLayoutMode = EffectivePageLayoutMode == PageLayoutMode.Double ? PageLayoutMode.Single : PageLayoutMode.Double;
        context.SaveChanges();

        var issue = _loadedIssueId is int issueId ? context.Issues.Find(issueId) : null;
        EffectivePageLayoutMode = issue?.PageLayoutModeOverride ?? series.PageLayoutMode ?? context.GetOrCreateAppSettings().DefaultPageLayoutMode;
        RefreshCurrentPage();

        ReflowTransitionRequested?.Invoke(oldPrimary, oldSecondary, oldRenderRtl);
    }

    [RelayCommand]
    private void SetReadingMode(ReadingMode mode)
    {
        if (_loadedSeriesId is not int seriesId || _loadedIssueId is not int issueId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
            if (series is null)
            {
                return;
            }

            series.ReadingMode = mode;
            context.SaveChanges();
        }

        LoadIssue(issueId);
    }

    [RelayCommand]
    private void SetFitMode(ImageFitMode mode)
    {
        FitMode = mode;
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            issue.PageFitModeOverride = mode;
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void ApplyFitModeToSeries()
    {
        if (_loadedSeriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            series.PageFitModeOverride = FitMode;
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void ApplyAutoRotateToSeries()
    {
        if (_loadedSeriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            series.AutoRotateOverride = AutoRotate;
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void ToggleAutoRotate()
    {
        AutoRotate = !AutoRotate;
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            issue.AutoRotateOverride = AutoRotate;
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void SetPageTransitionStyle(PageTransitionStyle style)
    {
        PageTransitionStyle = style;

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        context.GetOrCreateAppSettings().PageTransitionStyle = style;
        context.SaveChanges();
    }

    [RelayCommand]
    private void RotateClockwise() => ManualRotationDegrees = (ManualRotationDegrees + 90) % 360;

    [RelayCommand]
    private void RotateCounterClockwise() => ManualRotationDegrees = (ManualRotationDegrees + 270) % 360;

    [ObservableProperty]
    private bool _isFullscreen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNavigateClusterVisible), nameof(IsActionsClusterVisible), nameof(IsViewClusterVisible), nameof(IsPageTurnClusterVisible), nameof(IsContextStripVisible))]
    private bool _showChrome = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNavigateClusterVisible), nameof(IsContextStripVisible))]
    private bool _isNavigateClusterHovered;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActionsClusterVisible))]
    private bool _isActionsClusterHovered;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsViewClusterVisible))]
    private bool _isViewClusterHovered;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPageTurnClusterVisible))]
    private bool _isPageTurnClusterHovered;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContextStripVisible))]
    private bool _isContextStripHovered;

    public bool IsNavigateClusterVisible => ShowChrome || IsNavigateClusterHovered;
    public bool IsActionsClusterVisible => ShowChrome || IsActionsClusterHovered;
    public bool IsViewClusterVisible => ShowChrome || IsViewClusterHovered;
    public bool IsPageTurnClusterVisible => ShowChrome || IsPageTurnClusterHovered;

    [ObservableProperty]
    private bool _isDrawerOpen;

    [ObservableProperty]
    private bool _isRailOpen;

    [RelayCommand]
    private void ToggleRail() => IsRailOpen = !IsRailOpen;

    [ObservableProperty]
    private bool _isAdjustSectionExpanded;

    [RelayCommand]
    private void ToggleAdjustSection() => IsAdjustSectionExpanded = !IsAdjustSectionExpanded;

    [ObservableProperty]
    private string _currentTimeLabel = "";

    [ObservableProperty]
    private string? _batteryStatusLabel;

    [ObservableProperty]
    private bool _isViewClusterCollapsed;

    [ObservableProperty]
    private bool _bookmarkJustToggled;

    internal static readonly TimeSpan OverlayAutoHideDelay = TimeSpan.FromSeconds(4);
    private DispatcherTimer? _overlayAutoHideTimer;

    private bool _autoHideChromeEnabled = true;

    [ObservableProperty]
    private ReaderChromeHoverMode _chromeHoverMode = ReaderChromeHoverMode.PerCluster;

    private static readonly TimeSpan PbGlowPulseDuration = TimeSpan.FromMilliseconds(150);
    private DispatcherTimer? _bookmarkGlowTimer;

    [RelayCommand]
    private void ToggleFullscreen()
    {
        IsFullscreen = !IsFullscreen;
        ShowChrome = true;
        RestartOverlayAutoHideTimer();
    }

    [RelayCommand]
    private void ToggleDrawer() => IsDrawerOpen = !IsDrawerOpen;

    private static IssueBookmarkSummary ToBookmarkSummary(IssueBookmark bookmark) => new()
    {
        Id = bookmark.Id,
        PageNumber = bookmark.PageNumber,
        Label = bookmark.Label ?? $"Page {bookmark.PageNumber + 1}",
    };

    [RelayCommand]
    private void ToggleBookmark()
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        var existing = Bookmarks.FirstOrDefault(b => b.PageNumber == _currentPageIndex);
        if (existing is not null)
        {
            DeleteBookmark(existing);
            PulseBookmarkGlow();
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var bookmark = new IssueBookmark
        {
            IssueId = issueId,
            PageNumber = _currentPageIndex,
            Label = $"Page {_currentPageIndex + 1}",
            CreatedTime = DateTime.UtcNow,
        };
        context.IssueBookmarks.Add(bookmark);
        context.SaveChanges();

        var summary = ToBookmarkSummary(bookmark);
        int insertAt = 0;
        while (insertAt < Bookmarks.Count && Bookmarks[insertAt].PageNumber < summary.PageNumber)
        {
            insertAt++;
        }

        Bookmarks.Insert(insertAt, summary);
        _bookmarkedPages.Add(_currentPageIndex);
        IsCurrentPageBookmarked = true;
        SetThumbnailBookmarked(_currentPageIndex, true);
        PulseBookmarkGlow();
    }

    private void PulseBookmarkGlow()
    {
        BookmarkJustToggled = true;

        if (_bookmarkGlowTimer is null)
        {
            _bookmarkGlowTimer = new DispatcherTimer { Interval = PbGlowPulseDuration };
            _bookmarkGlowTimer.Tick += (_, _) =>
            {
                _bookmarkGlowTimer!.Stop();
                BookmarkJustToggled = false;
            };
        }

        _bookmarkGlowTimer.Stop();
        _bookmarkGlowTimer.Start();
    }

    [RelayCommand]
    private void DeleteBookmark(IssueBookmarkSummary? bookmark)
    {
        if (bookmark is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var row = context.IssueBookmarks.Find(bookmark.Id);
        if (row is not null)
        {
            context.IssueBookmarks.Remove(row);
            context.SaveChanges();
        }

        Bookmarks.Remove(bookmark);
        _bookmarkedPages.Remove(bookmark.PageNumber);
        if (bookmark.PageNumber == _currentPageIndex)
        {
            IsCurrentPageBookmarked = false;
        }

        SetThumbnailBookmarked(bookmark.PageNumber, false);
    }

    [RelayCommand]
    private void GoToBookmark(IssueBookmarkSummary? bookmark)
    {
        if (bookmark is not null)
        {
            JumpToPage(bookmark.PageNumber);
        }
    }

    [RelayCommand]
    private void BeginRenameBookmark(IssueBookmarkSummary? bookmark)
    {
        if (bookmark is null)
        {
            return;
        }

        bookmark.EditText = bookmark.Label;
        bookmark.IsEditing = true;
    }

    [RelayCommand]
    private void CommitRenameBookmark(IssueBookmarkSummary? bookmark)
    {
        if (bookmark is null)
        {
            return;
        }

        bookmark.IsEditing = false;
        string newLabel = string.IsNullOrWhiteSpace(bookmark.EditText) ? $"Page {bookmark.PageNumber + 1}" : bookmark.EditText.Trim();
        if (newLabel == bookmark.Label)
        {
            return;
        }

        bookmark.Label = newLabel;

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var row = context.IssueBookmarks.Find(bookmark.Id);
        if (row is not null)
        {
            row.Label = newLabel;
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void PreviousBookmark()
    {
        int? target = Bookmarks.Select(b => (int?)b.PageNumber).Where(p => p < _currentPageIndex).Max();
        if (target is int page)
        {
            JumpToPage(page);
        }
    }

    [RelayCommand]
    private void NextBookmark()
    {
        int? target = Bookmarks.Select(b => (int?)b.PageNumber).Where(p => p > _currentPageIndex).Min();
        if (target is int page)
        {
            JumpToPage(page);
        }
    }

    private void SetPageOverride(ReaderThumbnailSample? thumbnail, PageType? newType, int? newRotation, PageSpreadPosition? newSpread = null)
    {
        if (thumbnail is null || _loadedIssueId is not int issueId)
        {
            return;
        }

        int pageNumber = Thumbnails.IndexOf(thumbnail);
        if (pageNumber < 0)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var row = context.IssuePages.FirstOrDefault(p => p.IssueId == issueId && p.PageNumber == pageNumber);
        PageType previousType = row?.PageType ?? PageType.Story;
        PageType effectiveType = newType ?? row?.PageType ?? PageType.Story;
        int effectiveRotation = newRotation ?? row?.RotationDegrees ?? 0;
        PageSpreadPosition effectiveSpread = newSpread ?? row?.SpreadPosition ?? PageSpreadPosition.Default;

        if (effectiveType == PageType.Story && effectiveRotation == 0 && effectiveSpread == PageSpreadPosition.Default)
        {
            if (row is not null)
            {
                context.IssuePages.Remove(row);
                context.SaveChanges();
            }

            _pageOverrides.Remove(pageNumber);
        }
        else
        {
            if (row is null)
            {
                row = new IssuePage { IssueId = issueId, PageNumber = pageNumber };
                context.IssuePages.Add(row);
            }

            row.PageType = effectiveType;
            row.RotationDegrees = effectiveRotation;
            row.SpreadPosition = effectiveSpread == PageSpreadPosition.Default ? null : effectiveSpread;
            context.SaveChanges();
            _pageOverrides[pageNumber] = row;
        }

        RecomputeStoryEnd();
        NotifyAdSeeder(issueId, pageNumber, previousType, effectiveType);
        Thumbnails[pageNumber] = new ReaderThumbnailSample
        {
            CoverBrush = CoverBrush, PageNumber = pageNumber + 1,
            CoverImage = thumbnail.CoverImage,
            IsSelected = thumbnail.IsSelected,
            IsBookmarked = thumbnail.IsBookmarked,
            HasNote = thumbnail.HasNote,
            PageType = effectiveType,
            IsRotated = effectiveRotation != 0,
            SpreadHint = effectiveSpread,
        };

        if (pageNumber == _currentPageIndex)
        {
            PageRotationOverrideDegrees = effectiveRotation;
        }

        if (newSpread is not null)
        {
            RefreshCurrentPage();
        }

        if (newType is not null && effectiveType != PageType.Cover)
        {
            using var preferenceContext = PaperbunkrDb.CreateContext(includeRemote: true);
            var issue = preferenceContext.Issues.Find(issueId);
            if (issue?.PreferredCoverPageNumber == pageNumber)
            {
                issue.PreferredCoverPageNumber = null;
                preferenceContext.SaveChanges();
                if (!string.IsNullOrWhiteSpace(issue.FilePath)
                    && new CoverThumbnailService().TryGenerateThumbnail(issueId, issue.FilePath, issue.FileSize, force: true))
                {
                    CoverImageCache.InvalidateMemoryOnly(issueId.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
    }

    private void NotifyAdSeeder(int issueId, int pageNumber, PageType previous, PageType current)
    {
        if (PageAdSeeder is null || previous == current)
        {
            return;
        }

        if (current == PageType.Advertisement)
        {
            _ = PageAdSeeder.SeedAsync(issueId, pageNumber);
        }
        else if (previous == PageType.Advertisement)
        {
            _ = PageAdSeeder.UnseedAsync(issueId, pageNumber);
        }
    }

    [RelayCommand] private void SetPageTypeStory(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, PageType.Story, null);
    [RelayCommand]
    private void SetPageTypeCover(ReaderThumbnailSample? thumbnail)
    {
        if (thumbnail is null || _loadedIssueId is not int issueId)
        {
            return;
        }

        int pageNumber = Thumbnails.IndexOf(thumbnail);
        if (TryPromotePageToIssueCover(issueId, pageNumber))
        {
            SetPageOverride(thumbnail, PageType.Cover, null);
        }
    }

    [RelayCommand]
    private void SetCurrentPageAsIssueCover()
    {
        if (_loadedIssueId is int issueId && TryPromotePageToIssueCover(issueId, _currentPageIndex))
        {
            var thumbnail = Thumbnails.FirstOrDefault(t => t.PageNumber == _currentPageIndex + 1);
            if (thumbnail is not null)
            {
                SetPageOverride(thumbnail, PageType.Cover, null);
            }
        }
    }

    private static bool TryPromotePageToIssueCover(int issueId, int pageNumber)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        return issue is not null
            && !string.IsNullOrWhiteSpace(issue.FilePath)
            && new CoverThumbnailService().TrySetIssueCoverPage(issueId, issue.FilePath, pageNumber);
    }
    [RelayCommand] private void SetPageTypeAdvertisement(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, PageType.Advertisement, null);
    [RelayCommand] private void SetPageTypeDeleted(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, PageType.Deleted, null);

    [RelayCommand] private void SetSpreadPositionDefault(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, null, PageSpreadPosition.Default);
    [RelayCommand] private void SetSpreadPositionNear(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, null, PageSpreadPosition.Near);
    [RelayCommand] private void SetSpreadPositionFar(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, null, PageSpreadPosition.Far);

    [RelayCommand] private void SetPageRotation0(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, 0);
    [RelayCommand] private void SetPageRotation90(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, 90);
    [RelayCommand] private void SetPageRotation180(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, 180);
    [RelayCommand] private void SetPageRotation270(ReaderThumbnailSample? thumbnail) => SetPageOverride(thumbnail, null, 270);

    private void SetThumbnailBookmarked(int page, bool isBookmarked)
    {
        if (page < 0 || page >= Thumbnails.Count)
        {
            return;
        }

        var existing = Thumbnails[page];
        Thumbnails[page] = new ReaderThumbnailSample
        {
            CoverBrush = CoverBrush, PageNumber = page + 1, CoverImage = existing.CoverImage, IsSelected = existing.IsSelected, IsBookmarked = isBookmarked,
            PageType = existing.PageType, IsRotated = existing.IsRotated, SpreadHint = existing.SpreadHint, HasNote = existing.HasNote,
        };
    }

    [RelayCommand]
    private void ToggleAutoScroll()
    {
        if (!IsContinuousMode)
        {
            return;
        }

        if (IsAutoScrolling)
        {
            StopAutoScroll();
            return;
        }

        IsAutoScrolling = true;
        if (_autoScrollTimer is null)
        {
            _autoScrollTimer = new DispatcherTimer { Interval = AutoScrollTickInterval };
            _autoScrollTimer.Tick += OnAutoScrollTick;
        }

        _autoScrollTimer.Start();
    }

    private void StopAutoScroll()
    {
        _autoScrollTimer?.Stop();
        IsAutoScrolling = false;
    }

    internal void OnAutoScrollTick(object? sender, EventArgs e)
    {
        if (!IsContinuousMode)
        {
            StopAutoScroll();
            return;
        }

        double before = ScrollOffset;
        _settingScrollOffsetFromAutoScroll = true;
        ScrollOffset = before + (AutoScrollSpeed * AutoScrollTickInterval.TotalSeconds);
        _settingScrollOffsetFromAutoScroll = false;

        if (ScrollOffset <= before)
        {
            StopAutoScroll();
        }
    }

    public void NotifyCursorActivity()
    {
        ShowChrome = true;
        RestartOverlayAutoHideTimer();
        RefreshShortcutHints();
    }

    public void NotePointerActivity()
    {
        if (ShowChrome && _overlayAutoHideTimer is { IsEnabled: true })
        {
            RestartOverlayAutoHideTimer();
        }
    }

    private void RefreshClockAndBattery()
    {
        CurrentTimeLabel = DateTime.Now.ToString("t");
        BatteryStatusLabel = _batteryStatusService.GetStatus() is { } sample ? $"{sample.Percentage}%" : null;
    }

    [RelayCommand]
    private void ToggleChrome()
    {
        if (ShowChrome)
        {
            ShowChrome = false;
            _overlayAutoHideTimer?.Stop();
        }
        else
        {
            NotifyCursorActivity();
        }
    }

    private void RestartOverlayAutoHideTimer()
    {
        if (!_autoHideChromeEnabled)
        {
            _overlayAutoHideTimer?.Stop();
            return;
        }

        if (_overlayAutoHideTimer is null)
        {
            _overlayAutoHideTimer = new DispatcherTimer { Interval = OverlayAutoHideDelay };
            _overlayAutoHideTimer.Tick += (_, _) =>
            {
                _overlayAutoHideTimer!.Stop();
                ShowChrome = false;
            };
        }

        _overlayAutoHideTimer.Stop();
        _overlayAutoHideTimer.Start();
    }

    [RelayCommand]
    private void ResetZoom()
    {
        if (ZoomResetRequested is { } glide)
        {
            glide();
            return;
        }

        ZoomLevel = Views.ZoomPanMath.FitZoom;
    }

    public event Action<double>? ZoomStepRequested;

    public event Action? ZoomResetRequested;

    public double ZoomSlider
    {
        get => Views.ZoomPanMath.ZoomToSlider(_zoomLevel);
        set => ZoomLevel = Views.ZoomPanMath.SliderToZoom(value);
    }

    [RelayCommand]
    private void ZoomIn()
    {
        if (ZoomStepRequested is { } glide)
        {
            glide(Views.ZoomPanMath.KeyZoomFactor);
            return;
        }

        ZoomLevel *= Views.ZoomPanMath.KeyZoomFactor;
    }

    [RelayCommand]
    private void ZoomOut()
    {
        if (ZoomStepRequested is { } glide)
        {
            glide(1 / Views.ZoomPanMath.KeyZoomFactor);
            return;
        }

        ZoomLevel /= Views.ZoomPanMath.KeyZoomFactor;
    }

    private void StartThumbnailGeneration(int generation, int thumbnailCount)
    {
        var decoder = _decoder;
        if (decoder is null)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            for (int page = 0; page < thumbnailCount; page++)
            {
                if (generation != _loadGeneration)
                {
                    return;
                }

                Bitmap? thumb;
                try
                {
                    thumb = decoder.GetThumbnail(page);
                }
                catch
                {
                    thumb = null;
                }

                int capturedPage = page;
                Dispatcher.UIThread.Post(() =>
                {
                    if (generation != _loadGeneration || capturedPage >= Thumbnails.Count)
                    {
                        return;
                    }

                    var existing = Thumbnails[capturedPage];
                    Thumbnails[capturedPage] = new ReaderThumbnailSample
                    {
                        CoverBrush = CoverBrush, PageNumber = existing.PageNumber, CoverImage = thumb, IsSelected = existing.IsSelected, IsBookmarked = existing.IsBookmarked,
                        PageType = existing.PageType, IsRotated = existing.IsRotated, SpreadHint = existing.SpreadHint, HasNote = existing.HasNote,
                    };
                    if (capturedPage == _currentPageIndex)
                    {
                        RefreshAmbientBackdrop();
                    }
                });
            }
        });
    }

    private void RefreshCurrentPage()
    {
        CurrentPagePanels = null;
        if (IsContinuousMode || _decoder is null)
        {
            _panelDetectionQueue?.SetCurrent(null);
            CurrentPage = null;
            CurrentPageSecondary = null;
            return;
        }

        if (_decoder is Services.Reader.IReaderPageSource pipeline)
        {
            pipeline.SetViewportWidth(2560);
            pipeline.SetVirtualizationWindow(_currentPageIndex - 1, _currentPageIndex + 1);
        }

        try
        {
            CurrentPage = _decoder.GetPage(_currentPageIndex);
            ErrorMessage = null;
        }
        catch (Exception)
        {
            CurrentPage = null;
            CurrentPageSecondary = null;
            ErrorMessage = $"Couldn't decode page {_currentPageIndex + 1}.";
            return;
        }

        CurrentPageSecondary = TryDecodePairedPage(_currentPageIndex, CurrentPage.PixelSize);
        _panelDetectionQueue?.SetCurrent(new PagePanelDetectionKey(_loadedIssueId ?? 0, _currentPageIndex, PanelsRightToLeft));
        RequestPanels();
    }

    private bool DoublePagePairingActive => _decoder is not null && EffectivePageLayoutMode == PageLayoutMode.Double && !IsContinuousMode;

    private Bitmap? TryDecodePairedPage(int pageIndex, PixelSize primaryPixelSize)
    {
        if (!DoublePagePairingActive || pageIndex == 0 || pageIndex + 1 >= _decoder!.PageCount)
        {
            return null;
        }

        try
        {
            var secondary = _decoder.GetPage(pageIndex + 1);
            return SpreadLayoutMath.IsPairEligible(primaryPixelSize, secondary.PixelSize) ? secondary : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private bool ArePagesPaired(int primaryIndex)
    {
        if (!DoublePagePairingActive || primaryIndex <= 0 || primaryIndex + 1 >= _decoder!.PageCount)
        {
            return false;
        }

        try
        {
            var a = _decoder.GetPage(primaryIndex);
            var b = _decoder.GetPage(primaryIndex + 1);
            return SpreadLayoutMath.IsPairEligible(a.PixelSize, b.PixelSize);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void GoToPage(int pageIndex)
    {
        if (_decoder is null || _loadedIssueId is not int issueId)
        {
            return;
        }

        pageIndex = Math.Clamp(pageIndex, 0, PageCount - 1);
        if (pageIndex == _currentPageIndex)
        {
            return;
        }

        _currentPageIndex = pageIndex;
        DismissEndCard();
        ClearJumpBack();
        ClearSkippedPagesHint();
        UpdatePageLabelAndProgress();
        NoteSessionPage(_currentPageIndex);
        PageRotationOverrideDegrees = _pageOverrides.TryGetValue(_currentPageIndex, out var pageOverride) ? pageOverride.RotationDegrees : 0;

        if (_resetZoomOnPageChange)
        {
            ZoomLevel = 1.0;
        }

        UpdateThumbnailSelection();
        RefreshCurrentPage();

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        bool finishedAtStoryEnd = false;
        if (issue is not null)
        {
            finishedAtStoryEnd = WriteLastPageRead(issue, _currentPageIndex);
            context.SaveChanges();
        }

        TrackSessionProgress(_currentPageIndex, finishedAtStoryEnd);
        EvaluateNextIssueStaging();
    }

    private void TrackSessionProgress(int pageIndex, bool reachedStoryEnd = false)
    {
        if (pageIndex > _sessionMaxPage)
        {
            _sessionMaxPage = pageIndex;
        }

        if (!_finishedEmittedThisSession && PageCount > 0
            && (reachedStoryEnd
                || 100.0 * (pageIndex + 1) / PageCount >= Paperbunkr.Data.Metadata.IssueMetadataExtensions.ReadThresholdPercent))
        {
            EmitFinishedIfNeeded();
        }
    }

    private void EmitFinishedIfNeeded()
    {
        if (_finishedEmittedThisSession || _loadedIssueId is not int issueId)
        {
            return;
        }

        _finishedEmittedThisSession = true;
        int pages = _sessionMaxPage - _sessionStartPage;
        _readingEventRecorder?.RecordFinished(
            ReadingItemType.Comic, issueId, _sessionSeriesId, _sessionPublisher, _sessionPrimaryGenre,
            pages > 0 ? pages : null);

        if (_sessionSeriesId is int seriesId)
        {
            _ = _trackerAutoSync.OnIssueFinishedInReaderAsync(seriesId);
        }
    }

    private void EndReadingSession()
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        _readingEventRecorder?.UpdateSessionPages(ReadingItemType.Comic, issueId, _sessionMaxPage - _sessionStartPage, TakeIssueActiveSeconds());
    }

    private void UpdatePageLabelAndProgress()
    {
        PageLabel = $"PAGE {_currentPageIndex + 1} / {PageCount}";
        CounterCurrentPage = (_currentPageIndex + 1).ToString(CultureInfo.InvariantCulture);
        CounterTotalPages = PageCount.ToString(CultureInfo.InvariantCulture);
        ProgressFraction = PageCount > 1 ? (double)_currentPageIndex / (PageCount - 1) : 0;
        OnPropertyChanged(nameof(PageLabel));
        OnPropertyChanged(nameof(BookProgress));
        OnPropertyChanged(nameof(CounterCurrentPage));
        OnPropertyChanged(nameof(CounterTotalPages));
        OnPropertyChanged(nameof(ProgressFraction));
    }

    private void UpdateThumbnailSelection()
    {
        int thumbnailCount = Thumbnails.Count;
        for (int page = 0; page < thumbnailCount; page++)
        {
            var existing = Thumbnails[page];
            bool shouldBeSelected = page == _currentPageIndex;
            if (existing.IsSelected == shouldBeSelected)
            {
                continue;
            }

            Thumbnails[page] = new ReaderThumbnailSample
            {
                CoverBrush = CoverBrush, PageNumber = existing.PageNumber, CoverImage = existing.CoverImage, IsSelected = shouldBeSelected, IsBookmarked = existing.IsBookmarked,
                PageType = existing.PageType, IsRotated = existing.IsRotated, SpreadHint = existing.SpreadHint, HasNote = existing.HasNote,
            };
        }

        IsCurrentPageBookmarked = _bookmarkedPages.Contains(_currentPageIndex);
        CurrentPageIndexChanged?.Invoke(_currentPageIndex);
        RefreshAmbientBackdrop();
    }

    private void SchedulePositionSave(int issueId, int pageIndex)
    {
        if (_keepReadState && issueId == _loadedIssueId)
        {
            return;
        }

        _pendingPositionSaveIssueId = issueId;
        _pendingPositionSaveIndex = pageIndex;

        if (_positionSaveTimer is null)
        {
            _positionSaveTimer = new DispatcherTimer { Interval = PositionSaveDebounce };
            _positionSaveTimer.Tick += (_, _) => FlushPendingPositionSaveInBackground();
        }

        _positionSaveTimer.Stop();
        _positionSaveTimer.Start();
    }

    internal void FlushPendingPositionSave()
    {
        _positionSaveTimer?.Stop();
        if (_pendingPositionSaveIssueId is not int issueId)
        {
            return;
        }

        _pendingPositionSaveIssueId = null;
        int index = _pendingPositionSaveIndex;
        int value = ResolveLastPageReadToWrite(issueId, index, out bool finishedAtStoryEnd);

        long saveStarted = System.Diagnostics.Stopwatch.GetTimestamp();
        WritePosition(issueId, value, NextPositionSaveSequence());
        Services.Reader.ReaderPerfStats.Current.RecordPositionSaveMs(System.Diagnostics.Stopwatch.GetElapsedTime(saveStarted).TotalMilliseconds);

        if (issueId == _loadedIssueId)
        {
            TrackSessionProgress(index, finishedAtStoryEnd);
        }
    }

    private bool _positionSaveInFlight;

    internal bool PositionSaveInFlight => _positionSaveInFlight;
    private long _positionSaveSequence;
    private long _lastWrittenPositionSequence;
    private readonly object _positionWriteLock = new();

    internal Action<int, int>? PositionWriter { get; set; }

    private long NextPositionSaveSequence() => System.Threading.Interlocked.Increment(ref _positionSaveSequence);

    private int ResolveLastPageReadToWrite(int issueId, int pageIndex, out bool reachedStoryEnd)
    {
        reachedStoryEnd = false;
        if (issueId != _loadedIssueId)
        {
            return pageIndex;
        }

        reachedStoryEnd = PageCount > 1 && pageIndex == _storyEndIndex && _storyEndIndex < PageCount - 1;
        return reachedStoryEnd ? PageCount - 1 : pageIndex;
    }

    private void WritePosition(int issueId, int value, long sequence)
    {
        lock (_positionWriteLock)
        {
            if (sequence < _lastWrittenPositionSequence)
            {
                return;
            }

            _lastWrittenPositionSequence = sequence;
            if (PositionWriter is { } writer)
            {
                writer(issueId, value);
                return;
            }

            using var context = PaperbunkrDb.CreateContext(includeRemote: true);
            var issue = context.Issues.Find(issueId);
            if (issue is not null)
            {
                issue.LastPageRead = value;
                context.SaveChanges();
            }
        }
    }

    internal void FlushPendingPositionSaveInBackground()
    {
        _positionSaveTimer?.Stop();
        if (_positionSaveInFlight || _pendingPositionSaveIssueId is not int issueId)
        {
            return;
        }

        int index = _pendingPositionSaveIndex;
        _pendingPositionSaveIssueId = null;
        int value = ResolveLastPageReadToWrite(issueId, index, out bool finishedAtStoryEnd);
        long sequence = NextPositionSaveSequence();
        _positionSaveInFlight = true;

        _ = System.Threading.Tasks.Task.Run(() =>
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                WritePosition(issueId, value, sequence);
            }
            catch
            {
            }

            double ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Dispatcher.UIThread.Post(() => OnPositionSaveCompleted(issueId, index, finishedAtStoryEnd, ms));
        });
    }

    private void OnPositionSaveCompleted(int issueId, int index, bool finishedAtStoryEnd, double durationMs)
    {
        _positionSaveInFlight = false;
        Services.Reader.ReaderPerfStats.Current.RecordPositionSaveMs(durationMs);

        if (issueId == _loadedIssueId)
        {
            TrackSessionProgress(index, finishedAtStoryEnd);
        }

        if (_pendingPositionSaveIssueId is not null)
        {
            FlushPendingPositionSaveInBackground();
        }
    }

    [RelayCommand]
    private void SelectThumbnail(ReaderThumbnailSample? thumbnail)
    {
        if (thumbnail is null)
        {
            return;
        }

        int index = Thumbnails.IndexOf(thumbnail);
        if (index < 0)
        {
            return;
        }

        if (IsContinuousMode)
        {
            ScrollToPageRequested?.Invoke(index);
            return;
        }

        JumpToPage(index);
    }

    private PageSpreadPosition SpreadPositionAt(int index) =>
        _pageOverrides.TryGetValue(index, out var row) ? row.SpreadPosition ?? PageSpreadPosition.Default : PageSpreadPosition.Default;

    [RelayCommand]
    private void PreviousPage()
    {
        if (_currentPageIndex > 0)
        {
            int step = ArePagesPaired(_currentPageIndex - 2) ? 2 : 1;
            if (step == 2
                && SpreadPositionAt(_currentPageIndex - 1) == PageSpreadPosition.Near
                && SpreadPositionAt(_currentPageIndex - 2) != PageSpreadPosition.Far)
            {
                step = 1;
            }

            StepToPage(_currentPageIndex - step, forward: false);
            return;
        }

        TriggerChapterTransition(forward: false);
    }

    [RelayCommand]
    private void NextPage()
    {
        if (_decoder is not null && _currentPageIndex < _decoder.PageCount - 1)
        {
            int step = CurrentPageSecondary is not null ? 2 : 1;
            if (step == 2 && SpreadPositionAt(_currentPageIndex + 1) == PageSpreadPosition.Near)
            {
                step = 1;
            }

            StepToPage(_currentPageIndex + step, forward: true);
            return;
        }

        TriggerChapterTransition(forward: true);
    }

    [RelayCommand]
    private void GoLeft()
    {
        if (_isRightToLeft)
        {
            NextPage();
        }
        else
        {
            PreviousPage();
        }
    }

    [RelayCommand]
    private void GoRight()
    {
        if (_isRightToLeft)
        {
            PreviousPage();
        }
        else
        {
            NextPage();
        }
    }

    private void NavigateToAdjacentIssue(bool forward, bool bypassAutoNavigateSetting = false)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        if (!bypassAutoNavigateSetting && !context.GetOrCreateAppSettings().AutoNavigateComics)
        {
            return;
        }

        if (!TryResolveAdjacentIssue(context, forward, out _, out var toIssue))
        {
            return;
        }

        Load(toIssue, toIssue.Series!, context, forcedStartPage: forward ? 0 : int.MaxValue, readingListId: _activeReadingListId, storyEventId: _activeStoryEventId, queue: _activeQueue);
    }

    private bool TryResolveAdjacentIssue(PaperbunkrDbContext context, bool forward, out Issue fromIssue, out Issue toIssue)
    {
        fromIssue = null!;
        toIssue = null!;

        if (_loadedIssueId is not int currentIssueId)
        {
            return false;
        }

        var step = ReadingOrderResolver.ResolveNeighbour(context, currentIssueId, _loadedSeriesId, _activeReadingListId, forward, _activeStoryEventId, _activeQueue);
        if (step is null)
        {
            return false;
        }

        fromIssue = step.From;
        toIssue = step.To;
        return true;
    }

    [ObservableProperty]
    private ChapterTransitionState _chapterTransitionState = ChapterTransitionState.Hidden;

    [ObservableProperty]
    private string? _chapterTransitionFromLabel;

    [ObservableProperty]
    private string? _chapterTransitionToLabel;

    [ObservableProperty]
    private Bitmap? _chapterTransitionCoverImage;

    private static readonly TimeSpan ChapterTransitionHoldDelay = TimeSpan.FromMilliseconds(1200);

    private static readonly TimeSpan ManualChapterTransitionHoldDelay = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan ChapterTransitionLoadDeferDelay = TimeSpan.FromMilliseconds(50);

    private DispatcherTimer? _chapterTransitionHoldTimer;
    private DispatcherTimer? _chapterTransitionLoadDeferTimer;

    private bool _pendingChapterTransitionForward;
    private bool _chapterTransitionHoldShouldNavigate;

    private bool _pendingChapterTransitionOverscrollForward;
    private Issue? _pendingChapterTransitionFromIssue;
    private Issue? _pendingChapterTransitionToIssue;

    private bool _preOpenNextIssue = true;
    private int? _readerMemoryLimitMb;

    internal Services.Reader.NextIssueStager? NextIssueStager { get; set; }

    public void EnableNextIssueStaging() => NextIssueStager ??= new Services.Reader.NextIssueStager(
        (issueId, seriesId, readingListId, storyEventId, queue) => ResolveStagingTarget(issueId, seriesId, readingListId, storyEventId, queue));

    internal static Services.Reader.StagingTarget? ResolveStagingTarget(int currentIssueId, int? seriesId, int? readingListId, int? storyEventId) =>
        ResolveStagingTarget(currentIssueId, seriesId, readingListId, storyEventId, queue: null);

    internal static Services.Reader.StagingTarget? ResolveStagingTarget(int currentIssueId, int? seriesId, int? readingListId, int? storyEventId, ReadingQueue? queue)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var step = ReadingOrderResolver.ResolveNeighbour(context, currentIssueId, seriesId, readingListId, forward: true, storyEventId, queue);
        if (step is null)
        {
            return null;
        }

        var next = step.To;
        return new Services.Reader.StagingTarget(next.Id, next.FilePath, next.RemoteSourceId is not null, next.FileIsMissing);
    }

    private void EvaluateNextIssueStaging()
    {
        var stager = NextIssueStager;
        if (stager is null || _loadedIssueId is not int issueId || PageCount <= 0)
        {
            return;
        }

        if (!_preOpenNextIssue)
        {
            stager.Discard();
            return;
        }

        switch (Services.Reader.NextIssueStager.EvaluatePosition(_currentPageIndex, PageCount))
        {
            case Services.Reader.StagingAction.Ensure:
                int viewportWidth = (_decoder as Services.Reader.ReaderImagePipeline)?.ViewportWidth ?? int.MaxValue;
                stager.EnsureStaged(issueId, _loadedSeriesId, _activeReadingListId, _readerMemoryLimitMb, viewportWidth, _activeStoryEventId, _activeQueue);
                break;
            case Services.Reader.StagingAction.Discard:
                stager.Discard();
                break;
        }
    }

    private static readonly TimeSpan PageReportChipLifetime = TimeSpan.FromSeconds(6);

    [ObservableProperty]
    private bool _isReportPickerOpen;

    [ObservableProperty]
    private string? _reportPickerTitle;

    [ObservableProperty]
    private bool _hasPageReportChip;

    [ObservableProperty]
    private string? _pageReportChipLabel;

    private int _reportTargetPage;
    private PageReportUndo? _lastPageReportUndo;
    private DispatcherTimer? _pageReportChipTimer;

    [RelayCommand]
    private void ReportBadPage(ReaderThumbnailSample? thumbnail)
    {
        if (_loadedIssueId is null || PageCount <= 0)
        {
            return;
        }

        int page = thumbnail is not null ? Thumbnails.IndexOf(thumbnail) : _currentPageIndex;
        if (page < 0)
        {
            return;
        }

        _reportTargetPage = page;
        ReportPickerTitle = $"Report page {page + 1}";
        IsReportPickerOpen = true;
    }

    [RelayCommand]
    private void ReportPageReason(PageReportReason reason)
    {
        if (!IsReportPickerOpen || _loadedIssueId is not int issueId)
        {
            return;
        }

        int page = _reportTargetPage;
        CloseReportPicker();

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        _lastPageReportUndo = PageReportService.Upsert(context, issueId, page, reason);

        PageReportChipLabel = $"Reported page {page + 1}";
        HasPageReportChip = true;
        if (_pageReportChipTimer is null)
        {
            _pageReportChipTimer = new DispatcherTimer { Interval = PageReportChipLifetime };
            _pageReportChipTimer.Tick += OnPageReportChipExpired;
        }

        _pageReportChipTimer.Stop();
        _pageReportChipTimer.Start();
    }

    [RelayCommand]
    private void CancelReportPicker() => CloseReportPicker();

    [RelayCommand]
    private void UndoPageReport()
    {
        if (_lastPageReportUndo is { } undo)
        {
            using var context = PaperbunkrDb.CreateContext(includeRemote: true);
            PageReportService.Undo(context, undo);
        }

        ClearPageReportChip();
    }

    private void CloseReportPicker()
    {
        IsReportPickerOpen = false;
        ReportPickerTitle = null;
    }

    private void ClearPageReportChip()
    {
        _pageReportChipTimer?.Stop();
        _lastPageReportUndo = null;
        HasPageReportChip = false;
        PageReportChipLabel = null;
    }

    internal void OnPageReportChipExpired(object? sender, EventArgs e) => ClearPageReportChip();

    private int _storyEndIndex = -1;

    private bool _keepReadState;

    private void RecomputeStoryEnd()
    {
        int storyEnd = -1;
        for (int page = PageCount - 1; page >= 0; page--)
        {
            if (!(_pageOverrides.TryGetValue(page, out var row) && row.PageType is PageType.Advertisement or PageType.Deleted))
            {
                storyEnd = page;
                break;
            }
        }

        _storyEndIndex = storyEnd < 0 ? PageCount - 1 : storyEnd;
    }

    private bool WriteLastPageRead(Issue issue, int pageIndex)
    {
        if (_keepReadState)
        {
            return false;
        }

        bool reachedStoryEnd = PageCount > 1 && pageIndex == _storyEndIndex && _storyEndIndex < PageCount - 1;
        issue.LastPageRead = reachedStoryEnd ? PageCount - 1 : pageIndex;
        return reachedStoryEnd;
    }

    private static readonly TimeSpan SkippedPagesHintLifetime = TimeSpan.FromSeconds(3);

    [ObservableProperty]
    private bool _hasSkippedPagesHint;

    [ObservableProperty]
    private string? _skippedPagesHint;

    private DispatcherTimer? _skippedPagesHintTimer;

    private bool IsPageSkippable(int index) =>
        _pageOverrides.TryGetValue(index, out var row)
        && row.PageType switch
        {
            PageType.Deleted => _skipDeletedPages,
            PageType.Advertisement => _skipAdvertisementPages,
            _ => false,
        };

    private void StepToPage(int target, bool forward)
    {
        target = Math.Clamp(target, 0, Math.Max(PageCount - 1, 0));
        if (IsContinuousMode || !IsPageSkippable(target))
        {
            GoToPage(target);
            return;
        }

        int? landing = PageSkipStepper.Resolve(target, forward ? 1 : -1, PageCount, IsPageSkippable);
        if (landing is not int page)
        {
            TriggerChapterTransition(forward);
            return;
        }

        GoToPage(page);
        ShowSkippedPagesHint(Math.Abs(page - target));
    }

    private void ShowSkippedPagesHint(int skipped)
    {
        if (skipped <= 0)
        {
            return;
        }

        SkippedPagesHint = skipped == 1 ? "Skipped 1 page" : $"Skipped {skipped} pages";
        HasSkippedPagesHint = true;
        if (_skippedPagesHintTimer is null)
        {
            _skippedPagesHintTimer = new DispatcherTimer { Interval = SkippedPagesHintLifetime };
            _skippedPagesHintTimer.Tick += OnSkippedPagesHintExpired;
        }

        _skippedPagesHintTimer.Stop();
        _skippedPagesHintTimer.Start();
    }

    private void ClearSkippedPagesHint()
    {
        _skippedPagesHintTimer?.Stop();
        HasSkippedPagesHint = false;
        SkippedPagesHint = null;
    }

    internal void OnSkippedPagesHintExpired(object? sender, EventArgs e) => ClearSkippedPagesHint();

    internal const int JumpBackThreshold = 5;
    private static readonly TimeSpan JumpBackLifetime = TimeSpan.FromSeconds(6);

    [ObservableProperty]
    private bool _hasJumpBack;

    [ObservableProperty]
    private string? _jumpBackLabel;

    private int _jumpBackPage;
    private DispatcherTimer? _jumpBackTimer;

    private void JumpToPage(int target)
    {
        int from = _currentPageIndex;
        if (Math.Abs(target - from) > JumpBackThreshold)
        {
            GoToPage(target);
            SetJumpBack(from);
            return;
        }

        GoToPage(target);
    }

    private void SetJumpBack(int fromPage)
    {
        _jumpBackPage = fromPage;
        JumpBackLabel = $"Back to page {fromPage + 1}";
        HasJumpBack = true;
        if (_jumpBackTimer is null)
        {
            _jumpBackTimer = new DispatcherTimer { Interval = JumpBackLifetime };
            _jumpBackTimer.Tick += OnJumpBackExpired;
        }

        _jumpBackTimer.Stop();
        _jumpBackTimer.Start();
    }

    private void ClearJumpBack()
    {
        _jumpBackTimer?.Stop();
        HasJumpBack = false;
        JumpBackLabel = null;
    }

    internal void OnJumpBackExpired(object? sender, EventArgs e) => ClearJumpBack();

    [RelayCommand]
    private void JumpBack()
    {
        if (!HasJumpBack)
        {
            return;
        }

        int page = _jumpBackPage;
        GoToPage(page);
    }

    private static readonly TimeSpan ContextStripFlashDuration = TimeSpan.FromSeconds(4);

    [ObservableProperty]
    private string? _contextStripLabel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContextStripVisible))]
    private bool _hasContextStrip;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContextStripVisible))]
    private bool _isContextStripFlashing;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContextStripPreviousCommand))]
    private bool _canContextStripPrevious;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContextStripNextCommand))]
    private bool _canContextStripNext;

    public bool IsContextStripVisible => HasContextStrip && (ShowChrome || IsNavigateClusterHovered || IsContextStripHovered || IsContextStripFlashing);

    private int? _contextStripPreviousIssueId;
    private int? _contextStripNextIssueId;
    private DispatcherTimer? _contextStripFlashTimer;

    private void RefreshContextStrip(PaperbunkrDbContext context, int issueId, int? readingListId, int? storyEventId, ReadingQueue? queue = null)
    {
        var strip = ReadingOrderResolver.ResolveContext(context, issueId, readingListId, storyEventId, queue);
        _contextStripPreviousIssueId = strip?.PrevIssueId;
        _contextStripNextIssueId = strip?.NextIssueId;
        CanContextStripPrevious = strip?.PrevIssueId is not null;
        CanContextStripNext = strip?.NextIssueId is not null;
        ContextStripLabel = strip is null ? null : $"{strip.Label} \u00b7 {strip.Position} of {strip.Total}";
        HasContextStrip = strip is not null;

        _contextStripFlashTimer?.Stop();
        IsContextStripFlashing = false;
        if (strip is not null)
        {
            IsContextStripFlashing = true;
            if (_contextStripFlashTimer is null)
            {
                _contextStripFlashTimer = new DispatcherTimer { Interval = ContextStripFlashDuration };
                _contextStripFlashTimer.Tick += OnContextStripFlashTick;
            }

            _contextStripFlashTimer.Start();
        }
    }

    internal void OnContextStripFlashTick(object? sender, EventArgs e)
    {
        _contextStripFlashTimer?.Stop();
        IsContextStripFlashing = false;
    }

    [RelayCommand(CanExecute = nameof(CanContextStripPrevious))]
    private void ContextStripPrevious()
    {
        if (_contextStripPreviousIssueId is int id)
        {
            LoadIssue(id, _activeReadingListId, storyEventId: _activeStoryEventId, queue: _activeQueue);
        }
    }

    [RelayCommand(CanExecute = nameof(CanContextStripNext))]
    private void ContextStripNext()
    {
        if (_contextStripNextIssueId is int id)
        {
            LoadIssue(id, _activeReadingListId, storyEventId: _activeStoryEventId, queue: _activeQueue);
        }
    }

    private static readonly TimeSpan EndCardCountdownTick = TimeSpan.FromSeconds(1);
    private const int EndCardCountdownSeconds = 5;

    [ObservableProperty]
    private string _endCardFinishedLabel = string.Empty;

    [ObservableProperty]
    private bool _endCardHasNext;

    [ObservableProperty]
    private string _endCardNextLabel = string.Empty;

    [ObservableProperty]
    private string? _endCardSourceLabel;

    [ObservableProperty]
    private Bitmap? _endCardCoverImage;

    [ObservableProperty]
    private string? _endCardCountdownText;

    [ObservableProperty]
    private bool _endCardMarkedRead;

    private DispatcherTimer? _endCardCountdownTimer;
    private int _endCardSecondsLeft;

    private void ShowEndCard()
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        bool autoNavigate = context.GetOrCreateAppSettings().AutoNavigateComics;
        var current = context.Issues.Find(issueId);
        var step = ReadingOrderResolver.ResolveNeighbour(context, issueId, _loadedSeriesId, _activeReadingListId, forward: true, _activeStoryEventId, _activeQueue);

        EndCardFinishedLabel = $"Finished \u00b7 #{current?.EffectiveNumber() ?? "?"}";
        EndCardHasNext = step is not null;
        EndCardNextLabel = step is null ? "That's the last issue" : $"#{step.To.EffectiveNumber() ?? "?"}";
        EndCardSourceLabel = step is null ? null : $"{step.SourceLabel} \u00b7 {step.ToPosition} of {step.Total}";
        EndCardCoverImage = step is null ? null : CoverImageCache.Get(step.To.Id, step.To.FilePath, step.To.FileSize);
        EndCardMarkedRead = false;

        if (step is null || !autoNavigate)
        {
            MaybePromptReviewOnFinish();
        }

        ChapterTransitionState = ChapterTransitionState.EndCard;

        if (step is not null && autoNavigate)
        {
            StartEndCardCountdown();
        }
    }

    private void StartEndCardCountdown()
    {
        _endCardSecondsLeft = EndCardCountdownSeconds;
        EndCardCountdownText = $"Auto in {_endCardSecondsLeft}s \u00b7 any key cancels";
        if (_endCardCountdownTimer is null)
        {
            _endCardCountdownTimer = new DispatcherTimer { Interval = EndCardCountdownTick };
            _endCardCountdownTimer.Tick += OnEndCardCountdownTick;
        }

        _endCardCountdownTimer.Stop();
        _endCardCountdownTimer.Start();
    }

    internal void OnEndCardCountdownTick(object? sender, EventArgs e)
    {
        if (ChapterTransitionState != ChapterTransitionState.EndCard || EndCardCountdownText is null)
        {
            _endCardCountdownTimer?.Stop();
            return;
        }

        _endCardSecondsLeft--;
        if (_endCardSecondsLeft <= 0)
        {
            EndCardContinue();
            return;
        }

        EndCardCountdownText = $"Auto in {_endCardSecondsLeft}s \u00b7 any key cancels";
    }

    public void CancelEndCardCountdown()
    {
        _endCardCountdownTimer?.Stop();
        EndCardCountdownText = null;
    }

    [RelayCommand]
    private void DismissEndCard()
    {
        if (ChapterTransitionState != ChapterTransitionState.EndCard)
        {
            return;
        }

        CancelEndCardCountdown();
        ChapterTransitionState = ChapterTransitionState.Hidden;
    }

    [RelayCommand]
    private void EndCardContinue()
    {
        if (ChapterTransitionState != ChapterTransitionState.EndCard || !EndCardHasNext)
        {
            return;
        }

        CancelEndCardCountdown();
        ChapterTransitionState = ChapterTransitionState.Hidden;
        NavigateToAdjacentIssue(forward: true, bypassAutoNavigateSetting: true);
    }

    [RelayCommand]
    private void EndCardMarkRead()
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            IssueReadStateResolver.MarkAsRead(issue);
            context.SaveChanges();
        }

        EmitFinishedIfNeeded();
        EndCardMarkedRead = true;
    }

    [RelayCommand]
    private void EndCardRate()
    {
        if (_loadedIssueId is int issueId)
        {
            ReviewPromptRequested?.Invoke(issueId);
        }
    }

    private void TriggerChapterTransition(bool forward)
    {
        if (forward)
        {
            if (ChapterTransitionState == ChapterTransitionState.EndCard)
            {
                if (EndCardHasNext)
                {
                    EndCardContinue();
                }

                return;
            }

            if (ChapterTransitionState == ChapterTransitionState.Hidden)
            {
                ShowEndCard();
            }

            return;
        }

        if (ChapterTransitionState != ChapterTransitionState.Hidden)
        {
            return;
        }

        if (!TryGetAdjacentIssuePreview(forward, bypassAutoNavigateSetting: false, out var fromIssue, out var toIssue))
        {
            if (forward)
            {
                MaybePromptReviewOnFinish();
            }

            return;
        }

        ShowChapterTransitionCard(fromIssue, toIssue);
        _pendingChapterTransitionForward = forward;
        _chapterTransitionHoldShouldNavigate = true;
        StartChapterTransitionAutoHide(ChapterTransitionHoldDelay);
    }

    [RelayCommand]
    private void ChapterBoundaryOverscroll(bool forward)
    {
        if (ChapterTransitionState != ChapterTransitionState.Hidden)
        {
            return;
        }

        if (!TryGetAdjacentIssuePreview(forward, bypassAutoNavigateSetting: false, out var fromIssue, out var toIssue))
        {
            if (forward)
            {
                MaybePromptReviewOnFinish();
            }

            return;
        }

        ChapterTransitionState = ChapterTransitionState.Loading;
        _pendingChapterTransitionOverscrollForward = forward;
        _pendingChapterTransitionFromIssue = fromIssue;
        _pendingChapterTransitionToIssue = toIssue;

        if (_chapterTransitionLoadDeferTimer is null)
        {
            _chapterTransitionLoadDeferTimer = new DispatcherTimer { Interval = ChapterTransitionLoadDeferDelay };
            _chapterTransitionLoadDeferTimer.Tick += OnChapterTransitionLoadDeferTick;
        }

        _chapterTransitionLoadDeferTimer.Stop();
        _chapterTransitionLoadDeferTimer.Start();
    }

    internal void OnChapterTransitionLoadDeferTick(object? sender, EventArgs e)
    {
        _chapterTransitionLoadDeferTimer!.Stop();
        bool forward = _pendingChapterTransitionOverscrollForward;
        var fromIssue = _pendingChapterTransitionFromIssue!;
        var toIssue = _pendingChapterTransitionToIssue!;
        NavigateToAdjacentIssue(forward);
        ShowChapterTransitionCard(fromIssue, toIssue);
        _chapterTransitionHoldShouldNavigate = false;
        StartChapterTransitionAutoHide(ChapterTransitionHoldDelay);
    }

    [RelayCommand]
    private void NextChapter() => JumpChapterExplicitly(forward: true);

    [RelayCommand]
    private void PreviousChapter() => JumpChapterExplicitly(forward: false);

    private void JumpChapterExplicitly(bool forward)
    {
        if (ChapterTransitionState != ChapterTransitionState.Hidden)
        {
            return;
        }

        if (!TryGetAdjacentIssuePreview(forward, bypassAutoNavigateSetting: true, out var fromIssue, out var toIssue))
        {
            return;
        }

        NavigateToAdjacentIssue(forward, bypassAutoNavigateSetting: true);
        ShowChapterTransitionCard(fromIssue, toIssue);
        _chapterTransitionHoldShouldNavigate = false;
        StartChapterTransitionAutoHide(ManualChapterTransitionHoldDelay);
    }

    private void ShowChapterTransitionCard(Issue fromIssue, Issue toIssue)
    {
        ChapterTransitionFromLabel = $"#{fromIssue.EffectiveNumber() ?? "?"}";
        ChapterTransitionToLabel = $"#{toIssue.EffectiveNumber() ?? "?"}";
        ChapterTransitionCoverImage = CoverImageCache.Get(toIssue.Id, toIssue.FilePath, toIssue.FileSize);
        ChapterTransitionState = ChapterTransitionState.Card;
    }

    private void StartChapterTransitionAutoHide(TimeSpan delay)
    {
        if (_chapterTransitionHoldTimer is null)
        {
            _chapterTransitionHoldTimer = new DispatcherTimer();
            _chapterTransitionHoldTimer.Tick += OnChapterTransitionHoldTick;
        }

        _chapterTransitionHoldTimer.Stop();
        _chapterTransitionHoldTimer.Interval = delay;
        _chapterTransitionHoldTimer.Start();
    }

    internal void OnChapterTransitionHoldTick(object? sender, EventArgs e)
    {
        _chapterTransitionHoldTimer!.Stop();
        ChapterTransitionState = ChapterTransitionState.Hidden;
        if (_chapterTransitionHoldShouldNavigate)
        {
            _chapterTransitionHoldShouldNavigate = false;
            NavigateToAdjacentIssue(_pendingChapterTransitionForward);
        }
    }

    private bool TryGetAdjacentIssuePreview(bool forward, bool bypassAutoNavigateSetting, out Issue fromIssue, out Issue toIssue)
    {
        fromIssue = null!;
        toIssue = null!;

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        if (!bypassAutoNavigateSetting && !context.GetOrCreateAppSettings().AutoNavigateComics)
        {
            return false;
        }

        return TryResolveAdjacentIssue(context, forward, out fromIssue, out toIssue);
    }

    private void MaybePromptReviewOnFinish()
    {
        EmitFinishedIfNeeded();

        if (_reviewPromptShown || _loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        if (!context.GetOrCreateAppSettings().PromptReviewOnFinish)
        {
            return;
        }

        _reviewPromptShown = true;
        ReviewPromptRequested?.Invoke(issueId);
    }

    [RelayCommand]
    private void GoBack()
    {
        if (IsFullscreen)
        {
            IsFullscreen = false;
            _overlayAutoHideTimer?.Stop();
            ShowChrome = false;
        }

        StopAutoScroll();
        _clockTimer?.Stop();
        FlushPendingPositionSave();
        NextIssueStager?.Discard();
        EndReadingSession();
        ClearSessionProfile();
        EndComfortVisit();
        ClearPin();
        _goBack();
    }
}
