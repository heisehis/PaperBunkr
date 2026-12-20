using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        CompositeLogSink.EnsureRenderCaptureInstalled();

        FluentAvaloniaWorkarounds.SuppressColorValuesChangedHandler();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        FluentAvaloniaWorkarounds.SuppressColorValuesChangedHandler();

        Controls.PopupWheelContainment.Install();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (StartupMode.TryGetReaderPath(desktop.Args, out var readerPath))
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => RunQuickReaderStartup(desktop, readerPath));
            }
            else
            {
                _ = RunDesktopStartupAsync(desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async Task RunDesktopStartupAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        const int TotalPhases = 5;

        try
        {
            var splashViewModel = new SplashViewModel();
            var splash = new SplashWindow { DataContext = splashViewModel };
            splash.Show();

            BootstrapSentinel.Clear();

            var splashShownAtUtc = DateTime.UtcNow;

            await RunStartupSequenceAsync(desktop, splash, splashViewModel, splashShownAtUtc, TotalPhases);
        }
        catch (Exception ex)
        {
            DiagnosticsService.ReportFatalStartupError("Startup sequence", ex);
        }
    }

    private async Task RunStartupSequenceAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        SplashWindow? splash,
        SplashViewModel splashViewModel,
        DateTime splashShownAtUtc,
        int TotalPhases,
        StartupHandover? handover = null)
    {
        Paperbunkr.Data.Acquisition.ReleaseSourceStatus.Log = DiagnosticsService.LogMilestone;
        Paperbunkr.Data.ReadingLists.Sources.VerseDbReadingListSource.Log = DiagnosticsService.LogMilestone;
        DiagnosticsService.LogMilestone("Checking database integrity...");
        splashViewModel.ReportPhase(0, TotalPhases, "Checking database…");

        string? integrityDetail = null;
        bool integrityOk = await Task.Run(() => DatabaseIntegrityService.CheckIntegrity(out integrityDetail));
        if (!integrityOk)
        {
            DiagnosticsService.LogMilestone($"Database integrity check failed: {integrityDetail}");
            if (handover is not null)
            {
                throw new InvalidOperationException("Your library database needs repair. Close this window and start Paperbunkr to repair it.");
            }

            if (!HandleDatabaseRecovery(desktop, integrityDetail))
            {
                splash?.Close();
                return;
            }
        }

        DiagnosticsService.LogMilestone("Applying pending database migrations...");
        splashViewModel.ReportPhase(1, TotalPhases, "Applying database migrations…");

        try
        {
            await Task.Run(() =>
            {
                PaperbunkrDb.EnsureCreated();
                Paperbunkr.Data.Metadata.IssueReadStateResolver.PageCounter = ArchivePageCounter.Count;
            });
        }
        catch (Exception ex)
        {
            if (handover is not null)
            {
                throw;
            }

            DiagnosticsService.ReportFatalStartupError("Database migration/open", ex);
            return;
        }

        int? handoverIssueId = handover is null ? null : await handover.PrepareAsync();

        bool ceInstallDetected = File.Exists(MigrationViewModel.GetDefaultCePath());

        CoverAspectRatioStore.ContextFactory = PaperbunkrDb.CreateContext;

        _ = System.Threading.Tasks.Task.Run(ActivityHistoryStore.PruneOnStartup);

        try
        {
            var inputService = handover is not null && Services.Input.InputServiceLocator.Current is Services.Input.InputService running
                ? running
                : CreateInputService();
            int imported = Services.Input.LegacyKeyBindingImporter.ImportOnce(inputService, PaperbunkrDb.CreateContext);
            if (imported > 0)
            {
                DiagnosticsService.LogMilestone($"Imported {imported} keyboard shortcut(s) from the previous settings.");
            }

            using (var settingsContext = PaperbunkrDb.CreateContext())
            {
                inputService.GamepadEnabled = settingsContext.GetOrCreateAppSettings().GamepadEnabled;
            }

            Services.Input.InputServiceLocator.Current = inputService;

            Services.HeavyJobLane.EnableShared();
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Input service unavailable: {ex.GetType().Name} {ex.Message}");
        }

        DiagnosticsService.LogMilestone("Database ready. Applying theme...");
        splashViewModel.ReportPhase(2, TotalPhases, "Loading appearance…");
        var themeService = new ThemeService();
        themeService.ApplyPersistedSettings();
        themeService.InitializeAutoMode();

        try
        {
            using var settingsContext = PaperbunkrDb.CreateContext();
            var appSettings = settingsContext.GetOrCreateAppSettings();
            if (GraphicsBootstrap.SyncCache(appSettings.RenderingBackend, appSettings.PreferNativeOpenGl))
            {
                DiagnosticsService.LogMilestone(
                    $"graphics.json synced to settings: {appSettings.RenderingBackend} preferNativeOpenGl={appSettings.PreferNativeOpenGl} (restart to apply)");
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"graphics.json sync skipped: {ex.GetType().Name} {ex.Message}");
        }

        DiagnosticsService.LogMilestone("Building main window...");
        splashViewModel.ReportPhase(3, TotalPhases, "Getting things ready…");
        var buildStopwatch = System.Diagnostics.Stopwatch.StartNew();

        var transitionCoordinator = new NavigationTransitionCoordinator(
            SharedElementTransitionService.Shared,
            isReducedMotion: themeService.GetReducedMotion,
            flightDuration: Theming.Motion.MotionPolicy.FlightDuration,
            easing: Application.Current!.TryGetResource("PbMotionMoveEase", null, out var moveEase) && moveEase is Easing flightEase ? flightEase : new CubicEaseOut());
        DiagnosticsService.LogMilestone($"  [t+{buildStopwatch.ElapsedMilliseconds}ms] transition coordinator ready; constructing MainViewModel...");
        var mainViewModel = new MainViewModel(transitionCoordinator.RunAsync, themeService);

        mainViewModel.LoadScreensInBackground = true;
        DiagnosticsService.LogMilestone($"  [t+{buildStopwatch.ElapsedMilliseconds}ms] MainViewModel ready; constructing MainWindow...");
        var mainWindow = new MainWindow
        {
            DataContext = mainViewModel,
        };
        DiagnosticsService.LogMilestone($"  [t+{buildStopwatch.ElapsedMilliseconds}ms] MainWindow constructed.");
        desktop.MainWindow = mainWindow;
        handover?.Place(mainWindow);

        ApplyWindowBackdrop(mainWindow, themeService.LoadTheme(themeService.GetActiveThemeKey()).WindowBackdrop);
        themeService.WindowBackdropRequested += backdrop => ApplyWindowBackdrop(mainWindow, backdrop);

        themeService.ThemeApplied += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => mainWindow.RefreshTaskbarBadge(rerender: true), Avalonia.Threading.DispatcherPriority.Background);

        splashViewModel.ReportPhase(4, TotalPhases, "Almost there…");
        mainWindow.Show();
        DiagnosticsService.LogMilestone($"  [t+{buildStopwatch.ElapsedMilliseconds}ms] MainWindow.Show() returned.");

        var pluginScriptsWarm = Task.Run(() => Paperbunkr.Plugins.PluginEngine.WarmScripts(Paperbunkr.App.Plugins.PluginPaths.RootDirectory));

        if (splash is not null)
        {
            await splashViewModel.EnforceMinimumVisibleAsync(splashShownAtUtc);
            if (Theming.Motion.MotionPolicy.AllowsContinuous())
            {
                await Task.Delay(TimeSpan.FromMilliseconds(1100));
            }

            await splash.FadeOutAndCloseAsync();
        }
        DiagnosticsService.LogMilestone($"  [t+{buildStopwatch.ElapsedMilliseconds}ms] splash faded + closed.");

        await Task.Yield();
        if (handover is not null)
        {
            if (handoverIssueId is int issueId)
            {
                mainViewModel.OpenIssueAtPage(issueId, handover.CurrentPage());
            }
            else if (!mainViewModel.OpenFromArguments(handover.Args))
            {
                mainViewModel.RestoreLastScreen();
            }

            handover.Finish();
        }
        else if (!mainViewModel.OpenFromArguments(_launchArgs ?? desktop.Args ?? Array.Empty<string>()))
        {
            mainViewModel.RestoreLastScreen();
        }

        _mainViewModel = mainViewModel;
        _mainWindow = mainWindow;
        ListenForOtherLaunches(desktop);
        DiagnosticsService.LogMilestone($"  [t+{buildStopwatch.ElapsedMilliseconds}ms] initial screen loaded.");

        bool welcomeOverlayOpened;
        using (var welcomeSettingsContext = PaperbunkrDb.CreateContext())
        {
            welcomeOverlayOpened = !welcomeSettingsContext.GetOrCreateAppSettings().WelcomeScreenShown;
        }

        if (welcomeOverlayOpened)
        {
            mainViewModel.OpenWelcomeOverlayCommand.Execute(ceInstallDetected);
            mainViewModel.PersistLastRunVersion();
        }
        else
        {
            _ = Task.Run(mainViewModel.ShowWhatsNewOrCheckForUpdatesAsync);
        }

        Paperbunkr.Data.ComicVine.Caching.ProviderCache.Shared = new Paperbunkr.Data.ComicVine.Caching.ProviderCache(Paperbunkr.Data.AppDataPaths.Combine("provider-cache"));
        _ = Task.Run(() => Paperbunkr.Data.ComicVine.Caching.ProviderCache.Shared.PruneExpired());
        Paperbunkr.Data.ComicVine.Scraping.ScrapeJobStore.Shared = new Paperbunkr.Data.ComicVine.Scraping.ScrapeJobStore(Paperbunkr.Data.AppDataPaths.Combine("scrape-jobs"));
        Paperbunkr.Data.ComicVine.Scraping.ScrapeReviewQueue.Shared = new Paperbunkr.Data.ComicVine.Scraping.ScrapeReviewQueue(Paperbunkr.Data.AppDataPaths.Combine("scrape-review.json"));
        Paperbunkr.Data.ComicVine.Scraping.ScrapeUndoStore.Shared = new Paperbunkr.Data.ComicVine.Scraping.ScrapeUndoStore(Paperbunkr.Data.AppDataPaths.Combine("scrape-undo"));
        Paperbunkr.Data.ComicVine.Scraping.ScrapeDecisionHistory.Shared = new Paperbunkr.Data.ComicVine.Scraping.ScrapeDecisionHistory(Paperbunkr.Data.AppDataPaths.Combine("scrape-decisions.json"));

        _ = Task.Run(mainViewModel.ResumeEmbeddedSyncAsync);

        if (SafeModeState.Active)
        {
            mainViewModel.Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Warning,
                Title = "Running in safe mode",
                Detail = "Paperbunkr didn't finish starting last time, so hardware acceleration is "
                    + "off for this session. Everything works - it may feel slower. If your graphics "
                    + "driver is the cause, set the rendering backend to Software to keep it; "
                    + "otherwise the next launch tries hardware again.",
                ActionLabel = "Graphics settings",
                ActionLink = new ActivityLink(ActivityLinkKind.Preferences, "Advanced"),
                DedupeKey = "safe-mode-active",
            });
        }

        new FreezeWatchdogService(onRecoveredAfterFreeze: duration => mainViewModel.Activity.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Warning,
            Title = $"Paperbunkr stopped responding for {FreezeDurationText.Format(duration)}",
            Detail = "It recovered on its own. A log of what it was doing was saved in case it happens again.",
            ActionLabel = "Open logs",
            ActionLink = new ActivityLink(ActivityLinkKind.ExternalUrl, DiagnosticsService.LogDirectory),
            DedupeKey = "freeze-watchdog-recovered",
        })).Start();

#if DEBUG
        if (int.TryParse(Environment.GetEnvironmentVariable("PAPERBUNKR_SIMULATE_FREEZE"), out int simulatedFreezeSeconds)
            && simulatedFreezeSeconds > 0)
        {
            _ = Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    DiagnosticsService.LogMilestone($"Simulating a {simulatedFreezeSeconds}s UI freeze (PAPERBUNKR_SIMULATE_FREEZE)");
                    System.Threading.Thread.Sleep(TimeSpan.FromSeconds(simulatedFreezeSeconds));
                }));
        }
#endif

        await pluginScriptsWarm;
        var pluginHost = new PluginHostService();
        pluginHost.Initialize(mainViewModel, mainWindow);
        void SyncPluginShortcuts() => Services.Input.PluginInputActions.Sync(Services.Input.InputServiceLocator.Current.Actions, System.Linq.Enumerable.ToList(pluginHost.GetLibraryCommands()));
        pluginHost.CommandsChanged += SyncPluginShortcuts;
        SyncPluginShortcuts();
        mainViewModel.Plugin.AttachHost(pluginHost);
        mainViewModel.Library.AttachHost(pluginHost);
        mainViewModel.Books.AttachHost(pluginHost);
        mainViewModel.Smart.AttachHost(pluginHost);
        mainViewModel.IssueProperties.AttachHost(pluginHost);
        mainViewModel.BulkIssueProperties.AttachHost(pluginHost);
        mainViewModel.Detail.Tabs.AttachHost(pluginHost);
        mainViewModel.MangaDetail.Tabs.AttachHost(pluginHost);
        mainViewModel.QuickOpen.AttachHost(pluginHost);
        LibraryFolderScanner.PluginHost = pluginHost;
        LibraryFolderScanner.ScanAlertService = new PluginScanAlertService(pluginHost, mainViewModel.Activity);
        LibraryFolderScanner.ReadingListsHealed = healed => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            mainViewModel.Activity.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Info,
                Title = "Reading lists rechecked",
                Detail = healed.Summary,
                DedupeKey = "reading-lists-healed",
            }));
        Views.AsyncPluginOverlayImage.PluginHost = pluginHost;
        mainViewModel.Reader.IssueOpened += issue => _ = pluginHost.RunBookOpenedHookAsync(issue);
        mainViewModel.Reader.CanvasResized += (width, height) => _ = pluginHost.RunReaderResizedHookAsync(width, height);
        desktop.Exit += (_, _) => pluginHost.Shutdown();
        desktop.Exit += (_, _) => mainViewModel.Reader.FlushPendingPositionSave();

        mainViewModel.Scheduler.Start();
        desktop.Exit += (_, _) => mainViewModel.Scheduler.Stop();
        mainViewModel.TrackerAutoSync.Start();
        desktop.Exit += (_, _) => mainViewModel.TrackerAutoSync.Stop();

        var smartReactions = new Paperbunkr.App.Services.SmartLibraryReactions(
            mainViewModel.ReadingEvents,
            Paperbunkr.Data.Events.LibraryEvents.Default,
            mainViewModel.Activity,
            (seriesId, ct) => Paperbunkr.App.Services.SeriesProviderRefresh.RefreshAsync(Paperbunkr.App.Services.PaperbunkrDb.CreateContext, seriesId, ct),
            Paperbunkr.App.Services.SeriesProviderRefresh.CanRefresh);
        desktop.Exit += (_, _) => smartReactions.Dispose();

        var scrapeOnImport = new Paperbunkr.App.Scraper.ScrapeOnImport(
            Paperbunkr.Data.Events.LibraryEvents.Default,
            Paperbunkr.App.Services.PaperbunkrDb.CreateContext,
            ids => mainViewModel.Scraper.ScrapeIssuesAsync(ids, isInteractive: false, jobKind: "Import"));
        desktop.Exit += (_, _) => scrapeOnImport.Dispose();

        var seriesConnectorReactions = new Paperbunkr.App.Services.SeriesConnectorReactions(
            Paperbunkr.Data.Events.LibraryEvents.Default, mainViewModel.Activity);
        desktop.Exit += (_, _) => seriesConnectorReactions.Dispose();

        mainViewModel.AcquisitionBridge.Start();
        _ = mainViewModel.Acquisition.StartAsync(System.Threading.CancellationToken.None);
        desktop.Exit += (_, _) =>
        {
            System.Threading.Tasks.Task.Run(() => mainViewModel.Acquisition.StopAsync(System.Threading.CancellationToken.None)).Wait(TimeSpan.FromSeconds(3));
            mainViewModel.AcquisitionBridge.Dispose();
        };

        _ = System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                await mainViewModel.ShareHost.StartIfEnabledAsync();
                await mainViewModel.RemoteLibraries.SyncAllAsync(Paperbunkr.Data.Entities.ActivityTrigger.Startup);
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Remote sharing startup failed: {ex.Message}");
            }
        });
        desktop.Exit += (_, _) =>
        {
            System.Threading.Tasks.Task.Run(() => mainViewModel.ShareHost.StopAsync()).Wait(TimeSpan.FromSeconds(3));
            mainViewModel.RemoteLibraries.Dispose();
        };

        desktop.Exit += (_, _) => new BackupService().RunAutoBackupIfDue();

        Avalonia.Threading.DispatcherTimer.RunOnce(
            () =>
            {
                if (!mainViewModel.IsInReader)
                {
                    mainViewModel.Preferences.EnsureLoaded();
                }
            },
            TimeSpan.FromSeconds(20),
            Avalonia.Threading.DispatcherPriority.ApplicationIdle);
        Avalonia.Threading.DispatcherTimer.RunOnce(
            () =>
            {
                if (!mainViewModel.IsInReader && !mainViewModel.IsReading)
                {
                    mainViewModel.Reading.RefreshSidebar();
                }
            },
            TimeSpan.FromSeconds(24),
            Avalonia.Threading.DispatcherPriority.ApplicationIdle);

        DiagnosticsService.LogMilestone("Startup complete.");
    }

    private static bool HandleDatabaseRecovery(IClassicDesktopStyleApplicationLifetime desktop, string? detail)
    {
        var backupService = new BackupService();
        var (outcome, selectedBackupPath) = DatabaseRecoveryWindow.ShowModal(detail, backupService.GetAvailableBackups());

        switch (outcome)
        {
            case DatabaseRecoveryOutcome.Restore when selectedBackupPath is not null:
                DiagnosticsService.LogMilestone($"Restoring database from backup: {selectedBackupPath}");
                Services.Covers.CoverCacheMaintenance.DeferRebuildPurge();
                backupService.RestoreBackup(selectedBackupPath);
                RelaunchAndExit();
                return false;

            case DatabaseRecoveryOutcome.StartFresh:
                DiagnosticsService.LogMilestone("Starting fresh library - corrupt database renamed aside.");
                Services.Covers.CoverCacheMaintenance.DeferRebuildPurge();
                QuarantineCorruptDatabase();
                return true;

            default:
                DiagnosticsService.LogMilestone("User chose to quit after a database integrity failure.");
                Environment.Exit(0);
                return false;
        }
    }

    internal static void RelaunchAndExit()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (exePath is not null)
            {
                SingleInstance.Current?.Dispose();
                System.Diagnostics.Process.Start(exePath);
            }
        }
        catch
        {
        }

        Environment.Exit(0);
    }

    private static void QuarantineCorruptDatabase()
    {
        string dbPath = Paperbunkr.Data.PaperbunkrDbContext.GetDefaultDatabasePath();
        string suffix = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string path in new[] { dbPath, dbPath + "-wal", dbPath + "-shm" })
        {
            if (File.Exists(path))
            {
                File.Move(path, $"{path}.corrupt-{suffix}");
            }
        }
    }

    private static void ApplyWindowBackdrop(Window window, string backdrop)
    {
        window.TransparencyLevelHint = backdrop switch
        {
            "Mica" => new[] { WindowTransparencyLevel.Mica, WindowTransparencyLevel.None },
            "Acrylic" => new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.None },
            _ => new[] { WindowTransparencyLevel.None },
        };
    }
}
