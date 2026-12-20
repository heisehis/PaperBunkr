using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Covers;
using NetSparkleUpdater;
using NetSparkleUpdater.Enums;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class MainViewModel : ViewModelBase, IContextMenuProvider
{
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new EventsCardContextMenuBuilder(this).Build(target);

    private readonly MetadataEditHistoryService _history = MetadataEditHistoryService.Shared;

    private readonly NavigationHistoryService _navigationHistory = new();

    private readonly IActivityUpkeepHandle _upkeep = null!;
    private readonly DispatcherTimer _upkeepIdleTimer = null!;

    private readonly UpdateService _updateService = new();

    private readonly ThemeService _themeService = null!;

    private static readonly Dictionary<string, int> RailOrder = new()
    {
        ["home"] = 0,
        ["insights"] = 1,
        ["library"] = 2,
        ["books"] = 3,
        ["smart"] = 4,
        ["reading"] = 5,
        ["cast"] = 7,
        ["events"] = 7,
        ["wanted"] = 8,
        ["preferences"] = 9,
    };

    private static readonly string[] RailOrderKeys = RailOrder.OrderBy(kvp => kvp.Value).Select(kvp => kvp.Key).ToArray();

    private readonly Func<string?, Action, Task> _runDrillTransition;

    public MainViewModel(Func<string?, Action, Task>? runDrillTransition = null, ThemeService? sharedThemeService = null)
    {
        _runDrillTransition = runDrillTransition ?? ((_, swap) => { swap(); return Task.CompletedTask; });

        new WorkspaceService().EnsureBuiltInsSeeded();
        var listLayoutService = new ListLayoutService();
        listLayoutService.EnsureTemplatesSeeded(WorkspaceScreen.Library,
            ListLayoutTemplates.Library.Select(t => (t.Name, ListLayoutStateJson.Serialize(t.State))).ToList());
        listLayoutService.EnsureTemplatesSeeded(WorkspaceScreen.ComicDetail,
            ListLayoutTemplates.ComicDetail.Select(t => (t.Name, DetailListLayoutStateJson.Serialize(t.State))).ToList());
        listLayoutService.EnsureTemplatesSeeded(WorkspaceScreen.MangaDetail,
            ListLayoutTemplates.MangaDetail.Select(t => (t.Name, DetailListLayoutStateJson.Serialize(t.State))).ToList());
        WorkspaceName = new WorkspaceNameViewModel(CloseWorkspaceNameOverlay);
        QuickOpen = new QuickOpenViewModel(ActivateQuickOpenEntry, CloseQuickOpenOverlay) { ContextEntries = ContextQuickOpenEntries };

        MetadataWriteBack = new MetadataWriteBackQueue(ShowToast, Activity);

        Activity = new ActivityService();

        TrackerAutoSync = new TrackerAutoSyncService(Activity, new DispatcherToastHost(ShowToast, CloseToast));

        ConfirmDialog = new ConfirmDialogViewModel();
        Dialogs = new DialogService(ConfirmDialog);
        NativePluginModalHost = new NativePluginModalHostViewModel();

        ReadingEvents = new ReadingEventRecorder();

        Scheduler = new Services.Scheduling.SchedulerService(Activity);
        ShortcutSheet = new ShortcutSheetViewModel(() => Paperbunkr.App.Services.Input.InputServiceLocator.Current, () => CurrentScreen, () => CurrentScreenTitle);
        var railWeak = new WeakReference<MainViewModel>(this);
        Action<Paperbunkr.App.Theming.ThemePersonality>? railHandler = null;
        railHandler = personality =>
        {
            if (railWeak.TryGetTarget(out var self))
            {
                self.OnPersonalityChangedForRail(personality);
            }
            else
            {
                Paperbunkr.App.Theming.PersonalityRuntime.Changed -= railHandler;
            }
        };
        Paperbunkr.App.Theming.PersonalityRuntime.Changed += railHandler;

        Activity.Changed += (_, _) =>
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                OnPropertyChanged(nameof(HasWantedAttention));
            }
            else
            {
                Dispatcher.UIThread.Post(() => OnPropertyChanged(nameof(HasWantedAttention)));
            }
        };

        ActivityCenter = new ActivityCenterViewModel(Activity, ResolveActivityLink, Scheduler, trackerSync: TrackerAutoSync);

        AcquisitionEvents = new Paperbunkr.Daemon.Events.ChannelEventPublisher();
        Grab = new Paperbunkr.Daemon.Services.GrabService(
            Services.PaperbunkrDb.CreateContext, Paperbunkr.Daemon.Clients.DownloadClientFactory.Create, AcquisitionEvents);
        var downloadTracker = new Paperbunkr.Daemon.Services.DownloadTracker(
            Services.PaperbunkrDb.CreateContext,
            Paperbunkr.Daemon.Clients.DownloadClientFactory.Create,
            new Paperbunkr.Daemon.Import.ImportProcessor(Services.PaperbunkrDb.CreateContext, new Services.LibraryIngester(), AcquisitionEvents),
            AcquisitionEvents);
        Acquisition = new Paperbunkr.Daemon.Services.AcquisitionService(
            new Paperbunkr.Daemon.Services.AcquisitionCycle(
                Services.PaperbunkrDb.CreateContext,
                (url, key) => new Paperbunkr.Daemon.Indexers.ProwlarrSearchClient(url, key),
                key => new Paperbunkr.Data.ComicVine.ComicVineClient(key, Paperbunkr.Data.ComicVine.ComicVineRequestPriority.Low),
                AcquisitionEvents,
                grabService: Grab),
            Services.PaperbunkrDb.CreateContext,
            downloads: downloadTracker,
            scrapes: new Paperbunkr.Daemon.Services.ScrapeSweeper(
                Services.PaperbunkrDb.CreateContext,
                new Paperbunkr.Data.ComicVine.Scraping.ScrapeByIdService(Services.PaperbunkrDb.CreateContext, CreateDetailsSource),
                AcquisitionEvents,
                onScraped: issueId => MetadataWriteBack.Enqueue(issueId)));
        AcquisitionBridge = new Services.AcquisitionActivityBridge(
            Activity, AcquisitionEvents.Reader,
            resultLink: () => new ActivityLink(ActivityLinkKind.WantedScreen),
            onWantedChanged: () => { if (IsWanted) Wanted?.Refresh(); },
            onDownloadProgress: progress => { if (IsWanted) Wanted?.ApplyDownloadProgress(progress); });
        Scraper = new Scraper.ScrapeCoordinator(NativePluginModalHost, Services.PaperbunkrDb.CreateContext, Activity, issueId => MetadataWriteBack.Enqueue(issueId));
        Organizer = new Scraper.OrganizeCoordinator(NativePluginModalHost, Services.PaperbunkrDb.CreateContext, Activity, issueId => MetadataWriteBack.Enqueue(issueId), showResult: (results, notice) => Organizer!.ShowResultAsync(results, notice));
        Wanted = new WantedScreenViewModel(
            Services.PaperbunkrDb.CreateContext,
            Acquisition.RunNowAsync,
            GoDetailForSeries,
            () =>
            {
                GoPreferencesCommand.Execute(null);
                Preferences?.GoAcquisitionCommand.Execute(null);
            },
            Services.ClipboardHelper.CopyTextAsync,
            Grab,
            notify: (message, isError) => ShowToast(new ToastRequest(isError ? "Wanted: something went wrong" : "Wanted", message, isError ? ToastSeverity.Error : ToastSeverity.Success)),
            confirm: (message, confirmLabel) => Dialogs.ConfirmAsync(message, confirmLabel: confirmLabel, isDestructive: true),
            fetchReleases: async (from, to, cancellationToken) =>
            {
                using var context = Services.PaperbunkrDb.CreateContext();
                var source = Paperbunkr.Data.Acquisition.PullListSourceFactory.Create(context);
                if (source is null)
                {
                    return false;
                }

                await Paperbunkr.Data.Acquisition.PullListService.FetchRangeAsync(context, source, from, to, cancellationToken,
                    secondary: Paperbunkr.Data.Acquisition.PullListSourceFactory.CreateSecondary(context));
                return true;
            },
            refreshReleases: _ => Scheduler.RunNowAsync(Services.Scheduling.ScheduledTaskCatalog.WeeklyReleases),
            openIssue: GoReaderForIssue,
            promptText: (initial, heading, hint, onConfirm) =>
            {
                WorkspaceName.Begin(initial, value =>
                {
                    onConfirm(value);
                    IsWorkspaceNameOverlayOpen = false;
                }, heading, hint);
                IsWorkspaceNameOverlayOpen = true;
            },
            openConnections: () =>
            {
                GoPreferencesCommand.Execute(null);
                Preferences?.GoConnectionsCommand.Execute(null);
            });
        Services.WantedNotices.Sink = Activity.RaiseAlert;
        var weakSelf = new WeakReference<MainViewModel>(this);
        Action? onWantedChanged = null;
        onWantedChanged = () =>
        {
            if (!weakSelf.TryGetTarget(out var self))
            {
                Services.WantedNotices.WantedChanged -= onWantedChanged;
                return;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (self.IsWanted)
                {
                    self.Wanted.Refresh();
                }
            });
        };
        Services.WantedNotices.WantedChanged += onWantedChanged;
        StatusBar = new StatusBarViewModel(Activity, QueryLibraryStats, () => ActivityCenter.TogglePeekCommand.Execute(null));
        Activity.CompletionToastRequested += ShowToast;

        _upkeep = Activity.RegisterUpkeep("Background upkeep");
        _upkeepIdleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _upkeepIdleTimer.Tick += (_, _) => { _upkeepIdleTimer.Stop(); _upkeep.SetIdle(); };

        var themeService = sharedThemeService ?? new ThemeService();
        _themeService = themeService;
        _themeService.ThemeApplied += OnThemeAppliedForMatrixRain;
        _themeService.ScheduledThemeCrossfadeRequested += OnScheduledThemeCrossfadeRequested;
        _themeService.MatrixRainEnabledChanged += OnMatrixRainEnabledChanged;
        OnThemeAppliedForMatrixRain();
        if (ThemeService.TakePendingThemeNotice() is { } themeNotice)
        {
            Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Info,
                Title = "Your theme changed",
                Detail = themeNotice,
                DedupeKey = "theme-retired",
            });
        }
        OnMatrixRainEnabledChanged();
        Home = new HomeScreenViewModel(GoDetailForSeries, GoReaderForIssue, GoLibraryWithSearch, GoReaderForIssueInReadingList, GoBookReaderForBook, GoLibraryWithCollection, themeService, loadOnConstruction: false,
            toastHost: new DispatcherToastHost(ShowToast, CloseToast), goInsights: GoInsights, goPreferencesAnchor: GoPreferencesAnchor, goBookDetail: GoBookDetailForBook,
            goWanted: () => { GoWanted(); Wanted.GoThisWeekCommand.Execute(null); },
            runAction: RunQuickOpenAction, openCommandBox: () => OpenQuickOpenCommand.Execute(null),
            goBooks: () => GoBooksCommand.Execute(null), goReadingLists: () => GoReadingCommand.Execute(null));
        Library = new LibraryScreenViewModel(GoDetailForSeries, GoReaderForIssue, GoNewIssuePropertiesForPlaceholder, OpenQuickRateOverlay, GoIssuePropertiesForIssue, GoBulkIssuePropertiesForIssues, ShowToast, GoBulkSeriesPropertiesForSeries, GoLibraryFoldersPreferences, OpenCollectionPropertiesOverlay, GoBookDetailForBook, promptForName: PromptWorkspaceName, enqueueMetadataWriteBack: EnqueueMetadataWriteBack, activity: Activity, loadOnConstruction: false, trackerAutoSync: TrackerAutoSync);
        Library.ViewScheduler = new Paperbunkr.App.Services.LibrarySearch.BackgroundLibraryViewScheduler();
        Books = new BooksScreenViewModel(GoBookDetailForBook, GoBookSeriesDetailForSeries, GoBookPropertiesForBook, GoBulkBookPropertiesForBooks, GoBookSeriesPropertiesForSeries, GoLibraryFoldersPreferences, ShowToast, promptForName: PromptWorkspaceName);
        WireListLayouts(Library.ListLayouts, Library.CreateListOptions);
        WireListLayouts(Books.ListLayouts, Books.CreateListOptions);
        BookDetail = new BookDetailScreenViewModel(NavigateBack, GoBookReaderForBook, GoBookPropertiesForBook, GoBulkBookPropertiesForBooks, GoBookSeriesPropertiesForSeries);
        BookProperties = new BookPropertiesScreenViewModel(CloseBookPropertiesOverlay, ShowToast);
        BookMatch = new BookMatchDialogViewModel(CloseBookMatchOverlay, ShowToast);
        CalibreImport = new CalibreImportDialogViewModel(CloseCalibreImportOverlay, ShowToast);
        Books.GoCalibreImport = GoCalibreImport;
        Books.CommandBoxRequested = () => OpenQuickOpenCommand.Execute(null);
        OpdsCatalogs = new OpdsCatalogsViewModel(CloseOpdsCatalogsOverlay, ShowToast);
        Books.GoCatalogs = GoOpdsCatalogs;
        Wanted.CatalogDownloads.Browse = GoOpdsCatalogs;
        OpdsCatalogs.ShowDownloads = () =>
        {
            CloseOpdsCatalogsOverlay();
            GoWanted();
            Wanted.GoQueueCommand.Execute(null);
        };
        Books.GoMatchBook = GoBookMatchForBook;
        Books.GoReaderForBook = GoBookReaderForBook;
        Books.GoInsights = GoInsights;
        Books.RunBulkMatch = RunBookMetadataMatch;
        BookDetail.GoMatchBook = GoBookMatchForBook;
        BookDetail.GoBooksForAuthor = GoBooksForAuthor;
        BookDetail.GoBookDetailForOther = GoBookDetailForBook;
        BulkBookProperties = new BulkBookPropertiesScreenViewModel(CloseBulkBookPropertiesOverlay, ShowToast);
        BookSeriesProperties = new BookSeriesPropertiesScreenViewModel(CloseBookSeriesPropertiesOverlay, ShowToast);
        MangaSeriesEditor = new MangaSeriesEditorViewModel(CloseMangaSeriesEditorOverlayAndReload, ShowToast, id => EnqueueMetadataWriteBack(id), () => EmbeddedSync);
        BookReader = new BookReaderScreenViewModel(NavigateBack, ReadingEvents) { ShowToast = ShowToast, OpenNextBook = GoBookReaderForBook };
        PdfReader = new PdfPageReaderScreenViewModel(NavigateBack, ReadingEvents) { OpenNextBook = GoBookReaderForBook };
        Detail = new DetailScreenViewModel(NavigateBack, GoReaderForIssue, GoIssuePropertiesForIssue, GoBulkIssuePropertiesForIssues, GoDetailForSeries, GoLibraryWithSearch, OpenQuickRateOverlay, GoLibraryWithCollection, id => EnqueueMetadataWriteBack(id), TrackerAutoSync);
        MangaDetail = new MangaDetailScreenViewModel(NavigateBack, GoReaderForIssue, GoIssuePropertiesForIssue, GoBulkIssuePropertiesForIssues, GoDetailForSeries, GoLibraryWithSearch, GoLibraryWithCollection, id => EnqueueMetadataWriteBack(id), TrackerAutoSync, GoMangaSeriesEditorForSeries);
        Detail.Tabs.OpenStoryEvent = GoStoryEvent;
        Detail.ShowToast = ShowToast;
        MangaDetail.Tabs.OpenStoryEvent = GoStoryEvent;
        MangaDetail.ShowToast = ShowToast;

        Detail.Tabs.InitializeListLayouts(listLayoutService);
        MangaDetail.InitializeListLayouts(listLayoutService);
        WireDetailListLayouts(Detail.Tabs.ListLayouts, Detail.Tabs.CreateDetailListOptions);
        WireDetailListLayouts(MangaDetail.ListLayouts, MangaDetail.CreateDetailListOptions);
        Library.ComicDetailLayouts = Detail.Tabs.ListLayouts;
        Library.MangaDetailLayouts = MangaDetail.ListLayouts;
        MetadataEntityDetail = new MetadataEntityDetailScreenViewModel(NavigateBack, GoDetailForSeries, GoReaderForIssue);
        Cast = new CastScreenViewModel();
        Detail.Tabs.ActivityCenter = Activity;
        MangaDetail.ActivityCenter = Activity;
        MangaDetail.Tabs.ActivityCenter = Activity;
        BookDetail.ActivityCenter = Activity;
        Paperbunkr.App.Scraper.ScheduledCoordinators.Scraper = Scraper;
        Paperbunkr.App.Scraper.ScheduledCoordinators.Organizer = Organizer;
        Library.ScrapeIssues = ids => Scraper.ScrapeIssuesAsync(ids);
        Library.OrganizeIssues = ids => Organizer.OrganizeIssuesAsync(ids);
        Library.ScrapeAndOrganizeIssues = async ids =>
        {
            string scraped = await Scraper.ScrapeIssuesAsync(ids).ConfigureAwait(true);
            await MetadataWriteBack.FlushNowAsync().ConfigureAwait(true);
            string organized = await Organizer.OrganizeIssuesAsync(ids).ConfigureAwait(true);
            return $"{scraped} {organized}";
        };
        Detail.Tabs.ScraperPanelFactory = series => Scraper.CreateSeriesPanel(series, () => Avalonia.Threading.Dispatcher.UIThread.Post(Detail.ReloadCurrentSeries));
        Detail.Tabs.ScrapeIssues = async ids =>
        {
            var result = await Scraper.ScrapeIssuesAsync(ids).ConfigureAwait(true);
            Avalonia.Threading.Dispatcher.UIThread.Post(Detail.ReloadCurrentSeries);
            return result;
        };
        Reader = new ReaderScreenViewModel(NavigateBack, input: null, ReadingEvents, TrackerAutoSync);
        Reader.PageAdSeeder = new Services.AdDetection.AdHashSeeder();
        Reader.EnableNextIssueStaging();
        Reader.ReviewPromptRequested += OpenQuickRateOverlay;
        Reader.ToastRequested += ShowToast;
        Reader.ToastCloseRequested += CloseToast;
        Reader.EnqueueMetadataWriteBack = id => EnqueueMetadataWriteBack(id);
        Reader.OpenDetailsRequested += GoDetailForSeries;
        Reader.EditPropertiesRequested += GoIssuePropertiesForIssue;
        Reader.PromptForName = PromptWorkspaceName;
        Compare = new CompareScreenViewModel(NavigateBack, ShowToast, Dialogs);
        Library.CompareRequested += GoCompare;

        IssueProperties = new IssuePropertiesScreenViewModel(CloseIssuePropertiesOverlayAndReload, ShowToast, enqueueMetadataWriteBack: id => EnqueueMetadataWriteBack(id));
        BulkIssueProperties = new BulkIssuePropertiesScreenViewModel(CloseBulkIssuePropertiesOverlayAndReload, ShowToast, enqueueMetadataWriteBack: id => EnqueueMetadataWriteBack(id));
        BulkSeriesProperties = new BulkSeriesPropertiesScreenViewModel(CloseBulkSeriesPropertiesOverlayAndReload, id => EnqueueMetadataWriteBack(id));
        Smart = new SmartScreenViewModel(GoDetailForSeries, GoBookDetailForBook, loadOnConstruction: false, filePicker: new FilePickerService(), activity: Activity)
        {
            ReadIssue = GoReaderForIssue,
            ReadBook = GoReaderForBookId,
            EditIssues = GoBulkIssuePropertiesForIssues,
            EditBooks = GoBulkBookPropertiesForBooks,
            ShowToast = ShowToast,
            CloseToast = CloseToast,
            PromptForName = PromptWorkspaceName,
            CommandBoxRequested = () => OpenQuickOpenCommand.Execute(null),
            ThemeToggleRequested = () => Library.ToggleNewsprintCommand.Execute(null),
            IssuesMarkedRead = ids => _ = TrackerAutoSync.OnIssuesMarkedReadAsync(ids),
        };
        Reading = new ReadingListsScreenViewModel(new FilePickerService(), GoReaderForIssueInReadingList, OpenReadingListPropertiesOverlay, activity: Activity, loadOnConstruction: false, trackerAutoSync: TrackerAutoSync, dialogs: Dialogs);
        Library.RequestReadingListImportReview = async input =>
        {
            GoReadingCommand.Execute(null);
            await Reading.OpenImportReviewAsync(input, null);
        };
        Reading.OpenContinuity = id =>
        {
            GoEventsCommand.Execute(null);
            Events?.LoadContinuity(id);
        };
        Events = new ContinuityScreenViewModel(GoDetailForSeries, GoReaderForIssue, GoReadingWithList, ShowToast, activity: Activity, loadOnConstruction: false)
        {
            GoToReaderInEvent = GoReaderForIssueInStoryEvent,
            ReaderIssueId = () => Reader.LoadedIssue?.Id,
            Dialogs = Dialogs,
            ShowToast = ShowToast,
            CloseToast = CloseToast,
            CommandBoxRequested = () => OpenQuickOpenCommand.Execute(null),
            ThemeToggleRequested = () => Library.ToggleNewsprintCommand.Execute(null),
        };
        Events.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(ContinuityScreenViewModel.IsMapMaximized) or nameof(ContinuityScreenViewModel.ShowEventMap))
            {
                OnPropertyChanged(nameof(IsChromeSuppressed));
                OnPropertyChanged(nameof(ShowAppChrome));
            }
        };
        Events.SmartFill.ContinueSetup = id => { Events.LoadEvent(id); ResumeEventSetup(); };
        WireSeriesStructure();
        Insights = new InsightsScreenViewModel(GoReaderForIssue, GoDetailForSeries, GoLibraryWithSearch, OpenNewGoalDialog, Dialogs, ReadingEvents, activity: Activity,
            goReaderForBook: GoBookReaderForBook, goBookDetailForBook: GoBookDetailForBook,
            preferences: new InsightsPreferences(InsightsPreferences.DefaultPath()), openDuplicateReview: OpenDuplicateReview);
        Insights.CommandBoxRequested += () => OpenQuickOpenCommand.Execute(null);
        Insights.Stats.GoCreator = name => GoMetadataEntityByName(ComicMetadataEntityKind.Creator, name);
        Plugin = new PluginScreenViewModel(new FilePickerService(), Dialogs);
        NeedsReview = new NeedsReviewViewModel(OpenSeriesDetailFromReview, loadOnConstruction: false);
        Migration = new MigrationOverlayViewModel(new FilePickerService(), NeedsReview, ReviewInLibraryHealth);
        NeedsReview.CompareRequested += GoCompare;
        Welcome = new WelcomeOverlayViewModel(new FilePickerService(), () => LiveFolderWatch?.Reload(), OpenMigrationOverlay, CloseWelcomeOverlay, OpenWhatsNewOverlayCurrentOnly, key => _themeService.ApplyTheme(key));
        Update = new UpdateAvailableOverlayViewModel(DownloadUpdateAsync, CloseUpdateAvailableOverlay);
        WhatsNew = new WhatsNewOverlayViewModel(CloseWhatsNewOverlay, GoAboutFromWhatsNew);
        WelcomeTour = new WelcomeTourOverlayViewModel(
            GoHomeCommand, GoInsightsCommand, GoLibraryCommand, GoBooksCommand, GoSmartCommand, GoReadingCommand, GoEventsCommand, GoPreferencesCommand,
            CloseWelcomeTourOverlay, GoWantedCommand);
        ReadingListProperties = new ReadingListPropertiesScreenViewModel(CloseReadingListPropertiesOverlay);
        CollectionProperties = new CollectionPropertiesScreenViewModel(CloseCollectionPropertiesOverlay);
        NewReadingList = new NewReadingListViewModel(new FilePickerService(), OnNewReadingListCreated, CloseNewReadingListDialog, Activity);
        NewReadingList.RequestImportReview = async input =>
        {
            await Task.Yield();
            CloseNewReadingListDialog();
            GoReadingCommand.Execute(null);
            await Reading.OpenImportReviewAsync(input, Reading.IsListMode ? Reading.List.FolderId : Reading.Gallery.CurrentFolderId);
        };
        NewEventOrContinuity = new NewEventOrContinuityViewModel(OnEventOrContinuityCreated, CloseNewEventDialog, Activity);
        GoalEditor = new GoalEditorViewModel(OnGoalCreated, CloseNewGoalDialog);
        Insights.Goals.RenewRequested = OpenRenewGoalDialog;
        Reading.List.SetGoal = id => OpenFinishGoalDialog(GoalScopeKind.ReadingList, id);
        Reading.List.OpenInsights = GoInsights;
        Reading.Gallery.CommandBoxRequested = () => OpenQuickOpenCommand.Execute(null);
        Reading.List.CommandBoxRequested = () => OpenQuickOpenCommand.Execute(null);
        Reading.Review.CommandBoxRequested = () => OpenQuickOpenCommand.Execute(null);
        Reading.List.OpenStoryEvent = GoStoryEvent;
        Reading.List.OpenSeriesDetails = GoDetailForSeries;
        Reading.ShowToast = ShowToast;
        Library.CollectionGoalRequested = id => OpenFinishGoalDialog(GoalScopeKind.Collection, id);
        QuickRate = new QuickRateScreenViewModel(CloseQuickRateOverlay, id => EnqueueMetadataWriteBack(id));
        WireLibraryBulkActions();
        DesignShowcase = new DesignShowcaseScreenViewModel();

        LiveFolderWatch = new LiveFolderWatchService(
            (title, message) => Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Info,
                Title = title,
                Detail = message,
                DedupeKey = "new-comics-found",
            }),
            () =>
            {
                _upkeep.SetActive("Reacting to a watched-folder change");
                _upkeepIdleTimer.Stop();
                _upkeepIdleTimer.Start();
                _ = NeedsReview.RefreshAsync();
            },
            onFilesMissing: count => Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Warning,
                Title = "Missing files detected",
                Detail = count == 1
                    ? "A watched file disappeared from disk."
                    : $"{count} watched files disappeared from disk.",
                ActionLabel = "Review",
                ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "LibraryHealth/Files"),
                DedupeKey = "missing-files",
            }),
            onFilesImported: ids => DuplicateAlertHelper.RaiseIfAny(Activity, ids));
        LiveFolderWatch.Start();

        try
        {
            Services.Opds.OpdsDownloadQueue.StartShared(Activity);
            Services.Opds.OpdsDownloadQueue.Shared.RunFinished += (_, _) => _ = OnCatalogDownloadsFinishedAsync();
            Wanted.CatalogDownloads.Attach(Services.Opds.OpdsDownloadQueue.Shared);
        }
        catch (Exception ex) when (ex is Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
        }

        try
        {
            using var repairContext = PaperbunkrDb.CreateContext();
            var repair = LibraryPathRepairService.RunOnce(repairContext);
            if (repair.DidSomething)
            {
                Activity.RaiseAlert(new ActivityAlert
                {
                    Severity = repair.NeedsManualReview > 0 ? ActivityAlertSeverity.Warning : ActivityAlertSeverity.Info,
                    Title = "Comic files reconnected",
                    Detail = repair.NeedsManualReview > 0
                        ? $"{repair.Reconnected} comic{(repair.Reconnected == 1 ? "" : "s")} reconnected after a metadata write-back issue; {repair.NeedsManualReview} still need a manual relink."
                        : $"{repair.Reconnected} comic{(repair.Reconnected == 1 ? "" : "s")} reconnected to {(repair.Reconnected == 1 ? "its file" : "their files")} after a metadata write-back issue.",
                    ActionLabel = repair.NeedsManualReview > 0 ? "Review" : null,
                    ActionLink = repair.NeedsManualReview > 0 ? new ActivityLink(ActivityLinkKind.Preferences, "LibraryHealth/Files") : null,
                    DedupeKey = "library-path-repair",
                });
            }
        }
        catch
        {
        }

        _ = Task.Run(() =>
        {
            try
            {
                using var statsContext = PaperbunkrDb.CreateContext();
                if (Paperbunkr.Data.Library.IssueFileStats.BackfillMissing(statsContext) > 0)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusBar.RefreshLibraryStats(force: true));
                }
            }
            catch
            {
            }
        });

        Preferences = new PreferencesScreenViewModel(
            themeService,
            new FilePickerService(),
            new LibraryFolderScanner(),
            new FileAssociationService(),
            new BackupService(),
            Services.Input.InputServiceLocator.Current,
            ShowToast,
            NeedsReview,
            Plugin,
            OpenMigrationOverlay,
            Activity,
            Dialogs,
            LiveFolderWatch.Reload,
            OpenDesignShowcaseOverlay,
            _updateService,
            enqueueMetadataWriteBack: EnqueueMetadataWriteBack,
            openIssueAtPage: GoReaderForIssueAtPage);
        Preferences.AttachScheduler(Scheduler);
        Preferences.AttachNavigation(GoDetailForSeries, GoIssuePropertiesForIssue);

        Preferences.OrganizeScrape.RunScrapeAllUnmatched = () => Scraper.ScrapeAllUnmatchedAsync();
        Preferences.OrganizeScrape.ResumeScrape = job => Scraper.ResumeAsync(job);
        Preferences.OrganizeScrape.OpenReviewQueue = () => _ = Scraper.OpenReviewQueueAsync();
        Preferences.OrganizeScrape.UndoScrapeBatch = batch => Scraper.UndoBatch(batch);
        Library.AttachManualScan(Preferences);
        Books.AttachManualScan(Preferences);

        ShareHost = new Services.Sharing.ShareHostService(
            new Paperbunkr.Sharing.ShareSettingsStore(Paperbunkr.Data.AppDataPaths.Combine("sharing", "settings.json")),
            PaperbunkrDb.CreateContext,
            Activity,
            Paperbunkr.Data.AppDataPaths.Combine("sharing"));
        PeerPages = Services.Sharing.PeerPageCache.Shared;
        RemoteLibraries = new Services.Sharing.RemoteLibraryService(
            PaperbunkrDb.CreateContext,
            Activity,
            onSourceRemoved: (sourceId, issueIds) =>
            {
                PeerPages.PurgeSource(sourceId);
                Services.Sharing.PeerCoverPaths.Delete(issueIds);
                foreach (int id in issueIds)
                {
                    CoverImageCache.Invalidate(id);
                }
            },
            afterSync: sourceId => new Services.Sharing.PeerCoverFetcher(PaperbunkrDb.CreateContext, RemoteLibraries!.GetClient).FetchMissingAsync(sourceId),
            onContentInvalidated: (sourceId, remoteIssueIds) =>
            {
                using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
                {
                    var stale = context.Issues
                        .Where(i => i.RemoteSourceId == sourceId && (remoteIssueIds == null || (i.RemoteIssueId != null && remoteIssueIds.Contains(i.RemoteIssueId.Value))))
                        .Select(i => i.Id).ToList();
                    Services.Sharing.PeerCoverPaths.Delete(stale);
                    foreach (int localId in stale)
                    {
                        CoverImageCache.Invalidate(localId);
                    }
                }

                if (remoteIssueIds is null)
                {
                    PeerPages.PurgeSource(sourceId);
                    return;
                }

                foreach (int remoteId in remoteIssueIds)
                {
                    PeerPages.PurgeIssue(sourceId, remoteId);
                }
            });
        Reader.RemoteReader = new Services.Sharing.RemoteReaderSource(new Services.Sharing.RemotePageFetcher(RemoteLibraries.GetClient, PeerPages));
        Preferences.Sharing = new SharingSettingsViewModel(ShareHost, RemoteLibraries, PaperbunkrDb.CreateContext);

        RemoteLibraries.MirrorChanged += _ => Avalonia.Threading.Dispatcher.UIThread.Post(() => Library.LoadFromDatabase());

        Preferences.ReaderDisplaySettingsChanged += Reader.RefreshDisplaySettings;
        Preferences.PromptForName = PromptWorkspaceName;
        Reader.ProfilesChanged += Preferences.RefreshReaderProfiles;
        Preferences.ReaderProfilesChanged += Reader.RefreshProfiles;
        Preferences.WhatsNewRequested += OpenWhatsNewOverlayCurrentOnly;

        using (var context = PaperbunkrDb.CreateContext())
        {
            _navRailPinned = context.GetOrCreateAppSettings().NavRailPinned;
        }

        _ = ReconcileCoverCachesAsync(Activity);
    }

    private static async Task ReconcileCoverCachesAsync(IActivityService activity)
    {
        try
        {
            CoverCacheUpgrade.RunOnce();

            int issueCount;
            int bookCount;
            using (var context = PaperbunkrDb.CreateContext())
            {
                issueCount = context.Issues.Count();
                bookCount = context.Books.Count();
            }

            var state = CoverCacheState.Read();
            bool heuristic = !state.RebuildPending && CoverCacheState.LooksLikeUnannouncedRebuild(issueCount, bookCount);
            if (state.RebuildPending || heuristic)
            {
                CoverCacheMaintenance.PurgeForRebuild();

                if (heuristic)
                {
                    activity.RaiseAlert(new ActivityAlert
                    {
                        Severity = ActivityAlertSeverity.Info,
                        Title = "Cover cache rebuilt",
                        Detail = "The library changed a lot since the last cover pass, so covers are being regenerated.",
                        DedupeKey = "cover-cache-rebuilt",
                    });
                }
            }
        }
        catch
        {
        }

        var noProgress = new Progress<(int Done, int Total)>();
        try
        {
            await new CoverThumbnailService().GenerateAllAsync(noProgress);
        }
        catch
        {
        }

        try
        {
            await new BookCoverThumbnailService().GenerateAllAsync(noProgress);
        }
        catch
        {
        }
    }

    public event Action<ToastRequest>? ToastRequested;

    private void ShowToast(string title, string message) => ShowToast(new ToastRequest(title, message));

    private readonly List<ToastRequest> _heldToasts = new();

    public int HeldToastCount => _heldToasts.Count;

    internal bool ShouldHoldToast(ToastRequest request) =>
        UiSettingsStore.Current.HoldToastsWhileReading && ReaderScreens.Contains(CurrentScreen) && request.Severity != ToastSeverity.Error;

    private void ShowToast(ToastRequest request)
    {
        if (ShouldHoldToast(request))
        {
            _heldToasts.Add(request);
            OnPropertyChanged(nameof(HeldToastCount));
            return;
        }

        ToastRequested?.Invoke(request);
    }

    internal void ShowToastForTests(ToastRequest request) => ShowToast(request);

    private void FlushHeldToasts()
    {
        if (_heldToasts.Count == 0)
        {
            return;
        }

        var held = _heldToasts.ToList();
        _heldToasts.Clear();
        OnPropertyChanged(nameof(HeldToastCount));
        foreach (var request in held)
        {
            ToastRequested?.Invoke(request);
        }
    }

    public void ShowToastForPlugin(string title, string message) => ShowToast(title, message);

    public void ShowMinimizeToTrayNotice() =>
        ShowToast("Still running", "Paperbunkr is still running in the tray. Right-click the tray icon to exit.");

    public event Action<ToastRequest>? ToastCloseRequested;

    private void CloseToast(ToastRequest request) => ToastCloseRequested?.Invoke(request);

    public HomeScreenViewModel Home { get; }
    public LibraryScreenViewModel Library { get; }
    public BooksScreenViewModel Books { get; }
    public BookDetailScreenViewModel BookDetail { get; }
    public BookPropertiesScreenViewModel BookProperties { get; }
    public BookMatchDialogViewModel BookMatch { get; }
    public BulkBookPropertiesScreenViewModel BulkBookProperties { get; }
    public BookSeriesPropertiesScreenViewModel BookSeriesProperties { get; }

    public MangaSeriesEditorViewModel MangaSeriesEditor { get; }
    public BookReaderScreenViewModel BookReader { get; }
    public PdfPageReaderScreenViewModel PdfReader { get; }
    public DetailScreenViewModel Detail { get; }
    public MangaDetailScreenViewModel MangaDetail { get; }
    public MetadataEntityDetailScreenViewModel MetadataEntityDetail { get; }

    public CastScreenViewModel Cast { get; }
    public ReaderScreenViewModel Reader { get; }

    public CompareScreenViewModel Compare { get; }
    public IssuePropertiesScreenViewModel IssueProperties { get; }
    public BulkIssuePropertiesScreenViewModel BulkIssueProperties { get; }

    public BulkSeriesPropertiesScreenViewModel BulkSeriesProperties { get; }
    public SmartScreenViewModel Smart { get; }
    public ReadingListsScreenViewModel Reading { get; }
    public ContinuityScreenViewModel Events { get; }
    public InsightsScreenViewModel Insights { get; }
    public PluginScreenViewModel Plugin { get; }
    public PreferencesScreenViewModel Preferences { get; }
    public MigrationOverlayViewModel Migration { get; }

    public NeedsReviewViewModel NeedsReview { get; }
    public ConfirmDialogViewModel ConfirmDialog { get; }
    public IDialogService Dialogs { get; }

    public NativePluginModalHostViewModel NativePluginModalHost { get; }
    public WelcomeOverlayViewModel Welcome { get; }
    public UpdateAvailableOverlayViewModel Update { get; }
    public WhatsNewOverlayViewModel WhatsNew { get; }
    public WelcomeTourOverlayViewModel WelcomeTour { get; }
    public ReadingListPropertiesScreenViewModel ReadingListProperties { get; }
    public CollectionPropertiesScreenViewModel CollectionProperties { get; }
    public NewReadingListViewModel NewReadingList { get; }
    public NewEventOrContinuityViewModel NewEventOrContinuity { get; }

    public GoalEditorViewModel GoalEditor { get; }
    public QuickRateScreenViewModel QuickRate { get; }
    public WorkspaceNameViewModel WorkspaceName { get; }
    public QuickOpenViewModel QuickOpen { get; }

    public DesignShowcaseScreenViewModel DesignShowcase { get; }
    public LiveFolderWatchService LiveFolderWatch { get; }

    public IActivityService Activity { get; }

    public ITrackerAutoSyncService TrackerAutoSync { get; }

    public IReadingEventRecorder ReadingEvents { get; }

    public Services.Scheduling.ISchedulerService Scheduler { get; }

    public Paperbunkr.Daemon.Services.AcquisitionService Acquisition { get; }

    public Paperbunkr.Daemon.Events.ChannelEventPublisher AcquisitionEvents { get; }

    public Paperbunkr.Daemon.Services.GrabService Grab { get; }

    public Services.AcquisitionActivityBridge AcquisitionBridge { get; }

    public Services.Sharing.ShareHostService ShareHost { get; }

    public Services.Sharing.RemoteLibraryService RemoteLibraries { get; }

    public Services.Sharing.PeerPageCache PeerPages { get; }

    public WantedScreenViewModel Wanted { get; }

    public StatusBarViewModel StatusBar { get; }

    public ActivityCenterViewModel ActivityCenter { get; }

    public MetadataWriteBackQueue MetadataWriteBack { get; }

    public Scraper.ScrapeCoordinator Scraper { get; }

    public Scraper.OrganizeCoordinator Organizer { get; }

    private static Paperbunkr.Data.ComicVine.IComicVineIssueDetailsSource? CreateDetailsSource(Paperbunkr.Data.Entities.ComicProvider provider)
    {
        using var context = Services.PaperbunkrDb.CreateContext();
        return Paperbunkr.Data.ComicVine.ComicProviderFactory.Create(context, provider, Paperbunkr.Data.ComicVine.ComicVineRequestPriority.Low);
    }

    private void EnqueueMetadataWriteBack(int issueId, bool manual = false) => MetadataWriteBack.Enqueue(issueId, manual);

    public Services.EmbeddedSyncActions EmbeddedSync => _embeddedSync ??= new Services.EmbeddedSyncActions(Services.PaperbunkrDb.CreateContext, MetadataWriteBack);

    private Services.EmbeddedSyncActions? _embeddedSync;

    public async Task ResumeEmbeddedSyncAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
            EmbeddedSync.ResumeOwedWrites();

            await Preferences.LeftoverFiles.SweepInBackgroundAsync().ConfigureAwait(false);

            RaiseScrapeAutomationAlerts();
        }
        catch (Exception)
        {
        }
    }

    private void RaiseScrapeAutomationAlerts()
    {
        var unfinished = Paperbunkr.Data.ComicVine.Scraping.ScrapeJobStore.Shared?.LoadUnfinished().FirstOrDefault();
        if (unfinished is not null)
        {
            Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Info,
                Title = "A scrape didn't finish",
                Detail = $"{unfinished.Pending.Count:N0} of {unfinished.Total:N0} comics are left. Resume it from Preferences → Organize & scrape.",
                ActionLabel = "Resume…",
                ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "OrganizeScrape"),
                DedupeKey = "scrape-unfinished",
            });
        }

        int waiting = Paperbunkr.Data.ComicVine.Scraping.ScrapeReviewQueue.Shared?.Load().Count ?? 0;
        if (waiting > 0)
        {
            Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Info,
                Title = $"{waiting:N0} comics need a match picked",
                Detail = "An unattended scrape couldn't confirm their match. Review them a series at a time.",
                ActionLabel = "Review…",
                ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "OrganizeScrape"),
                DedupeKey = "scrape-review-queue",
            });
        }
    }

    [ObservableProperty]
    private bool _isMigrationOverlayOpen;

    [ObservableProperty]
    private bool _isWelcomeOverlayOpen;

    [ObservableProperty]
    private bool _isUpdateAvailableOverlayOpen;

    [ObservableProperty]
    private bool _isWhatsNewOverlayOpen;

    [ObservableProperty]
    private bool _isTourOfferOpen;

    [ObservableProperty]
    private bool _isWelcomeTourOverlayOpen;

    [ObservableProperty]
    private bool _isIssuePropertiesOverlayOpen;

    [ObservableProperty]
    private bool _isBulkIssuePropertiesOverlayOpen;

    [ObservableProperty]
    private bool _isBulkSeriesPropertiesOverlayOpen;

    partial void OnIsIssuePropertiesOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsIssueProperties));

    partial void OnIsBulkIssuePropertiesOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsBulkIssueProperties));

    partial void OnIsBulkSeriesPropertiesOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsBulkSeriesProperties));

    [ObservableProperty]
    private bool _isReadingListPropertiesOverlayOpen;

    [ObservableProperty]
    private bool _isCollectionPropertiesOverlayOpen;

    [ObservableProperty]
    private bool _isNewReadingListDialogOpen;

    [ObservableProperty]
    private bool _isWorkspaceNameOverlayOpen;

    [ObservableProperty]
    private bool _isQuickOpenOverlayOpen;

    [ObservableProperty]
    private bool _isNewEventDialogOpen;

    [ObservableProperty]
    private bool _isNewGoalDialogOpen;

    [ObservableProperty]
    private bool _isListOptionsOverlayOpen;

    [ObservableProperty]
    private ListOptionsViewModel? _listOptions;

    [ObservableProperty]
    private bool _isDetailListOptionsOverlayOpen;

    [ObservableProperty]
    private DetailListOptionsViewModel? _detailListOptions;

    [ObservableProperty]
    private bool _isEditLayoutsOverlayOpen;

    [ObservableProperty]
    private ListLayoutsViewModel? _editLayouts;

    [ObservableProperty]
    private bool _isBookPropertiesOverlayOpen;

    partial void OnIsBookPropertiesOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsBookProperties));

    [ObservableProperty]
    private bool _isBookMatchOverlayOpen;

    [ObservableProperty]
    private bool _isCalibreImportOverlayOpen;

    public CalibreImportDialogViewModel CalibreImport { get; }

    [ObservableProperty]
    private bool _isOpdsCatalogsOverlayOpen;

    public OpdsCatalogsViewModel OpdsCatalogs { get; }

    private void GoOpdsCatalogs()
    {
        OpdsCatalogs.Prepare();
        IsOpdsCatalogsOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseOpdsCatalogsOverlay()
    {
        IsOpdsCatalogsOverlayOpen = false;
        ReloadBooksSurfaceUnderneath();
    }

    private void GoCalibreImport()
    {
        CalibreImport.Prepare();
        IsCalibreImportOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseCalibreImportOverlay()
    {
        IsCalibreImportOverlayOpen = false;
        ReloadBooksSurfaceUnderneath();
    }

    [ObservableProperty]
    private bool _isBulkBookPropertiesOverlayOpen;

    partial void OnIsBulkBookPropertiesOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsBulkBookProperties));

    [ObservableProperty]
    private bool _isBookSeriesPropertiesOverlayOpen;

    partial void OnIsBookSeriesPropertiesOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsBookSeriesProperties));

    [ObservableProperty]
    private bool _isMangaSeriesEditorOverlayOpen;

    partial void OnIsMangaSeriesEditorOverlayOpenChanged(bool value) => OnPropertyChanged(nameof(IsMangaSeriesEditor));

    [ObservableProperty]
    private bool _isQuickRateOverlayOpen;

    [ObservableProperty]
    private bool _isDesignShowcaseOverlayOpen;

    [ObservableProperty]
    private bool _isNavRailHoverExpanded;

    [ObservableProperty]
    private bool _navRailPinned;

    [ObservableProperty]
    private bool _isTightWindow;

    private bool _isRailTop = Paperbunkr.App.Theming.PersonalityRuntime.Current.Rail == "top";

    public bool IsRailTop => _isRailTop;

    public bool ShowRailPin => IsNavRailExpanded && !_isRailTop;

    public bool IsNavRailExpanded => _isRailTop || (NavRailPinned && !IsTightWindow) || IsNavRailHoverExpanded;

    private void OnPersonalityChangedForRail(Paperbunkr.App.Theming.ThemePersonality personality)
    {
        void Apply()
        {
            bool top = personality.Rail == "top";
            if (top == _isRailTop)
            {
                return;
            }

            _isRailTop = top;
            OnPropertyChanged(nameof(IsRailTop));
            OnPropertyChanged(nameof(ShowRailPin));
            OnPropertyChanged(nameof(IsNavRailExpanded));
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    partial void OnIsTightWindowChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNavRailExpanded));
        OnPropertyChanged(nameof(ShowRailPin));
    }

    partial void OnIsNavRailHoverExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNavRailExpanded));
        OnPropertyChanged(nameof(ShowRailPin));
    }

    partial void OnNavRailPinnedChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNavRailExpanded));
        OnPropertyChanged(nameof(ShowRailPin));

        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.NavRailPinned = value;
        context.SaveChanges();
    }

    [RelayCommand]
    private void ToggleNavRailPin() => NavRailPinned = !NavRailPinned;

    [ObservableProperty]
    private string _currentScreen = "home";

    [ObservableProperty]
    private bool _isTransitionReversed;

    partial void OnCurrentScreenChanging(string? oldValue, string newValue)
    {
        if (oldValue is "events" or "cast" && newValue is not ("events" or "cast")) Events?.LeaveScreen();
        if (newValue is "events" or "cast" && Events is not null) Events.IsCastKind = newValue == "cast";
        if (oldValue == "reader" && newValue != "reader")
        {
            System.Threading.Tasks.Task.Run(Services.Reader.Panels.PanelDetectionService.Unload);
        }

        if (RailOrder.TryGetValue(oldValue ?? string.Empty, out int oldIndex) && RailOrder.TryGetValue(newValue, out int newIndex))
        {
            IsTransitionReversed = newIndex < oldIndex;
        }

        RouteIntent = ComputeRouteIntent(oldValue ?? string.Empty, newValue, _pendingDrillKind);
        _pendingDrillKind = DrillTransitionKind.None;
    }

    [ObservableProperty]
    private RouteIntent _routeIntent;

    private DrillTransitionKind _pendingDrillKind;

    private static readonly HashSet<string> ReaderScreens = new(StringComparer.Ordinal) { "reader", "bookReader", "pdfReader" };

    internal static RouteIntent ComputeRouteIntent(string oldScreen, string newScreen, DrillTransitionKind pendingDrill)
    {
        if (RailOrder.ContainsKey(oldScreen) && RailOrder.ContainsKey(newScreen))
        {
            return RouteIntent.Lateral;
        }

        var intent = pendingDrill switch
        {
            DrillTransitionKind.Push => RouteIntent.DrillIn,
            DrillTransitionKind.Pop => RouteIntent.Back,
            _ => RouteIntent.Neutral,
        };

        return intent != RouteIntent.Neutral && (ReaderScreens.Contains(oldScreen) || ReaderScreens.Contains(newScreen))
            ? RouteIntent.Reader
            : intent;
    }

    public object? ActiveRouteContent => ActiveScreenContent ?? ActiveDrillDownContent;

    public object? ActiveScreenContent => CurrentScreen switch
    {
        "home" => Home,
        "insights" => Insights,
        "library" => Library,
        "books" => Books,
        "smart" => Smart,
        "reading" => Reading,
        "events" => Events,
        "cast" => Events,
        "wanted" => Wanted,
        "preferences" => Preferences,
        _ => null,
    };

    public bool IsLateralScreen => RailOrder.ContainsKey(CurrentScreen);

    public object? ActiveDrillDownContent => CurrentScreen switch
    {
        "detail" => Detail,
        "mangaDetail" => MangaDetail,
        "reader" => Reader,
        "bookReader" => BookReader,
        "pdfReader" => PdfReader,
        "compare" => Compare,
        "bookDetail" => BookDetail,
        "metadataEntity" => MetadataEntityDetail,
        _ => null,
    };

    [ObservableProperty]
    private DrillTransitionKind _drillTransitionKind;

    partial void OnDrillTransitionKindChanged(DrillTransitionKind value) => OnPropertyChanged(nameof(IsDrillTransitionReversed));

    public bool IsDrillTransitionReversed => DrillTransitionKind == DrillTransitionKind.Pop;

    public bool IsHome => CurrentScreen == "home";
    public bool IsInsights => CurrentScreen == "insights";
    public bool IsLibrary => CurrentScreen == "library";
    public bool IsBooks => CurrentScreen == "books";
    public bool IsBookDetail => CurrentScreen == "bookDetail";
    public bool IsBookReader => CurrentScreen == "bookReader";
    public bool IsPdfReader => CurrentScreen == "pdfReader";
    public bool IsDetail => CurrentScreen == "detail";
    public bool IsMangaDetail => CurrentScreen == "mangaDetail";
    public bool IsSmart => CurrentScreen == "smart";
    public bool IsReading => CurrentScreen == "reading";
    public bool IsEvents => CurrentScreen is "events" or "cast";
    public bool IsWanted => CurrentScreen == "wanted";

    public bool HasWantedAttention => Activity.Alerts.Any(a => a.ActionLink?.Kind == ActivityLinkKind.WantedScreen);
    public bool IsCast => CurrentScreen == "cast";
    public bool IsPreferences => CurrentScreen == "preferences";
    public bool IsReader => CurrentScreen == "reader";
    public bool IsCompare => CurrentScreen == "compare";

    public bool IsInReader => IsReader || IsBookReader || IsPdfReader || IsCompare;

    public bool IsChromeSuppressed => IsEvents && Events is { IsMapMaximized: true, ShowEventMap: true };

    public bool ShowAppChrome => !IsInReader && !IsChromeSuppressed;

    public bool IsIssueProperties => IsIssuePropertiesOverlayOpen;

    public bool IsBulkIssueProperties => IsBulkIssuePropertiesOverlayOpen;

    public bool IsBulkSeriesProperties => IsBulkSeriesPropertiesOverlayOpen;

    public bool IsBookProperties => IsBookPropertiesOverlayOpen;

    public bool IsBulkBookProperties => IsBulkBookPropertiesOverlayOpen;

    public bool IsBookSeriesProperties => IsBookSeriesPropertiesOverlayOpen;

    public bool IsMangaSeriesEditor => IsMangaSeriesEditorOverlayOpen;

    public bool IsMatrixThemeActive
    {
        get => _isMatrixThemeActive;
        private set
        {
            if (_isMatrixThemeActive != value)
            {
                _isMatrixThemeActive = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsMatrixRainVisible));
            }
        }
    }

    private bool _isMatrixThemeActive;

    public bool IsMatrixRainVisible => IsMatrixThemeActive && MatrixRainEnabled && !IsInReader;

    public bool MatrixRainEnabled
    {
        get => _matrixRainEnabled;
        private set
        {
            if (_matrixRainEnabled != value)
            {
                _matrixRainEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsMatrixRainVisible));
            }
        }
    }

    private bool _matrixRainEnabled = true;

    private void OnMatrixRainEnabledChanged() => MatrixRainEnabled = _themeService.GetMatrixRainEnabled();

    [ObservableProperty]
    private double _themeCrossfadeOpacity;

    private async void OnScheduledThemeCrossfadeRequested()
    {
        try
        {
            ThemeCrossfadeOpacity = 1;
            await Task.Delay(300);
            ThemeCrossfadeOpacity = 0;
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Theme crossfade failed ({ex.GetType().Name}) - snapping opacity back.");
            ThemeCrossfadeOpacity = 0;
        }
    }

    private void OnThemeAppliedForMatrixRain() =>
        IsMatrixThemeActive = ThemeService.IsMatrixRainTheme(_themeService.GetActiveThemeKey());

    private bool _trueBlackSuspended;

    public string CurrentScreenTitle => ScreenTitle(CurrentScreen);

    public static string ScreenTitle(string screen) => screen switch
    {
        "home" => "Home",
        "insights" => "Insights",
        "library" or "reader" or "detail" or "mangaDetail" => "Library",
        "books" or "bookDetail" or "bookReader" or "pdfReader" => "Books",
        "smart" => "Smart Lists",
        "reading" => "Reading Lists",
        "events" => "Continuity",
        "cast" => "Cast",
        "wanted" => "Wanted",
        "preferences" => "Preferences",
        _ => string.IsNullOrEmpty(screen) ? string.Empty : char.ToUpperInvariant(screen[0]) + screen[1..],
    };

    partial void OnCurrentScreenChanged(string value)
    {
        OnPropertyChanged(nameof(CurrentScreenTitle));
        if (!ReaderScreens.Contains(value))
        {
            FlushHeldToasts();
        }

        bool suspendTrueBlack = value is "reader" or "bookReader" or "pdfReader";
        if (suspendTrueBlack != _trueBlackSuspended)
        {
            _trueBlackSuspended = suspendTrueBlack;
            _themeService.SetTrueBlackReaderSuspend(suspendTrueBlack);
        }
        if (value != "compare" && Compare is { IsOpen: true })
        {
            Compare.Dispose();
        }

        OnPropertyChanged(nameof(IsCompare));

        OnPropertyChanged(nameof(ActiveScreenContent));
        OnPropertyChanged(nameof(ActiveDrillDownContent));
        OnPropertyChanged(nameof(ActiveRouteContent));
        OnPropertyChanged(nameof(IsLateralScreen));
        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(IsInsights));
        Insights.IsActive = CurrentScreen == "insights";
        OnPropertyChanged(nameof(IsLibrary));
        OnPropertyChanged(nameof(IsBooks));
        OnPropertyChanged(nameof(IsBookDetail));
        OnPropertyChanged(nameof(IsBookReader));
        OnPropertyChanged(nameof(IsPdfReader));
        OnPropertyChanged(nameof(IsInReader));
        if (!IsEvents && Events is not null) Events.IsMapMaximized = false;
        OnPropertyChanged(nameof(IsChromeSuppressed));
        OnPropertyChanged(nameof(ShowAppChrome));
        OnPropertyChanged(nameof(IsMatrixRainVisible));
        OnPropertyChanged(nameof(IsDetail));
        OnPropertyChanged(nameof(IsMangaDetail));
        OnPropertyChanged(nameof(IsSmart));
        OnPropertyChanged(nameof(IsReading));
        OnPropertyChanged(nameof(IsEvents));
        OnPropertyChanged(nameof(IsWanted));
        OnPropertyChanged(nameof(IsCast));
        OnPropertyChanged(nameof(IsPreferences));
        OnPropertyChanged(nameof(IsReader));
        OnPropertyChanged(nameof(ShowBreadcrumb));
        OnPropertyChanged(nameof(ShowShellBreadcrumb));
    }

    [RelayCommand]
    private void GoHome() => TryLeaveCurrentEditor(() =>
    {
        _ = Home.LoadFromDatabaseAsync();
        CurrentScreen = "home";
        ResetHistoryRoot("home");
    });

    private void GoLibraryWithSearch(string query) => TryLeaveCurrentEditor(() =>
    {
        Library.SearchQuery = query;
        Library.LoadFromDatabase();
        CurrentScreen = "library";
        ResetHistoryRoot("library");
    });

    private void GoLibraryWithCollection(int collectionId) => TryLeaveCurrentEditor(() =>
    {
        Library.LoadFromDatabase();
        Library.SelectCollectionById(collectionId);
        CurrentScreen = "library";
        ResetHistoryRoot("library");
    });

    public bool LoadScreensInBackground
    {
        get => _loadScreensInBackground;
        set
        {
            _loadScreensInBackground = value;
            Library.ReloadInBackground = value;
        }
    }

    private bool _loadScreensInBackground;

    private readonly Dictionary<string, (long Stamp, DateTime LoadedUtc)> _screenLoads = new();

    internal static readonly TimeSpan ScreenLoadMaxAge = TimeSpan.FromMinutes(10);

    private async Task OnCatalogDownloadsFinishedAsync()
    {
        await new CoverThumbnailService(Services.PaperbunkrDb.CreateContext).GenerateAllAsync(new Progress<(int Done, int Total)>());
        Dispatcher.UIThread.Post(() =>
        {
            if (CurrentScreen == "library")
            {
                _ = Library.LoadFromDatabaseAsync();
            }
        });
    }

    private bool NeedsLoad(string screenKey)
    {
        if (IsFresh(screenKey))
        {
            return false;
        }

        _screenLoads[screenKey] = (Paperbunkr.Data.DataChangeStamp.Current, DateTime.UtcNow);
        return true;
    }

    private bool IsFresh(string screenKey) =>
        _screenLoads.TryGetValue(screenKey, out var last)
        && last.Stamp == Paperbunkr.Data.DataChangeStamp.Current
        && DateTime.UtcNow - last.LoadedUtc < ScreenLoadMaxAge;

    [RelayCommand]
    private void GoLibrary() => TryLeaveCurrentEditor(() =>
    {
        if (!Library.IsCurrent)
        {
            if (LoadScreensInBackground)
            {
                _ = Library.LoadFromDatabaseAsync();
            }
            else
            {
                Library.LoadFromDatabase();
            }
        }
        else
        {
            Library.RefreshPluginState();
        }

        CurrentScreen = "library";
        ResetHistoryRoot("library");
    });

    [RelayCommand]
    private void GoBooks() => TryLeaveCurrentEditor(() =>
    {
        Books.AuthorFilter = null;
        Books.LoadFromDatabase();
        CurrentScreen = "books";
        ResetHistoryRoot("books");
    });

    private void GoBooksForAuthor(string author) => TryLeaveCurrentEditor(() =>
    {
        Books.ActiveStatusTab = Paperbunkr.Data.Entities.BooksStatusTab.All;
        Books.LoadFromDatabase();
        Books.AuthorFilter = author;
        CurrentScreen = "books";
        ResetHistoryRoot("books");
    });

    [RelayCommand]
    private void GoInsights() => TryLeaveCurrentEditor(() =>
    {
        CurrentScreen = "insights";
        _ = Insights.RefreshAsync();
        ResetHistoryRoot("insights");
    });

    [RelayCommand]
    private void GoSmart() => TryLeaveCurrentEditor(() =>
    {
        if (NeedsLoad("smart"))
        {
            if (LoadScreensInBackground)
            {
                _ = Smart.EnsureListLoadedAsync();
            }
            else
            {
                Smart.RefreshSidebar();
                Smart.EnsureListLoaded();
            }
        }

        CurrentScreen = "smart";
        ResetHistoryRoot("smart");
    });

    [RelayCommand]
    private void GoReading() => TryLeaveCurrentEditor(() =>
    {
        if (NeedsLoad("reading"))
        {
            Reading.InvalidateForecast();
            Reading.RefreshForVisit();
        }

        CurrentScreen = "reading";
        ResetHistoryRoot("reading");
    });

    private void GoReadingWithList(int readingListId)
    {
        Reading.RefreshSidebar();
        Reading.LoadReadingList(readingListId, triggerEntrance: true);
        CurrentScreen = "reading";
        ResetHistoryRoot("reading");
    }

    private void GoStoryEvent(int storyEventId)
    {
        GoEventsCommand.Execute(null);
        Events.LoadEvent(storyEventId);
    }

    [RelayCommand]
    private void GoEvents() => TryLeaveCurrentEditor(() =>
    {
        if (NeedsLoad("events"))
        {
            Events.RefreshSidebar();
            Events.RefreshContinuitiesSidebar();
            if (LoadScreensInBackground)
            {
                _ = Events.RefreshStoryEventCandidatesAsync();
                _ = Events.RefreshAutoLinkedUniversesAsync();
            }
            else
            {
                Events.RefreshStoryEventCandidates();
            }

            Events.RefreshPossibleDuplicates();
            Events.EnsureEventLoaded();
        }

        CurrentScreen = "events";
        ResetHistoryRoot("events");
    });

    [RelayCommand]
    private void GoCast() => TryLeaveCurrentEditor(() =>
    {
        Cast.Refresh();
        CurrentScreen = "cast";
        ResetHistoryRoot("cast");
    });

    [RelayCommand]
    private void GoWanted() => TryLeaveCurrentEditor(() =>
    {
        if (NeedsLoad("wanted"))
        {
            Wanted.Refresh();
        }

        CurrentScreen = "wanted";
        ResetHistoryRoot("wanted");
    });

    [RelayCommand]
    private void GoPreferences() => TryLeaveCurrentEditor(() =>
    {
        Preferences.EnsureLoaded();
        _ = NeedsReview.RefreshAsync();
        CurrentScreen = "preferences";
        ResetHistoryRoot("preferences");
    });

    [RelayCommand]
    private void CycleScreenForward() => CycleScreen(1);

    [RelayCommand]
    private void CycleScreenBack() => CycleScreen(-1);

    private void CycleScreen(int direction)
    {
        if (!RailOrder.TryGetValue(CurrentScreen, out int currentIndex))
        {
            return;
        }

        int count = RailOrderKeys.Length;
        int nextIndex = ((currentIndex + direction) % count + count) % count;

        switch (RailOrderKeys[nextIndex])
        {
            case "home": GoHome(); break;
            case "insights": GoInsights(); break;
            case "library": GoLibrary(); break;
            case "books": GoBooks(); break;
            case "smart": GoSmart(); break;
            case "reading": GoReading(); break;
            case "events": GoEvents(); break;
            case "cast": GoCast(); break;
            case "wanted": GoWanted(); break;
            case "preferences": GoPreferences(); break;
        }
    }

    private void GoPreferencesAnchor(string anchorKey) => TryLeaveCurrentEditor(() =>
    {
        Preferences.EnsureLoaded();
        if (Models.PreferenceIndex.Find(anchorKey) is { } entry)
        {
            Preferences.ActiveSection = entry.Section;
        }

        CurrentScreen = "preferences";
        ResetHistoryRoot("preferences");
        Preferences.RequestScrollToAnchor(anchorKey);
    });

    private void GoLibraryFoldersPreferences() => TryLeaveCurrentEditor(() =>
    {
        Preferences.EnsureLoaded();
        Preferences.ActiveSection = Models.PreferencesSection.Library;
        CurrentScreen = "preferences";
        ResetHistoryRoot("preferences");
    });

    [RelayCommand]
    private void OpenMigrationOverlay()
    {
        Migration.Open();
        IsMigrationOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseMigrationOverlay()
    {
        IsMigrationOverlayOpen = false;
        Library.ReloadAfterChange();
    }

    private void OpenSeriesDetailFromReview(int seriesId) => GoDetailForSeries(seriesId);

    private void OpenDuplicateReview()
    {
        GoPreferencesCommand.Execute(null);
        OpenLibraryHealthFromPayload("LibraryHealth/Review/Duplicates");
    }

    private void ReviewInLibraryHealth()
    {
        if (IsMigrationOverlayOpen)
        {
            CloseMigrationOverlay();
        }

        GoPreferencesCommand.Execute(null);
        Preferences.OpenLibraryHealth(LibraryHealthTab.Review);
    }

    private void OpenLibraryHealthFromPayload(string payload)
    {
        var parts = payload.Split('/', StringSplitOptions.RemoveEmptyEntries);
        LibraryHealthTab? tab = parts.Length > 1 && Enum.TryParse<LibraryHealthTab>(parts[1], ignoreCase: true, out var parsed) ? parsed : null;
        string? section = parts.Length > 2 ? parts[2] : null;
        Preferences.OpenLibraryHealth(tab, section);
    }

    [RelayCommand]
    private void OpenWelcomeOverlay(bool ceInstallDetected)
    {
        Welcome.CeInstallDetected = ceInstallDetected;
        IsWelcomeOverlayOpen = true;
    }

    private void CloseWelcomeOverlay()
    {
        IsWelcomeOverlayOpen = false;

        using var context = PaperbunkrDb.CreateContext();
        var appSettings = context.GetOrCreateAppSettings();
        appSettings.WelcomeScreenShown = true;

        if (!appSettings.WelcomeTourOffered)
        {
            appSettings.WelcomeTourOffered = true;
            IsTourOfferOpen = true;
        }

        context.SaveChanges();
    }

    [RelayCommand]
    private void TakeTour()
    {
        IsTourOfferOpen = false;
        OpenWelcomeTourOverlay();
    }

    [RelayCommand]
    private void DeclineTour() => IsTourOfferOpen = false;

    private void OpenWelcomeTourOverlay()
    {
        WelcomeTour.Open();
        IsWelcomeTourOverlayOpen = true;
    }

    private void CloseWelcomeTourOverlay() => IsWelcomeTourOverlayOpen = false;

    private void OpenReadingListPropertiesOverlay(int readingListId)
    {
        ReadingListProperties.Load(readingListId);
        IsReadingListPropertiesOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseReadingListPropertiesOverlay()
    {
        IsReadingListPropertiesOverlayOpen = false;
        Reading.EnsureListLoaded();
    }

    private void OpenCollectionPropertiesOverlay(int collectionId)
    {
        CollectionProperties.Load(collectionId);
        IsCollectionPropertiesOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseCollectionPropertiesOverlay()
    {
        IsCollectionPropertiesOverlayOpen = false;
        Library.ReloadAfterChange();
    }

    [RelayCommand]
    private void OpenNewReadingListDialog()
    {
        NewReadingList.Reset();
        IsNewReadingListDialogOpen = true;
    }

    [RelayCommand]
    private void CloseNewReadingListDialog() => IsNewReadingListDialogOpen = false;

    [RelayCommand]
    private void OpenNewReadingListDialogWithMethod(string? method)
    {
        NewReading_ResetFor(method);
        IsNewReadingListDialogOpen = true;
    }

    private void NewReading_ResetFor(string? method)
    {
        NewReadingList.Reset();
        if (!string.IsNullOrEmpty(method))
        {
            NewReadingList.SelectMethodCommand.Execute(method);
        }
    }

    private void PromptWorkspaceName(string? initial, Action<string> onName)
    {
        WorkspaceName.Begin(initial, name =>
        {
            onName(name);
            IsWorkspaceNameOverlayOpen = false;
        });
        IsWorkspaceNameOverlayOpen = true;
    }

    private void PromptLayoutName(string? initial, Action<string> onName)
    {
        WorkspaceName.Begin(initial, name =>
        {
            onName(name);
            IsWorkspaceNameOverlayOpen = false;
        }, "NAME THIS LAYOUT", "Reusing an existing name overwrites that layout.");
        IsWorkspaceNameOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseWorkspaceNameOverlay() => IsWorkspaceNameOverlayOpen = false;

    private bool IsEditorOverlayOpen =>
        IsIssuePropertiesOverlayOpen || IsBulkIssuePropertiesOverlayOpen || IsBulkSeriesPropertiesOverlayOpen
        || IsBookPropertiesOverlayOpen || IsBookMatchOverlayOpen || IsCalibreImportOverlayOpen || IsOpdsCatalogsOverlayOpen || IsBulkBookPropertiesOverlayOpen || IsBookSeriesPropertiesOverlayOpen || IsMangaSeriesEditorOverlayOpen
        || IsReadingListPropertiesOverlayOpen || IsCollectionPropertiesOverlayOpen || IsWorkspaceNameOverlayOpen
        || IsNewReadingListDialogOpen || IsNewEventDialogOpen || IsNewGoalDialogOpen || IsListOptionsOverlayOpen || IsDetailListOptionsOverlayOpen || IsEditLayoutsOverlayOpen || IsMigrationOverlayOpen || IsQuickRateOverlayOpen
        || IsPasteDataOverlayOpen || IsMergeSeriesOverlayOpen
        || IsWelcomeOverlayOpen || IsWelcomeTourOverlayOpen || IsWhatsNewOverlayOpen || Events.SmartFill.IsOpen;

    public ShortcutSheetViewModel ShortcutSheet { get; private set; } = null!;

    public bool IsShortcutSheetOpen => ShortcutSheet?.IsOpen == true;

    [RelayCommand]
    public void OpenShortcutSheet()
    {
        if (IsEditorOverlayOpen || IsQuickOpenOverlayOpen)
        {
            return;
        }

        ShortcutSheet.Open();
    }

    [RelayCommand]
    private void OpenQuickOpen()
    {
        if (IsEditorOverlayOpen || IsQuickOpenOverlayOpen)
        {
            return;
        }

        QuickOpen.Open();
        IsQuickOpenOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseQuickOpenOverlay() => IsQuickOpenOverlayOpen = false;

    private void ActivateQuickOpenEntry(Paperbunkr.App.Models.QuickOpenEntry entry)
    {
        switch (entry.Kind)
        {
            case Paperbunkr.App.Models.QuickOpenKind.Series:
                GoDetailForSeries(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.Issue:
                GoReaderForIssue(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.Book:
                GoBookDetailForBook(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.Collection:
                GoLibraryWithCollection(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.ReadingList:
                GoReadingWithList(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.SmartList:
                GoSmartCommand.Execute(null);
                Smart.LoadSmartList(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.StoryEvent:
                GoEventsCommand.Execute(null);
                Events.LoadEvent(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.CastMember:
                GoMetadataEntityByName(Enum.Parse<ComicMetadataEntityKind>(entry.Key!), entry.Primary);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.Continuity:
                GoEventsCommand.Execute(null);
                Events.LoadContinuity(entry.EntityId!.Value);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.Screen:
                (entry.Key switch
                {
                    "insights" => GoInsightsCommand,
                    "library" => GoLibraryCommand,
                    "books" => GoBooksCommand,
                    "smart" => GoSmartCommand,
                    "reading" => GoReadingCommand,
                    "events" => GoEventsCommand,
                    "cast" => GoCastCommand,
                    "wanted" => GoWantedCommand,
                    "preferences" => GoPreferencesCommand,
                    _ => GoHomeCommand,
                }).Execute(null);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.Action:
                RunQuickOpenAction(entry.Key!);
                break;
            case Paperbunkr.App.Models.QuickOpenKind.PluginCommand:
                RunQuickOpenPluginCommand(entry.Key!);
                break;
        }
    }

    private async void RunQuickOpenPluginCommand(string commandKey)
    {
        if (await QuickOpen.RunPluginCommandAsync(commandKey) is { } outcome)
        {
            ShowToastForPlugin(outcome.CommandName, outcome.Text);
        }
    }

    private void RunQuickOpenAction(string key)
    {
        if (RunDetailQuickOpenAction(key))
        {
            return;
        }

        switch (key)
        {
            case "addFolder":
                GoLibraryFoldersPreferences();
                break;
            case "customizeHome":
                GoHomeCommand.Execute(null);
                Home.OpenCustomizeCommand.Execute(null);
                break;
            case "refreshHome":
                GoHomeCommand.Execute(null);
                Home.RefreshCommand.Execute(null);
                break;
            case "addIssue":
                GoLibraryCommand.Execute(null);
                Library.EnsureLoadedNow();
                Library.OpenAddIssueCommand.Execute(null);
                break;
            case "newReadingList":
                OpenNewReadingListDialog();
                break;
            case "importCe":
                OpenMigrationOverlay();
                break;
            case "newSmartList":
                GoSmartCommand.Execute(null);
                Smart.OpenGalleryCommand.Execute(null);
                break;
            case "newEvent":
            case "newContinuity":
                GoEventsCommand.Execute(null);
                OpenNewEventDialogCommand.Execute(key == "newEvent" ? "Event" : "Continuity");
                break;
            case "allEvents":
                GoEventsCommand.Execute(null);
                if (!Events.IsWallOpen)
                {
                    Events.ToggleWallCommand.Execute(null);
                }

                break;
            case "reviewEvents":
                GoEventsCommand.Execute(null);
                if (!Events.IsSuggestionsOpen)
                {
                    Events.ToggleReviewCommand.Execute(null);
                }

                break;
            case "surpriseEvent":
                GoEventsCommand.Execute(null);
                Events.SurpriseCommand.Execute(null);
                break;
            case "allSmartLists":
                GoSmartCommand.Execute(null);
                if (!Smart.IsWallOpen)
                {
                    Smart.ToggleWallCommand.Execute(null);
                }

                break;
            case "smartEditRules":
                GoSmartCommand.Execute(null);
                Smart.EnsureListLoaded();
                if (!Smart.IsRulesOpen)
                {
                    Smart.ToggleRulesCommand.Execute(null);
                }

                break;
            case "smartDuplicate":
                GoSmartCommand.Execute(null);
                Smart.EnsureListLoaded();
                Smart.DuplicateCommand.Execute(null);
                break;
            case "smartSurprise":
                GoSmartCommand.Execute(null);
                Smart.EnsureListLoaded();
                Smart.SurpriseCommand.Execute(null);
                break;
            case "importSmartList":
                GoSmartCommand.Execute(null);
                Smart.ImportComicRackListCommand.Execute(null);
                break;
            case "continueReading":
                GoLibraryCommand.Execute(null);
                Library.EnsureLoadedNow();
                if (Library.ContinueHero is { } hero)
                {
                    Library.ContinueReadingCommand.Execute(hero);
                }

                break;
            case "showUnread":
                GoLibraryCommand.Execute(null);
                Library.SetLensCommand.Execute(Paperbunkr.Data.Entities.LibraryLens.Unread);
                break;
            case "showReading":
                GoLibraryCommand.Execute(null);
                Library.SetLensCommand.Execute(Paperbunkr.Data.Entities.LibraryLens.Reading);
                break;
            case "newsprint":
                Library.ToggleNewsprintCommand.Execute(null);
                break;
            case "addGoal":
                GoInsightsCommand.Execute(null);
                Insights.AddGoalCommand.Execute(null);
                break;
            case "insightsTrends":
                GoInsightsCommand.Execute(null);
                Insights.SelectTrendsTabCommand.Execute(null);
                break;
            case "insightsHistory":
                GoInsightsCommand.Execute(null);
                Insights.SelectHistoryTabCommand.Execute(null);
                break;
            case "insightsRecap":
                GoInsightsCommand.Execute(null);
                Insights.SelectRecapTabCommand.Execute(null);
                break;
            case "toggleStage":
                GoLibraryCommand.Execute(null);
                Library.ToggleStageCommand.Execute(null);
                break;
            case "coverSize":
                GoLibraryCommand.Execute(null);
                Library.ToggleCoverSizeCommand.Execute(null);
                break;
            case "surprise":
                GoLibraryCommand.Execute(null);
                Library.EnsureLoadedNow();
                Library.SurpriseMeCommand.Execute(null);
                break;
            case "manageCollections":
                GoLibraryCommand.Execute(null);
                Library.EnsureLoadedNow();
                Library.OpenManageCollectionsCommand.Execute(null);
                break;
            case "importFiles":
                GoLibraryCommand.Execute(null);
                Library.EnsureLoadedNow();
                Library.ImportComicFilesCommand.Execute(null);
                break;
        }
    }

    private void OnNewReadingListCreated(int listId)
    {
        IsNewReadingListDialogOpen = false;
        Reading.PlaceCreatedList(listId);
        Reading.LoadReadingList(listId, triggerEntrance: true);
        CurrentScreen = "reading";
        ResetHistoryRoot("reading");
    }

    [RelayCommand]
    private void OpenNewEventDialog(string kind)
    {
        NewEventOrContinuity.Reset(kind == "Continuity"
            ? NewEventOrContinuityViewModel.Kind.Continuity
            : NewEventOrContinuityViewModel.Kind.Event);
        IsNewEventDialogOpen = true;
    }

    [RelayCommand]
    private void OpenEditEventDialog()
    {
        if (Events.ActiveEventId is not int id)
        {
            return;
        }

        NewEventOrContinuity.LoadForEdit(NewEventOrContinuityViewModel.Kind.Event, id);
        IsNewEventDialogOpen = true;
    }

    [RelayCommand]
    private void OpenEditContinuityDialog()
    {
        if (Events.ActiveContinuityId is not int id)
        {
            return;
        }

        NewEventOrContinuity.LoadForEdit(NewEventOrContinuityViewModel.Kind.Continuity, id);
        IsNewEventDialogOpen = true;
    }

    [RelayCommand]
    private void ResumeEventSetup()
    {
        if (Events.ActiveEventId is not int id) return;
        NewEventOrContinuity.LoadGuidedSetup(NewEventOrContinuityViewModel.Kind.Event, id);
        IsNewEventDialogOpen = true;
    }

    [RelayCommand]
    private void ResumeContinuitySetup()
    {
        if (Events.ActiveContinuityId is not int id) return;
        NewEventOrContinuity.LoadGuidedSetup(NewEventOrContinuityViewModel.Kind.Continuity, id);
        IsNewEventDialogOpen = true;
    }

    [RelayCommand]
    private void EditEventFromContextMenu(StoryEventSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        Events.SelectEventCommand.Execute(summary);
        OpenEditEventDialog();
    }

    [RelayCommand]
    private void EditContinuityFromContextMenu(ContinuitySummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        Events.SelectContinuityCommand.Execute(summary);
        OpenEditContinuityDialog();
    }

    [RelayCommand]
    private void CloseNewEventDialog() => IsNewEventDialogOpen = false;

    [RelayCommand]
    private void OpenNewGoalDialog()
    {
        GoalEditor.Reset();
        IsNewGoalDialogOpen = true;
    }

    private void OpenRenewGoalDialog(int goalId)
    {
        GoalEditor.LoadFrom(goalId);
        IsNewGoalDialogOpen = true;
    }

    private void OpenFinishGoalDialog(GoalScopeKind kind, int id)
    {
        GoalEditor.StartFinishGoal(kind, id);
        IsNewGoalDialogOpen = true;
    }

    [RelayCommand]
    private void CloseNewGoalDialog() => IsNewGoalDialogOpen = false;

    private void WireListLayouts(ListLayoutsViewModel layouts, Func<Action, ListOptionsViewModel> createListOptions)
    {
        layouts.OpenListOptions = () =>
        {
            ListOptions = createListOptions(CloseListOptionsOverlay);
            IsListOptionsOverlayOpen = true;
        };
        layouts.OpenEditLayouts = () =>
        {
            EditLayouts = layouts;
            IsEditLayoutsOverlayOpen = true;
        };
        layouts.PromptForName = PromptLayoutName;
        layouts.Confirm = (message, title, confirmLabel, destructive) => Dialogs.ConfirmAsync(message, title: title, confirmLabel: confirmLabel, isDestructive: destructive);
    }

    private void WireDetailListLayouts(ListLayoutsViewModel layouts, Func<Action, DetailListOptionsViewModel> createListOptions)
    {
        layouts.CloseMenu = () => Library.ActiveDropdown = null;
        layouts.OpenListOptions = () =>
        {
            DetailListOptions = createListOptions(CloseDetailListOptionsOverlay);
            IsDetailListOptionsOverlayOpen = true;
        };
        layouts.OpenEditLayouts = () =>
        {
            EditLayouts = layouts;
            IsEditLayoutsOverlayOpen = true;
        };
        layouts.PromptForName = PromptLayoutName;
        layouts.Confirm = (message, title, confirmLabel, destructive) => Dialogs.ConfirmAsync(message, title: title, confirmLabel: confirmLabel, isDestructive: destructive);
    }

    [RelayCommand]
    private void CloseListOptionsOverlay() => IsListOptionsOverlayOpen = false;

    [RelayCommand]
    private void CloseDetailListOptionsOverlay() => IsDetailListOptionsOverlayOpen = false;

    [RelayCommand]
    private void CloseEditLayoutsOverlay() => IsEditLayoutsOverlayOpen = false;

    private void OnGoalCreated()
    {
        IsNewGoalDialogOpen = false;
        Insights.Goals.Refresh();
    }

    private void OnEventOrContinuityCreated(NewEventOrContinuityViewModel.Kind kind, int id)
    {
        IsNewEventDialogOpen = false;
        if (kind == NewEventOrContinuityViewModel.Kind.Continuity)
        {
            Events.LoadContinuity(id);
        }
        else
        {
            Events.LoadEvent(id);
        }

        CurrentScreen = "events";
        ResetHistoryRoot("events");
    }

    private void GoBookPropertiesForBook(int bookId)
    {
        BookProperties.Load(bookId);
        IsBookPropertiesOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseBookPropertiesOverlay()
    {
        IsBookPropertiesOverlayOpen = false;
        ReloadBooksSurfaceUnderneath();
    }

    private void GoBookMatchForBook(int bookId)
    {
        string title;
        string? author;
        bool skipped;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var book = Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(context.Books).FirstOrDefault(b => b.Id == bookId);
            if (book is null)
            {
                return;
            }

            (title, author, skipped) = (book.Title, book.Author, book.SkipMetadataMatch);
        }

        IsBookMatchOverlayOpen = true;
        _ = BookMatch.LoadAsync(bookId, title, author, skipped);
    }

    [RelayCommand]
    private void CloseBookMatchOverlay()
    {
        IsBookMatchOverlayOpen = false;
        ReloadBooksSurfaceUnderneath();
    }

    private void RunBookMetadataMatch(IReadOnlyList<int> bookIds)
    {
        if (bookIds.Count == 0)
        {
            return;
        }

        var job = Activity.StartJob(ActivityJobKind.SyncMetadata, $"Matching {bookIds.Count} book{(bookIds.Count == 1 ? string.Empty : "s")}", cancellable: true);
        _ = Task.Run(async () =>
        {
            try
            {
                var progress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, $"Matched {p.Done} of {p.Total}"));
                var result = await new Paperbunkr.App.Services.BookMetadataMatchService().RunBulkAsync(bookIds, progress, job.CancellationToken);
                job.Succeed(result.Describe(), itemsProcessed: bookIds.Count, itemsFailed: result.Failed);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                job.Fail("Matching stopped: " + ex.Message, ex: ex);
            }
            finally
            {
                job.Dispose();
                Avalonia.Threading.Dispatcher.UIThread.Post(ReloadBooksSurfaceUnderneath);
            }
        });
    }

    private void GoReaderForBookId(int bookId)
    {
        using var context = PaperbunkrDb.CreateContext();
        if (context.Books.Find(bookId) is { } book)
        {
            GoBookReaderForBook(bookId, book.Format);
        }
    }

    private void GoBulkBookPropertiesForBooks(IReadOnlyList<int> bookIds)
    {
        if (bookIds.Count == 0)
        {
            return;
        }

        BulkBookProperties.Load(bookIds);
        IsBulkBookPropertiesOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseBulkBookPropertiesOverlay()
    {
        IsBulkBookPropertiesOverlayOpen = false;
        ReloadBooksSurfaceUnderneath();
        if (IsSmart)
        {
            Smart.RefreshSidebar();
        }
    }

    private void GoBookSeriesPropertiesForSeries(int bookSeriesId)
    {
        BookSeriesProperties.Load(bookSeriesId);
        IsBookSeriesPropertiesOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseBookSeriesPropertiesOverlay()
    {
        IsBookSeriesPropertiesOverlayOpen = false;
        ReloadBooksSurfaceUnderneath();
    }

    private void ReloadBooksSurfaceUnderneath()
    {
        if (IsBookDetail)
        {
            BookDetail.ReloadCurrent();
        }
        else
        {
            Books.LoadFromDatabase();
        }
    }

    private void OpenQuickRateOverlay(int issueId)
    {
        QuickRate.Load(issueId);
        IsQuickRateOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseQuickRateOverlay()
    {
        IsQuickRateOverlayOpen = false;
        Library.ReloadAfterChange();
    }

    private void OpenDesignShowcaseOverlay() => IsDesignShowcaseOverlayOpen = true;

    [RelayCommand]
    private void CloseDesignShowcaseOverlay() => IsDesignShowcaseOverlayOpen = false;

    [RelayCommand]
    private void Undo()
    {
        string? description = _history.Undo(PaperbunkrDb.CreateContext);
        RefreshAfterHistoryChange();
        string detail = description ?? "There's no metadata edit left to undo.";
        if (description is not null && Services.ReadingListHealingCoordinator.Summary(_history.LastHealingResult) is { } healing)
        {
            detail += $" {healing}";
        }

        ShowToast(description is null ? "Nothing to undo" : "Undone", detail);
    }

    [RelayCommand]
    private void Redo()
    {
        string? description = _history.Redo(PaperbunkrDb.CreateContext);
        RefreshAfterHistoryChange();
        string detail = description ?? "There's no undone edit left to redo.";
        if (description is not null && Services.ReadingListHealingCoordinator.Summary(_history.LastHealingResult) is { } healing)
        {
            detail += $" {healing}";
        }

        ShowToast(description is null ? "Nothing to redo" : "Redone", detail);
    }

    private void RefreshAfterHistoryChange()
    {
        if ((IsDetail || IsMangaDetail) && _currentDetailSeriesId is int seriesId)
        {
            NavigateToDetailCore(seriesId);
        }
        else if (IsLibrary)
        {
            Library.ReloadAfterChange();
        }
        else if (IsBookDetail)
        {
            BookDetail.ReloadCurrentBook();
        }
        else if (IsBooks)
        {
            Books.LoadFromDatabase();
        }
    }

    private void TryLeaveCurrentEditor(Action navigate)
    {
        bool hasUnsavedChanges = (IsIssueProperties && IssueProperties.HasUnsavedChanges())
            || (IsBulkIssueProperties && BulkIssueProperties.HasUnsavedChanges())
            || (IsBulkSeriesProperties && BulkSeriesProperties.HasUnsavedChanges())
            || (IsBookProperties && BookProperties.HasUnsavedChanges())
            || (IsBulkBookProperties && BulkBookProperties.HasUnsavedChanges())
            || (IsBookSeriesProperties && BookSeriesProperties.HasUnsavedChanges())
            || (IsMangaSeriesEditor && MangaSeriesEditor.HasUnsavedChanges());

        void LeaveAndNavigate()
        {
            IsIssuePropertiesOverlayOpen = false;
            IsBulkIssuePropertiesOverlayOpen = false;
            IsBulkSeriesPropertiesOverlayOpen = false;
            IsBookPropertiesOverlayOpen = false;
            IsBulkBookPropertiesOverlayOpen = false;
            IsBookSeriesPropertiesOverlayOpen = false;
            IsMangaSeriesEditorOverlayOpen = false;
            navigate();
        }

        if (!hasUnsavedChanges)
        {
            LeaveAndNavigate();
            return;
        }

        _pendingNavigation = LeaveAndNavigate;
        IsDiscardConfirmOpen = true;
    }

    private Action? _pendingNavigation;

    [ObservableProperty]
    private bool _isDiscardConfirmOpen;

    [RelayCommand]
    private void ConfirmDiscard()
    {
        IsDiscardConfirmOpen = false;
        var navigate = _pendingNavigation;
        _pendingNavigation = null;
        navigate?.Invoke();
    }

    [RelayCommand]
    private void CancelDiscard()
    {
        IsDiscardConfirmOpen = false;
        _pendingNavigation = null;
    }

    private int? _currentDetailSeriesId;

    private int? _currentReaderIssueId;

    private int? _currentBookDetailBookId;

    private int? _currentBookReaderBookId;

    private static bool IsMangaFamily(ContentType contentType) => ContentTypeFamily.IsManga(contentType);

    private static ContentType LookupContentType(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Series.Where(s => s.Id == seriesId).Select(s => s.ContentType).FirstOrDefault();
    }

    private bool LoadDetailSeries(int seriesId)
    {
        _currentDetailSeriesId = seriesId;
        bool isManga = IsMangaFamily(LookupContentType(seriesId));
        if (isManga)
        {
            MangaDetail.LoadSeries(seriesId);
        }
        else
        {
            Detail.LoadSeries(seriesId);
        }

        return isManga;
    }

    private void ReloadDetailAfterIssueEdit()
    {
        if (_currentDetailSeriesId is int seriesId)
        {
            NavigateToDetailCore(seriesId);
        }
    }

    private void CloseIssuePropertiesOverlayAndReload()
    {
        IsIssuePropertiesOverlayOpen = false;
        ReloadDetailAfterIssueEdit();
    }

    private void CloseBulkIssuePropertiesOverlayAndReload()
    {
        IsBulkIssuePropertiesOverlayOpen = false;
        ReloadDetailAfterIssueEdit();
        if (IsSmart)
        {
            Smart.RefreshSidebar();
        }
    }

    private void CloseBulkSeriesPropertiesOverlayAndReload()
    {
        IsBulkSeriesPropertiesOverlayOpen = false;
        Library.ReloadAfterChange();
        Library.ClearSeriesSelectionCommand.Execute(null);
    }

    private void GoDetailForSeries(int seriesId) => RunDrill(DrillTransitionKind.Push, $"series-cover:{seriesId}", () =>
    {
        NavigateToDetailCore(seriesId);
        PushHistory(BuildDetailEntry(seriesId));
    });

    private void NavigateToDetailCore(int seriesId) => CurrentScreen = LoadDetailSeries(seriesId) ? "mangaDetail" : "detail";

    private NavigationEntry BuildDetailEntry(int seriesId) => new(
        CurrentScreen,
        CurrentScreen == "mangaDetail" ? NavigationEntryKind.MangaSeries : NavigationEntryKind.Series,
        seriesId,
        CurrentScreen == "mangaDetail" ? MangaDetail.HeaderTitle : Detail.HeaderTitle);

    private void GoNewIssuePropertiesForPlaceholder(int issueId, int seriesId, bool deleteIfUnedited)
    {
        GoDetailForSeries(seriesId);
        IssueProperties.Load(issueId, deleteIfUnedited);
        IsIssuePropertiesOverlayOpen = true;
    }

    private void GoReaderForIssue(int issueId) => RunDrill(DrillTransitionKind.Push, $"issue-cover:{issueId}", () =>
    {
        NavigateToReaderCore(issueId, readingListId: null);
        PushHistory(new NavigationEntry("reader", NavigationEntryKind.Issue, issueId, Reader.IssueTitle));
    });

    private void NavigateToReaderCore(int issueId, int? readingListId, int? startPage = null, int? storyEventId = null, Services.Reader.ReadingQueue? queue = null)
    {
        SelectReaderStore(issueId);
        _currentReaderIssueId = issueId < 0 ? null : issueId;
        if (issueId >= 0)
        {
            Detail.SetReadingIssueId(issueId);
        }

        if (readingListId is int listId)
        {
            Reader.LoadIssue(issueId, listId, startPage);
        }
        else
        {
            Reader.LoadIssue(issueId, startPage: startPage, storyEventId: storyEventId, queue: queue);
        }

        CurrentScreen = "reader";
    }

    private void GoReaderForIssueAtPage(int issueId, int pageNumber) => RunDrill(DrillTransitionKind.Push, $"issue-cover:{issueId}", () =>
    {
        NavigateToReaderCore(issueId, readingListId: null, startPage: pageNumber);
        PushHistory(new NavigationEntry("reader", NavigationEntryKind.Issue, issueId, Reader.IssueTitle));
    });

    public void OpenReaderForPlugin(int issueId) => GoReaderForIssue(issueId);

    public bool IsIssueOpenInReaderForPlugin(int issueId) => CurrentScreen == "reader" && Reader.LoadedIssue?.Id == issueId;

    public void OpenIssuePropertiesForPlugin(int issueId, int seriesId, bool deleteIfUnedited) =>
        GoNewIssuePropertiesForPlaceholder(issueId, seriesId, deleteIfUnedited);

    private void GoReaderForIssueInReadingList(int issueId, int readingListId) => RunDrill(DrillTransitionKind.Push, $"issue-cover:{issueId}", () =>
    {
        NavigateToReaderCore(issueId, readingListId);
        PushHistory(new NavigationEntry("reader", NavigationEntryKind.Issue, issueId, Reader.IssueTitle));
    });

    private void GoReaderForIssueInStoryEvent(int issueId, int storyEventId) => RunDrill(DrillTransitionKind.Push, $"issue-cover:{issueId}", () =>
    {
        NavigateToReaderCore(issueId, readingListId: null, storyEventId: storyEventId);
        PushHistory(new NavigationEntry("reader", NavigationEntryKind.Issue, issueId, Reader.IssueTitle));
    });

    private void GoBookDetailForBook(int bookId) => RunDrill(DrillTransitionKind.Push, sharedKey: $"book-cover:{bookId}", () =>
    {
        NavigateToBookDetailCore(bookId);
        PushHistory(new NavigationEntry("bookDetail", NavigationEntryKind.Book, bookId, BookDetail.HeaderTitle));
    });

    private void NavigateToBookDetailCore(int bookId)
    {
        _currentBookDetailBookId = bookId;
        BookDetail.LoadBook(bookId);
        CurrentScreen = "bookDetail";
    }

    private void GoBookSeriesDetailForSeries(int bookSeriesId) => RunDrill(DrillTransitionKind.Push, sharedKey: null, () =>
    {
        NavigateToBookSeriesDetailCore(bookSeriesId);
        PushHistory(new NavigationEntry("bookDetail", NavigationEntryKind.BookSeries, bookSeriesId, BookDetail.HeaderTitle));
    });

    private void NavigateToBookSeriesDetailCore(int bookSeriesId)
    {
        _currentBookDetailBookId = null;
        BookDetail.LoadSeries(bookSeriesId);
        CurrentScreen = "bookDetail";
    }

    private void GoMetadataEntityDetail(ComicMetadataEntityKind kind, int entityId, int? continuityId = null) => RunDrill(DrillTransitionKind.Push, sharedKey: null, () =>
    {
        NavigateToMetadataEntityDetailCore(kind, entityId, continuityId);
        using var context = PaperbunkrDb.CreateContext();
        string label = Paperbunkr.Data.Metadata.EntityNameLookup.Name(context, kind, entityId) ?? kind.ToString();
        PushHistory(new NavigationEntry("metadataEntity", ToNavigationEntryKind(kind), entityId, label, continuityId));
    });

    private void NavigateToMetadataEntityDetailCore(ComicMetadataEntityKind kind, int entityId, int? continuityId = null, bool returning = false)
    {
        MetadataEntityDetail.Load(kind, entityId, continuityId, returning);
        CurrentScreen = "metadataEntity";
    }

    private static NavigationEntryKind ToNavigationEntryKind(ComicMetadataEntityKind kind) => kind switch
    {
        ComicMetadataEntityKind.Character => NavigationEntryKind.Character,
        ComicMetadataEntityKind.Team => NavigationEntryKind.Team,
        ComicMetadataEntityKind.Location => NavigationEntryKind.Location,
        ComicMetadataEntityKind.Creator => NavigationEntryKind.Creator,
        ComicMetadataEntityKind.Publisher => NavigationEntryKind.Publisher,
        _ => NavigationEntryKind.Character,
    };

    private static ComicMetadataEntityKind ToComicMetadataEntityKind(NavigationEntryKind kind) => kind switch
    {
        NavigationEntryKind.Team => ComicMetadataEntityKind.Team,
        NavigationEntryKind.Location => ComicMetadataEntityKind.Location,
        NavigationEntryKind.Creator => ComicMetadataEntityKind.Creator,
        NavigationEntryKind.Publisher => ComicMetadataEntityKind.Publisher,
        _ => ComicMetadataEntityKind.Character,
    };

    private void GoCompare(int issueAId, IReadOnlyList<int> otherIds) => RunDrill(DrillTransitionKind.Push, sharedKey: null, () =>
    {
        if (!Compare.Open(issueAId, otherIds))
        {
            return;
        }

        CurrentScreen = "compare";
        PushHistory(new NavigationEntry("compare", NavigationEntryKind.Issue, issueAId, "Compare", otherIds.FirstOrDefault(id => id != issueAId)));
    });

    private void GoBookReaderForBook(int bookId, BookFormat format) => GoBookReaderForBook(bookId, format, null);

    private void GoBookReaderForBook(int bookId, BookFormat format, BookPosition? startAt) => RunDrill(DrillTransitionKind.Push, sharedKey: null, () =>
    {
        NavigateToBookReaderCore(bookId, format, startAt);
        PushHistory(new NavigationEntry(CurrentScreen, NavigationEntryKind.Book, bookId, LookupBookTitle(bookId)));
    });

    private void NavigateToBookReaderCore(int bookId, BookFormat format, BookPosition? startAt)
    {
        _currentBookReaderBookId = bookId;
        if (format == BookFormat.Pdf)
        {
            PdfReader.LoadBook(bookId, startAt);
            CurrentScreen = "pdfReader";
        }
        else
        {
            BookReader.LoadBook(bookId, startAt);
            CurrentScreen = "bookReader";
        }
    }

    private static string LookupBookTitle(int bookId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Books.Where(b => b.Id == bookId).Select(b => b.Title).FirstOrDefault() ?? "Unknown";
    }

    private void ResetHistoryRoot(string railScreenKey)
    {
        _navigationHistory.ResetRoot(railScreenKey);
        AfterNavigationChanged();
    }

    private void PushHistory(NavigationEntry entry)
    {
        _navigationHistory.Push(entry);
        AfterNavigationChanged();
    }

    private void RunDrill(DrillTransitionKind kind, string? sharedKey, Action swap)
    {
        DrillTransitionKind = kind;
        _pendingDrillKind = kind;
        _ = _runDrillTransition(sharedKey, swap);

        _pendingDrillKind = DrillTransitionKind.None;
    }

    private string? CurrentDrillSharedKey() => CurrentScreen switch
    {
        "detail" or "mangaDetail" when _currentDetailSeriesId is int seriesId => $"series-cover:{seriesId}",
        "reader" when _currentReaderIssueId is int issueId => $"issue-cover:{issueId}",
        _ => null,
    };

    private void AfterNavigationChanged()
    {
        OnPropertyChanged(nameof(CanNavigateBack));
        OnPropertyChanged(nameof(CanNavigateForward));
        OnPropertyChanged(nameof(BreadcrumbTrail));
        OnPropertyChanged(nameof(RootScreenLabel));
        PersistLastScreen();
    }

    private void PersistLastScreen()
    {
        int? entityId = CurrentScreen switch
        {
            "detail" or "mangaDetail" => _currentDetailSeriesId,
            "reader" => _currentReaderIssueId,
            "bookDetail" => _currentBookDetailBookId,
            "bookReader" or "pdfReader" => _currentBookReaderBookId,
            _ => null,
        };

        using var quiet = Paperbunkr.Data.DataChangeStamp.Suppress();
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.LastScreenKey = CurrentScreen == "compare" ? "library" : CurrentScreen;
        settings.LastScreenEntityId = entityId;
        context.SaveChanges();
    }

    public async Task CheckForUpdatesOnStartupAsync()
    {
        bool shouldCheck;
        using (var context = PaperbunkrDb.CreateContext())
        {
            shouldCheck = context.GetOrCreateAppSettings().CheckForUpdatesOnStartup;
        }

        if (!shouldCheck)
        {
            return;
        }

        UpdateInfo info;
        try
        {
            info = await _updateService.CheckForUpdatesAsync();
        }
        catch (Exception)
        {
            return;
        }

        if (info.Status != UpdateStatus.UpdateAvailable
            || info.Updates is not { Count: > 0 } updates
            || updates[0] is not { Version: { } version } update)
        {
            return;
        }

        PreferencesScreenViewModel.RaiseUpdateAvailableAlert(Activity, version.ToString());

        Dispatcher.UIThread.Post(() =>
        {
            Update.Show(update);
            IsUpdateAvailableOverlayOpen = true;
        });
    }

    private void CloseUpdateAvailableOverlay() => IsUpdateAvailableOverlayOpen = false;

    public enum StartupFirstLook
    {
        Welcome,
        WhatsNew,
        UpdateCheck,
    }

    public static StartupFirstLook DecideFirstLook(bool welcomeScreenShown, string? lastRunVersion, Version currentVersion)
    {
        if (!welcomeScreenShown)
        {
            return StartupFirstLook.Welcome;
        }

        if (!string.IsNullOrWhiteSpace(lastRunVersion)
            && Version.TryParse(lastRunVersion, out var since)
            && ReleaseVersion.IsNewerThan(currentVersion, since))
        {
            return StartupFirstLook.WhatsNew;
        }

        return StartupFirstLook.UpdateCheck;
    }

    public async Task ShowWhatsNewOrCheckForUpdatesAsync()
    {
        try
        {
            string? lastRunVersion;
            bool welcomeShown;
            using (var context = PaperbunkrDb.CreateContext())
            {
                var settings = context.GetOrCreateAppSettings();
                lastRunVersion = settings.LastRunVersion;
                welcomeShown = settings.WelcomeScreenShown;
            }

            var decision = DecideFirstLook(welcomeShown, lastRunVersion, ReleaseVersion.Current);
            if (decision == StartupFirstLook.WhatsNew)
            {
                var entries = WhatsNewOverlayViewModel.SelectEntriesSince(ChangelogParser.LoadBundledEntries(), lastRunVersion);
                if (entries.Count > 0)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        WhatsNew.Show(entries, currentEntryOnly: false);
                        IsWhatsNewOverlayOpen = true;
                    });
                }
            }
            else if (decision == StartupFirstLook.UpdateCheck)
            {
                await CheckForUpdatesOnStartupAsync();
            }
        }
        finally
        {
            PersistLastRunVersion();
        }
    }

    public void PersistLastRunVersion()
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            var settings = context.GetOrCreateAppSettings();
            string current = ReleaseVersion.Current.ToString();
            if (settings.LastRunVersion != current)
            {
                settings.LastRunVersion = current;
                context.SaveChanges();
            }
        }
        catch (Exception)
        {
        }
    }

    private void CloseWhatsNewOverlay() => IsWhatsNewOverlayOpen = false;

    public void OpenWhatsNewOverlayCurrentOnly()
    {
        var current = ChangelogSelection.Current(ChangelogParser.LoadBundledEntries(), ReleaseVersion.Current);
        if (current is null)
        {
            return;
        }

        WhatsNew.Show([current], currentEntryOnly: true);
        IsWhatsNewOverlayOpen = true;
    }

    private void GoAboutFromWhatsNew()
    {
        GoPreferencesCommand.Execute(null);
        Preferences.GoAboutCommand.Execute(null);
    }

    private async Task DownloadUpdateAsync(AppCastItem item)
    {
        using var job = Activity.StartJob(ActivityJobKind.Update, "Downloading update", cancellable: false);

        string downloadPath = await _updateService.DownloadUpdatesAsync(item, pct => job.Report(pct, 100, $"{pct}%"));

        job.Succeed("Update downloaded", new ActivityLink(ActivityLinkKind.UpdateChangelog));

        ToastRequest? readyToast = null;
        var restartCommand = new AsyncRelayCommand(async () =>
        {
            if (!await Reading.Review.ConfirmExitAsync()) return;
            if (_updateService.ApplyUpdatesAndRestart(item, downloadPath) is string failure)
            {
                Activity.RaiseAlert(new ActivityAlert
                {
                    Severity = ActivityAlertSeverity.Error,
                    Title = "Update couldn't be installed",
                    Detail = failure,
                    DedupeKey = "update-install-failed",
                });
            }
        });
        var laterCommand = new RelayCommand(() => CloseToast(readyToast!));
        var whatsNewCommand = new RelayCommand(() =>
        {
            GoPreferencesCommand.Execute(null);
            Preferences.GoAboutCommand.Execute(null);
            Preferences.RequestScrollToAnchor("about.changelog");
            CloseToast(readyToast!);
        });
        readyToast = new ToastRequest("Update ready", "Restart to apply the update.", ToastSeverity.Info,
            new[] { new ToastAction("Restart", restartCommand), new ToastAction("Later", laterCommand), new ToastAction("What's New", whatsNewCommand) });
        ShowToast(readyToast);
    }

    private void GoToRootScreen(string rootScreenKey, string? sharedKey = null)
    {
        switch (rootScreenKey)
        {
            case "library":
                if (Library.IsCurrent)
                {
                    Library.RefreshPluginState();
                }
                else if (LoadScreensInBackground)
                {
                    _ = Library.LoadFromDatabaseAsync();
                }
                else
                {
                    Library.LoadFromDatabase();
                }

                Library.RequestScrollIntoView(sharedKey);
                CurrentScreen = "library";
                break;
            case "books":
                Books.LoadFromDatabase();
                CurrentScreen = "books";
                break;
            case "insights":
                CurrentScreen = "insights";
                _ = Insights.RefreshAsync();
                break;
            case "smart":
                if (!IsFresh("smart"))
                {
                    Smart.EnsureListLoaded();
                }

                CurrentScreen = "smart";
                break;
            case "reading":
                if (!IsFresh("reading"))
                {
                    Reading.EnsureListLoaded();
                }

                CurrentScreen = "reading";
                break;
            case "events":
                if (!IsFresh("events"))
                {
                    Events.EnsureEventLoaded();
                }

                CurrentScreen = "events";
                break;
            case "cast":
                Cast.Refresh();
                CurrentScreen = "cast";
                break;
            case "wanted":
                if (NeedsLoad("wanted"))
                {
                    Wanted.Refresh();
                }

                CurrentScreen = "wanted";
                break;
            case "preferences":
                Preferences.EnsureLoaded();
                CurrentScreen = "preferences";
                break;
            default:
                Home.LoadFromDatabase();
                CurrentScreen = "home";
                break;
        }
    }

    private void ReplayEntry(NavigationEntry entry)
    {
        switch (entry.ScreenKey)
        {
            case "detail":
            case "mangaDetail":
                NavigateToDetailCore(entry.EntityId);
                break;
            case "reader":
                NavigateToReaderCore(entry.EntityId, readingListId: null);
                break;
            case "bookDetail":
                if (entry.Kind == NavigationEntryKind.BookSeries)
                {
                    NavigateToBookSeriesDetailCore(entry.EntityId);
                }
                else
                {
                    NavigateToBookDetailCore(entry.EntityId);
                }

                break;
            case "compare":
                if (entry.SecondaryEntityId is int other && Compare.Open(entry.EntityId, [other]))
                {
                    CurrentScreen = "compare";
                }
                else
                {
                    GoToRootScreen(_navigationHistory.RootScreenKey, sharedKey: null);
                }

                break;
            case "bookReader":
                NavigateToBookReaderCore(entry.EntityId, BookFormat.Epub, startAt: null);
                break;
            case "pdfReader":
                NavigateToBookReaderCore(entry.EntityId, BookFormat.Pdf, startAt: null);
                break;
            case "metadataEntity":
                NavigateToMetadataEntityDetailCore(ToComicMetadataEntityKind(entry.Kind), entry.EntityId, entry.SecondaryEntityId, returning: true);
                break;
        }
    }

    [RelayCommand(CanExecute = nameof(CanNavigateBack))]
    private void NavigateBack() => TryLeaveCurrentEditor(() =>
    {
        var sharedKey = CurrentDrillSharedKey();
        RunDrill(DrillTransitionKind.Pop, sharedKey, () =>
        {
            var entry = _navigationHistory.Back();
            if (entry is null)
            {
                GoToRootScreen(_navigationHistory.RootScreenKey, sharedKey);
            }
            else
            {
                ReplayEntry(entry);
            }

            AfterNavigationChanged();
        });
    });

    [RelayCommand(CanExecute = nameof(CanNavigateForward))]
    private void NavigateForward() => TryLeaveCurrentEditor(() =>
    {
        var sharedKey = CurrentDrillSharedKey();
        RunDrill(DrillTransitionKind.Push, sharedKey, () =>
        {
            var entry = _navigationHistory.Forward();
            if (entry is not null)
            {
                ReplayEntry(entry);
            }

            AfterNavigationChanged();
        });
    });

    public bool CanNavigateBack => _navigationHistory.CanGoBack;

    public bool CanNavigateForward => _navigationHistory.CanGoForward;

    public bool ShowBreadcrumb => IsDetail || IsMangaDetail || IsBookDetail;

    public bool ShowShellBreadcrumb => IsBookDetail;

    public IReadOnlyList<NavigationEntry> BreadcrumbTrail => _navigationHistory.BreadcrumbTrail;

    private static readonly Dictionary<string, string> RailScreenLabels = new()
    {
        ["home"] = "Home",
        ["insights"] = "Insights",
        ["library"] = "Library",
        ["books"] = "Books",
        ["smart"] = "Smart Lists",
        ["reading"] = "Reading Lists",
        ["events"] = "Continuity",
        ["cast"] = "The cast",
        ["wanted"] = "Wanted",
        ["preferences"] = "Preferences",
    };

    public string RootScreenLabel => RailScreenLabels.TryGetValue(_navigationHistory.RootScreenKey, out string? label) ? label : "Home";

    [RelayCommand]
    private void NavigateToBreadcrumbIndex(int index) => TryLeaveCurrentEditor(() =>
    {
        var sharedKey = CurrentDrillSharedKey();
        RunDrill(DrillTransitionKind.Pop, sharedKey, () =>
        {
            var entry = _navigationHistory.JumpTo(index);
            if (entry is null)
            {
                GoToRootScreen(_navigationHistory.RootScreenKey, sharedKey);
            }
            else
            {
                ReplayEntry(entry);
            }

            AfterNavigationChanged();
        });
    });

    public void OpenDeepLink(NavigationCliTarget target)
    {
        switch (target.Kind)
        {
            case "series":
                _navigationHistory.ResetRoot("library");
                GoDetailForSeries(target.Id);
                break;
            case "issue":
                _navigationHistory.ResetRoot("library");
                GoReaderForIssue(target.Id);
                break;
            case "book":
                _navigationHistory.ResetRoot("books");
                GoBookDetailForBook(target.Id);
                break;
            case "collection":
                GoLibraryWithCollection(target.Id);
                break;
        }
    }

    public void OpenFilePath(string path)
    {
        using var context = PaperbunkrDb.CreateContext();
        var existing = context.Issues.FirstOrDefault(i => i.FilePath == path);
        if (existing is not null)
        {
            _navigationHistory.ResetRoot("library");
            GoReaderForIssue(existing.Id);
            return;
        }

        if (Services.Reader.QuickReaderFormats.IsComicArchive(path) && File.Exists(path))
        {
            _navigationHistory.ResetRoot("library");
            OpenExternalFile(path);
            return;
        }

        try
        {
            var result = new LibraryFolderScanner()
                .ImportNewFilesAsync(new[] { path }, new Progress<(int Done, int Total)>(), CancellationToken.None)
                .GetAwaiter().GetResult();

            if (result.AddedIssueIds.Count == 1)
            {
                _navigationHistory.ResetRoot("library");
                GoReaderForIssue(result.AddedIssueIds[0]);
                return;
            }
        }
        catch
        {
        }

        RestoreLastScreen();
        ShowToast("Couldn't open file", "That file couldn't be added to your library.");
    }

    public void OpenBookFilePath(string path, BookFormat format)
    {
        using var context = PaperbunkrDb.CreateContext();
        var existing = context.Books.FirstOrDefault(b => b.FilePath == path);
        if (existing is not null)
        {
            _navigationHistory.ResetRoot("books");
            GoBookReaderForBook(existing.Id, existing.Format);
            return;
        }

        try
        {
            var result = new BookFolderScanService()
                .ImportNewFilesAsync(new[] { path }, new Progress<(int Done, int Total)>(), CancellationToken.None)
                .GetAwaiter().GetResult();

            if (result.AddedBookIds.Count == 1)
            {
                _navigationHistory.ResetRoot("books");
                GoBookReaderForBook(result.AddedBookIds[0], format);
                return;
            }
        }
        catch
        {
        }

        RestoreLastScreen();
        ShowToast("Couldn't open file", "That file couldn't be added to your library.");
    }

    public void RestoreLastScreen()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();

        if (!settings.RestoreSessionOnStartup)
        {
            GoHome();
            return;
        }

        try
        {
            switch (settings.LastScreenKey)
            {
                case "detail" or "mangaDetail" when settings.LastScreenEntityId is int seriesId
                    && context.Series.Any(s => s.Id == seriesId):
                    _navigationHistory.ResetRoot("library");
                    GoDetailForSeries(seriesId);
                    return;
                case "reader" when settings.LastScreenEntityId is int issueId
                    && context.Issues.Any(i => i.Id == issueId):
                    _navigationHistory.ResetRoot("library");
                    GoReaderForIssue(issueId);
                    return;
                case "bookDetail" when settings.LastScreenEntityId is int detailBookId
                    && context.Books.Any(b => b.Id == detailBookId):
                    _navigationHistory.ResetRoot("books");
                    GoBookDetailForBook(detailBookId);
                    return;
                case "bookReader" when settings.LastScreenEntityId is int epubId
                    && context.Books.Any(b => b.Id == epubId):
                    _navigationHistory.ResetRoot("books");
                    GoBookReaderForBook(epubId, BookFormat.Epub);
                    return;
                case "pdfReader" when settings.LastScreenEntityId is int pdfId
                    && context.Books.Any(b => b.Id == pdfId):
                    _navigationHistory.ResetRoot("books");
                    GoBookReaderForBook(pdfId, BookFormat.Pdf);
                    return;
                case "library":
                    GoLibrary();
                    return;
                case "books":
                    GoBooks();
                    return;
                case "insights":
                    GoInsights();
                    return;
                case "smart":
                    GoSmart();
                    return;
                case "reading":
                    GoReading();
                    return;
                case "events":
                    GoEvents();
                    return;
                case "cast":
                    GoCast();
                    return;
                case "wanted":
                    GoWanted();
                    return;
                case "preferences":
                    GoPreferences();
                    return;
                default:
                    DiagnosticsService.LogMilestone(
                        $"RestoreLastScreen: no usable last screen ('{settings.LastScreenKey}', entity {settings.LastScreenEntityId}) - defaulting to Home.");
                    GoHome();
                    return;
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"RestoreLastScreen failed ({ex.GetType().Name}: {ex.Message}) - defaulting to Home.");
            GoHome();
        }
    }

    private void GoIssuePropertiesForIssue(int issueId)
    {
        IssueProperties.Load(issueId);
        IsIssuePropertiesOverlayOpen = true;
    }

    private void GoBulkIssuePropertiesForIssues(IReadOnlyList<int> issueIds)
    {
        BulkIssueProperties.Load(issueIds);
        IsBulkIssuePropertiesOverlayOpen = true;
    }

    private void GoBulkSeriesPropertiesForSeries(IReadOnlyList<int> seriesIds)
    {
        BulkSeriesProperties.Load(seriesIds);
        IsBulkSeriesPropertiesOverlayOpen = true;
    }

    [RelayCommand]
    private void CloseIssuePropertiesOverlay() => IssueProperties.CancelCommand.Execute(null);

    [RelayCommand]
    private void CloseBulkIssuePropertiesOverlay() => BulkIssueProperties.CancelCommand.Execute(null);

    private void GoMangaSeriesEditorForSeries(int seriesId)
    {
        IsMangaSeriesEditorOverlayOpen = MangaSeriesEditor.Load(seriesId);
    }

    private void CloseMangaSeriesEditorOverlayAndReload()
    {
        IsMangaSeriesEditorOverlayOpen = false;
        ReloadDetailAfterIssueEdit();
    }

    [RelayCommand]
    private void CloseMangaSeriesEditorOverlay() => MangaSeriesEditor.CancelCommand.Execute(null);

    [RelayCommand]
    private void CloseBulkSeriesPropertiesOverlay() => BulkSeriesProperties.CancelCommand.Execute(null);

    [RelayCommand]
    private void Escape()
    {
        if (Events.SmartFill.IsOpen) { Events.SmartFill.CloseCommand.Execute(null); return; }
        if (IsNewEventDialogOpen && NewEventOrContinuity.DraftSources.IsOpen) { NewEventOrContinuity.DraftSources.CloseCommand.Execute(null); return; }
        if (ActivityCenter.IsOpen)
        {
            ActivityCenter.CloseCommand.Execute(null);
            return;
        }

        if (ShortcutSheet.IsOpen)
        {
            ShortcutSheet.CloseCommand.Execute(null);
        }
        else if (IsQuickOpenOverlayOpen)
        {
            CloseQuickOpenOverlay();
        }
        else if (IsWhatsNewOverlayOpen)
        {
            CloseWhatsNewOverlay();
        }
        else if (IsMigrationOverlayOpen)
        {
            CloseMigrationOverlay();
        }
        else if (IsWelcomeOverlayOpen)
        {
            Welcome.SkipCommand.Execute(null);
        }
        else if (IsTourOfferOpen)
        {
            DeclineTour();
        }
        else if (IsWelcomeTourOverlayOpen)
        {
            WelcomeTour.SkipCommand.Execute(null);
        }
        else if (IsNewReadingListDialogOpen)
        {
            CloseNewReadingListDialog();
        }
        else if (IsNewEventDialogOpen)
        {
            CloseNewEventDialog();
        }
        else if (IsNewGoalDialogOpen)
        {
            CloseNewGoalDialog();
        }
        else if (IsDetailListOptionsOverlayOpen)
        {
            CloseDetailListOptionsOverlay();
        }
        else if (IsListOptionsOverlayOpen)
        {
            CloseListOptionsOverlay();
        }
        else if (IsEditLayoutsOverlayOpen && !IsWorkspaceNameOverlayOpen)
        {
            CloseEditLayoutsOverlay();
        }
        else if (IsReadingListPropertiesOverlayOpen)
        {
            ReadingListProperties.CancelCommand.Execute(null);
        }
        else if (IsCollectionPropertiesOverlayOpen)
        {
            CollectionProperties.CancelCommand.Execute(null);
        }
        else if (IsBookProperties)
        {
            BookProperties.CancelCommand.Execute(null);
        }
        else if (IsBookMatchOverlayOpen)
        {
            BookMatch.CancelCommand.Execute(null);
        }
        else if (IsCalibreImportOverlayOpen)
        {
            CloseCalibreImportOverlay();
        }
        else if (IsOpdsCatalogsOverlayOpen)
        {
            CloseOpdsCatalogsOverlay();
        }
        else if (IsBulkBookProperties)
        {
            BulkBookProperties.CancelCommand.Execute(null);
        }
        else if (IsBookSeriesProperties)
        {
            BookSeriesProperties.CancelCommand.Execute(null);
        }
        else if (IsMangaSeriesEditor)
        {
            MangaSeriesEditor.CancelCommand.Execute(null);
        }
        else if (IsQuickRateOverlayOpen)
        {
            QuickRate.CancelCommand.Execute(null);
        }
        else if (IsPasteDataOverlayOpen)
        {
            ClosePasteDataOverlay();
        }
        else if (IsMergeSeriesOverlayOpen)
        {
            CloseMergeSeriesOverlay();
        }
        else if (IsDesignShowcaseOverlayOpen)
        {
            CloseDesignShowcaseOverlay();
        }
        else if (IsIssueProperties)
        {
            IssueProperties.CancelCommand.Execute(null);
        }
        else if (IsBulkIssueProperties)
        {
            BulkIssueProperties.CancelCommand.Execute(null);
        }
        else if (IsBulkSeriesProperties)
        {
            BulkSeriesProperties.CancelCommand.Execute(null);
        }
        else if (Library.IsAddIssueOpen)
        {
            Library.CloseAddIssueCommand.Execute(null);
        }
        else if (IsCompare)
        {
            Compare.Close();
        }
        else if (Smart.Gallery.IsOpen)
        {
            Smart.Gallery.CloseCommand.Execute(null);
        }
        else if (IsReader && Reader.TryCloseOverlay())
        {
        }
        else if (IsBookReader && BookReader.IsFinishStageOpen)
        {
            BookReader.DismissFinishStageCommand.Execute(null);
        }
        else if (IsBookReader && BookReader.IsAnyDrawerOpen)
        {
            BookReader.CloseReaderPanelCommand.Execute(null);
        }
        else if (IsPdfReader && PdfReader.IsFinishStageOpen)
        {
            PdfReader.DismissFinishStageCommand.Execute(null);
        }
        else if (IsPdfReader && PdfReader.IsAllPagesOpen)
        {
            PdfReader.CloseAllPagesCommand.Execute(null);
        }
        else if (Preferences.IsLegalDocumentViewerOpen)
        {
            Preferences.CloseLegalDocumentViewerCommand.Execute(null);
        }
        else if (IsLibrary && Library.HasAnySelection)
        {
            Library.ClearAnySelectionCommand.Execute(null);
        }
        else if (CurrentScreen is "detail" or "mangaDetail" or "bookDetail" or "metadataEntity" && CanNavigateBack)
        {
            NavigateBackCommand.Execute(null);
        }
    }

    private void ResolveActivityLink(ActivityLink link)
    {
        switch (link.Kind)
        {
            case ActivityLinkKind.SeriesDetail when int.TryParse(link.Payload, out int seriesId):
                GoDetailForSeries(seriesId);
                break;
            case ActivityLinkKind.LibrarySavedFilter:
                GoLibraryWithSearch(link.Payload);
                break;
            case ActivityLinkKind.UpdateChangelog:
                if (Update.Info is not null)
                {
                    IsUpdateAvailableOverlayOpen = true;
                }

                break;
            case ActivityLinkKind.MigrationReview:
                ReviewInLibraryHealth();
                break;
            case ActivityLinkKind.Preferences:
                GoPreferencesCommand.Execute(null);
                if (link.Payload == "Automation")
                {
                    Preferences.GoAutomationCommand.Execute(null);
                }
                else if (link.Payload is { } healthPayload && healthPayload.StartsWith("LibraryHealth", StringComparison.Ordinal))
                {
                    OpenLibraryHealthFromPayload(healthPayload);
                }
                else if (link.Payload == "Sharing")
                {
                    Preferences.GoSharingCommand.Execute(null);
                }
                else if (link.Payload == "Acquisition")
                {
                    Preferences.GoAcquisitionCommand.Execute(null);
                }
                else if (link.Payload == "Advanced")
                {
                    Preferences.GoAdvancedCommand.Execute(null);
                }
                else if (link.Payload == "OrganizeScrape")
                {
                    Preferences.GoOrganizeScrapeCommand.Execute(null);
                }
                else if (link.Payload == "Connections")
                {
                    Preferences.GoConnectionsCommand.Execute(null);
                }

                break;
            case ActivityLinkKind.PluginGroupedReview:
                GoSmartCommand.Execute(null);
                _ = Smart.OpenPluginListByKey(link.Payload);
                break;
            case ActivityLinkKind.StoryEventsScreen:
                GoEventsCommand.Execute(null);
                break;
            case ActivityLinkKind.WantedScreen:
                GoWantedCommand.Execute(null);
                break;
            case ActivityLinkKind.RestartApp:
                App.RelaunchAndExit();
                break;
            case ActivityLinkKind.ExternalUrl when !string.IsNullOrWhiteSpace(link.Payload):
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = link.Payload,
                    UseShellExecute = true,
                });
                break;
        }
    }

    private static (int Comics, long Bytes) QueryLibraryStats()
    {
        using var context = PaperbunkrDb.CreateContext();
        int comics = context.Issues.Count();
        long bytes = context.Issues.Sum(i => (long?)i.FileSize) ?? 0L;
        return (comics, bytes);
    }
}
