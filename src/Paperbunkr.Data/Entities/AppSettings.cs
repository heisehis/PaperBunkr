namespace Paperbunkr.Data.Entities;

public class AppSettings
{
    public int Id { get; set; } = 1;

    public bool EventMapLaneRailWide { get; set; }

    public bool EventMapInspectorDocked { get; set; }

    public bool EventMapRelayPacked { get; set; } = true;

    public bool EventMapProgressLine { get; set; } = true;

    public bool EventMapShowMissing { get; set; }

    public string ActiveThemeKey { get; set; } = "default";

    public bool TrueBlackDark { get; set; }

    public bool MatrixRainEnabled { get; set; } = true;

    public ThemeAutoMode ThemeAutoMode { get; set; } = ThemeAutoMode.Off;

    public string? LastLightThemeKey { get; set; }

    public string? LastDarkThemeKey { get; set; }

    public int ThemeScheduledDarkHour { get; set; } = 20;

    public int ThemeScheduledLightHour { get; set; } = 7;

    public int? TrueBlackAutoHour { get; set; }

    public string? AccentOverrideHex { get; set; }

    public string? SelectedFontFamily { get; set; }

    public bool ReducedMotion { get; set; }

    public MotionPreferenceMode MotionPreference { get; set; } = MotionPreferenceMode.System;

    public bool OpenLastPage { get; set; } = true;

    public bool AutoNavigateComics { get; set; } = true;

    public string? BackupLocation { get; set; }

    public int BackupsToKeep { get; set; } = 5;

    public bool ReverseRtlNavigation { get; set; } = true;

    public bool HighQualityPageDisplay { get; set; } = true;

    public bool ReaderAutoHideChrome { get; set; } = true;

    public bool ReaderAmbientMotion { get; set; }

    public bool ReaderBookLook { get; set; } = true;

    public ReaderChromeHoverMode ReaderChromeHoverMode { get; set; } = ReaderChromeHoverMode.PerCluster;

    public bool ResetZoomOnPageChange { get; set; }

    public bool SkipDeletedPages { get; set; } = true;

    public bool SkipAdvertisementPages { get; set; }

    public bool PreOpenNextIssue { get; set; } = true;

    public TapZoneLayout PagedTapZoneLayout { get; set; } = TapZoneLayout.Default;

    public TapZoneInvert PagedTapZoneInvert { get; set; } = TapZoneInvert.None;

    public TapZoneLayout ContinuousTapZoneLayout { get; set; } = TapZoneLayout.Disabled;

    public TapZoneInvert ContinuousTapZoneInvert { get; set; } = TapZoneInvert.None;

    public bool TapZonesForMouse { get; set; } = true;

    public bool ExtraMouseButtonsTurnPages { get; set; } = true;

    public int? DefaultReaderProfileId { get; set; }

    public bool ShowSessionHud { get; set; }

    public bool BreakNudgesEnabled { get; set; }

    public int BreakNudgeIntervalMinutes { get; set; } = 20;

    public bool WarmShiftEnabled { get; set; }

    public int WarmShiftStartMinutes { get; set; } = 1260;

    public int WarmShiftEndMinutes { get; set; } = 420;

    public int WarmShiftStrength { get; set; } = 40;

    public bool GuidedViewOnOpen { get; set; }

    public bool SmartDoubleClickZoom { get; set; } = true;

    public bool GamepadEnabled { get; set; } = true;

    public double MouseWheelSpeed { get; set; } = 2.0;

    public int? ReaderMemoryLimitMb { get; set; }

    public ImageFitMode DefaultPageFitMode { get; set; } = ImageFitMode.FitWidth;

    public bool DefaultAutoRotate { get; set; }

    public PageTransitionStyle PageTransitionStyle { get; set; } = PageTransitionStyle.None;

    public ReaderPageFrameStyle ReaderPageFrameStyle { get; set; } = ReaderPageFrameStyle.None;

    public int PageTransitionDurationMs { get; set; } = 250;

    public PageLayoutMode DefaultPageLayoutMode { get; set; } = PageLayoutMode.Single;

    public double MagnifierZoom { get; set; } = 2.0;

    public double MagnifierOpacity { get; set; } = 1.0;

    public int MagnifierSizePixels { get; set; } = 200;

    public double DefaultBrightness { get; set; }

    public double DefaultContrast { get; set; }

    public double DefaultSaturation { get; set; }

    public double DefaultGamma { get; set; }

    public bool DefaultAutoLevels { get; set; }

    public int DefaultSharpen { get; set; }

    public bool InfoPanelShowSummary { get; set; }

    public bool AutoCropMargins { get; set; }

    public ImageBackgroundMode ImageBackgroundMode { get; set; } = ImageBackgroundMode.Color;

    public string BackgroundColor { get; set; } = "WhiteSmoke";

    public string? BackgroundTexture { get; set; }

    public bool PageMarginEnabled { get; set; }

    public double PageMarginPercentWidth { get; set; } = 0.05;

    public bool ShowScrubberOverlay { get; set; } = true;

    public IssueListSortField LibraryIssueListSortField { get; set; } = IssueListSortField.Added;

    public SortDirection LibraryIssueListSortDirection { get; set; } = SortDirection.Descending;

    public IssueListGroupField LibraryIssueListGroupField { get; set; } = IssueListGroupField.None;

    public int? LibrarySortVirtualTagId { get; set; }

    public int? LibraryGroupVirtualTagId { get; set; }

    public LibraryContentGranularity LibraryGranularity { get; set; } = LibraryContentGranularity.Issue;

    public LibraryViewMode LibraryViewMode { get; set; } = LibraryViewMode.PosterGrid;

    public LibraryGridCoverFit LibraryGridCoverFit { get; set; } = LibraryGridCoverFit.Poster;

    public double LibraryPreviewPanelWidth { get; set; } = 320;

    public bool IsLibraryPreviewPanelVisible { get; set; } = true;

    public string LibraryPreviewCollapsedSections { get; set; } = "story,file,details";

    public double LibraryGridDensity { get; set; } = 1.0;

    public bool LibraryShowTileTitles { get; set; } = true;

    public bool LibraryShowUnreadBadge { get; set; } = true;

    public bool LibraryShowPublisherBadge { get; set; } = true;

    public bool LibraryShowLanguageBadge { get; set; }

    public bool LibraryUseLanguageIcon { get; set; }

    public bool LibraryShowContinueReadingButton { get; set; }

    public string? LibrarySearchQuery { get; set; }

    public SearchMode LibrarySearchMode { get; set; } = SearchMode.All;

    public ContentType? LibraryActiveContentType { get; set; }

    public int? LibraryActiveCollectionId { get; set; }

    public bool LibraryFilterUnreadOnly { get; set; }

    public LibraryLens LibraryLens { get; set; } = LibraryLens.All;

    public bool LibraryFilterMissingIssues { get; set; }

    public bool LibraryFilterTrackedOnly { get; set; }

    public string? LibraryDetailsColumns { get; set; }

    public BooksSortField BooksSortField { get; set; } = BooksSortField.Title;

    public SortDirection BooksSortDirection { get; set; } = SortDirection.Ascending;

    public BooksGroupField BooksGroupField { get; set; } = BooksGroupField.None;

    public BooksStatusTab BooksActiveStatusTab { get; set; } = BooksStatusTab.All;

    public BooksViewMode BooksViewMode { get; set; } = BooksViewMode.Grid;

    public int? BooksActiveWorkspaceId { get; set; }

    public MetadataResolutionPolicy MetadataResolutionPolicy { get; set; } = MetadataResolutionPolicy.Automatic;

    public decimal AutoApplyMinConfidence { get; set; }

    public bool RefreshProviderDataOnComplete { get; set; } = true;

    public int EntityIndexVersion { get; set; }

    public bool MinimizeToTray { get; set; }

    public bool MinimizeToTrayNoticeShown { get; set; }

    public bool ShowTaskbarBadge { get; set; } = true;

    public bool ConfirmBeforeClose { get; set; }

    public bool NavRailPinned { get; set; }

    public RenderBackend RenderingBackend { get; set; } = RenderBackend.Auto;

    public bool PreferNativeOpenGl { get; set; }

    public bool AutoBackupEnabled { get; set; } = true;

    public int AutoBackupMinIntervalHours { get; set; } = 4;

    public string? LastScreenKey { get; set; }

    public int? LastScreenEntityId { get; set; }

    public bool WelcomeScreenShown { get; set; }

    public bool WelcomeTourOffered { get; set; }

    public string? LastRunVersion { get; set; }

    public string? LibraryRecentSearches { get; set; }

    public int? LibraryActiveWorkspaceId { get; set; }

    public bool CheckForUpdatesOnStartup { get; set; } = true;

    public DateTime? LastContentTypeSweepUtc { get; set; }

    public bool AskBeforeClassifying { get; set; }

    public double BookReaderFontSize { get; set; } = 17;

    public BookFontFamilyOption BookReaderFontFamily { get; set; } = BookFontFamilyOption.Serif;

    public BookLineSpacingOption BookReaderLineSpacing { get; set; } = BookLineSpacingOption.Normal;

    public double BookReaderCharacterSpacing { get; set; }

    public double BookReaderWordSpacing { get; set; }

    public double BookReaderParagraphSpacing { get; set; } = 10;

    public double BookReaderPageMargin { get; set; } = 40;

    public BookTheme BookReaderTheme { get; set; } = BookTheme.MatchAppSkin;

    public bool BookReaderAutoHideChrome { get; set; } = true;

    public bool BookReaderJustify { get; set; }

    public bool BookReaderHyphenate { get; set; }

    public bool BookReaderUsePublisherStyles { get; set; }

    public string? BookReaderCustomFont { get; set; }

    public bool BookReaderLookUpOnline { get; set; }

    public int BookReaderSpeechRate { get; set; }

    public string? BookReaderSpeechVoice { get; set; }

    public string? OpdsDownloadFolder { get; set; }

    public string? OpdsComicDownloadFolder { get; set; }

    public bool BookReaderRulerEnabled { get; set; }

    public int BookReaderAutoScrollSpeed { get; set; } = 3;

    public BookReaderLayout BookReaderLayout { get; set; } = BookReaderLayout.Paged;

    public int BookPageWordsMin { get; set; } = 250;

    public int BookPageWordsMax { get; set; } = 300;

    public bool WriteMetadataToFiles { get; set; }

    public bool BookMetadataBackfillDone { get; set; }

    public bool BookMetadataOpenLibraryEnabled { get; set; } = true;

    public bool BookMetadataGoogleBooksEnabled { get; set; } = true;

    public bool WriteMetadataAutomatically { get; set; }

    public bool WriteNativeSidecar { get; set; }

    public bool WriteMetronInfo { get; set; }

    public bool MetronSyncEnabled { get; set; }

    public bool WantedDownloadHintDismissed { get; set; }

    public bool MetronSyncPullList { get; set; }

    public bool MetronSyncReading { get; set; }

    public bool MetronSyncCollection { get; set; }

    public bool MetronSyncWishList { get; set; }

    public int MetronSyncReadingEventId { get; set; }

    public bool VerseDbSyncEnabled { get; set; }

    public bool VerseDbSyncReading { get; set; }

    public bool VerseDbSyncPullList { get; set; }

    public bool VerseDbSyncCollection { get; set; }

    public bool VerseDbSyncWishList { get; set; }

    public bool RestoreSessionOnStartup { get; set; } = true;

    public bool PromptReviewOnFinish { get; set; }

    public bool TrackerAutoOpenLinkPanel { get; set; } = true;

    public bool TrackerUpdateAfterReading { get; set; } = true;

    public TrackerAutoUpdateMode TrackerUpdateOnMarkRead { get; set; } = TrackerAutoUpdateMode.Always;

    public bool TrackerAutoSyncFromTrackers { get; set; }

    public bool TrackerUseSourceMetadata { get; set; } = true;

    public bool EnableDragDropImport { get; set; } = true;

    public bool NavRailHoverExpandEnabled { get; set; } = true;

    public DateTime? LastCoverVerificationUtc { get; set; }

    public ScheduledTaskNotificationLevel ScheduledTaskNotificationLevel { get; set; } = ScheduledTaskNotificationLevel.OnlyFailures;

    public DateTime? LastLibraryHealthVerifyUtc { get; set; }

    public int LibraryHealthConfirmedMissingThreshold { get; set; } = 2;

    public string? LibraryHealthTab { get; set; }

    public string? ContinuitySidebarTab { get; set; }

    public string? EventsLayout { get; set; }

    public string? EventsCoverSize { get; set; }

    public string? ReadingListViewMode { get; set; }

    public string? PasteDataFields { get; set; }

    public bool AutoRemoveMissingOnScan { get; set; }

    public bool DontReimportRemovedFiles { get; set; }

    public bool FadeInThumbnails { get; set; } = true;

    public bool SmoothScrolling { get; set; } = true;

    public bool DogEarThumbnails { get; set; } = true;

    public bool ShowToolTips { get; set; }

    public bool NumericRatingThumbnails { get; set; } = true;

    public bool ExportedListsContainFilenames { get; set; }

    public bool BindingSpine { get; set; } = true;

    public bool ProgressRing { get; set; } = true;

    public bool ShowCollectionProgress { get; set; }

    public bool ShowCollectionBadges { get; set; }

    public int FontScale { get; set; } = 100;

    public string? HeadingFontFamily { get; set; }

    public int CardElevation { get; set; } = 1;

    public SidebarStyle SidebarStyle { get; set; } = SidebarStyle.Standard;

    public int FocusRingThickness { get; set; } = 1;

    public bool CollectionBannerSlim { get; set; }

    public CollectionRowDensity CollectionRowDensity { get; set; } = CollectionRowDensity.Comfortable;

    public CollectionDotShape CollectionDotShape { get; set; } = CollectionDotShape.Circle;

    public int GlowTier { get; set; } = 2;

    public bool ReadingListMosaic { get; set; } = true;

    public bool SplashAmbientMotion { get; set; } = true;

    public bool ShowSelectionCheckbox { get; set; }

    public bool HeroBackdrop { get; set; } = true;

    public bool SeriesAccentColor { get; set; }

    public int DensityPreset { get; set; } = 1;

    public string? HomeSectionOrder { get; set; }

    public string? HomeHiddenSections { get; set; }

    public bool HomeSeasonalFlourish { get; set; }

    public bool FindRelatedSeriesAutomatically { get; set; } = true;

    public bool CastShowFactsRow { get; set; } = true;

    public bool CastShowMissing { get; set; } = true;

    public bool CastSpoilerSafeBio { get; set; }
}
