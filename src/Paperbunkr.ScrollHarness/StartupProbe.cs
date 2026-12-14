using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.EntityFrameworkCore;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;

namespace Paperbunkr.ScrollHarness;

internal static class StartupProbe
{
    private static readonly List<(string Step, double Ms, int UiEf, double UiEfMs)> Steps = new();
    private static long s_mark;
    private static readonly List<EfUiThreadMonitor.Hit> AllUiHits = new();

    public static int Run(string[] args)
    {
        if (AppDataPaths.RootOverride is null)
        {
            Console.Error.WriteLine("Set PAPERBUNKR_DATA_DIR to a COPY of the data folder; the startup probe writes to the database.");
            return 2;
        }

        bool jsonOut = Array.IndexOf(args, "--csv") >= 0;
        var processStart = Process.GetCurrentProcess().StartTime;
        double runtimeToMain = (DateTime.Now - processStart).TotalMilliseconds;

        EfUiThreadMonitor.Install();
        Mark();
        Begin("DiagnosticsService.Install");
        DiagnosticsService.Install();
        End();

        Begin("icon providers");
        IconProvider.Current
            .Register<FontAwesomeIconProvider>()
            .Register<MaterialDesignIconProvider>();
        End();

        Begin("Avalonia setup + App.Initialize");
        AppBuilder.Configure<Paperbunkr.App.App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();
        End();

        Begin("splash ctor + show + frame");
        var splashViewModel = new SplashViewModel();
        var splash = new SplashWindow { DataContext = splashViewModel };
        splash.Show();
        Frame();
        End();

        Begin("integrity check (worker)");
        Task.Run(() => DatabaseIntegrityService.CheckIntegrity(out _)).GetAwaiter().GetResult();
        End();

        Begin("HasAnySeries: CreateContext+Migrate+Any (worker)");
        Task.Run(() =>
        {
            using var context = PaperbunkrDb.CreateContext();
            Sub("  CreateContext #1");
            context.Database.Migrate();
            Sub("  Migrate #1");
            context.Series.Any();
            Sub("  Series.Any");
        }).GetAwaiter().GetResult();
        End();

        Begin("EnsureCreated (worker)");
        Task.Run(() =>
        {
            using var context = PaperbunkrDb.CreateContext();
            Sub("  CreateContext #2");
            context.Database.Migrate();
            Sub("  Migrate #2");
            context.SmartLists.Any(s => s.IsSystem);
            Sub("  system smart-list check");
            Paperbunkr.Data.Acquisition.TemplateUpgrade.Run(context);
            Sub("  TemplateUpgrade.Run");
            Paperbunkr.Data.ReadingLists.ReadingListTagReconciler.ReconcileAll(PaperbunkrDb.CreateContext);
            Sub("  ReadingListTagReconciler.ReconcileAll");
            context.GetOrCreateAppSettings();
            Sub("  GetOrCreateAppSettings");
        }).GetAwaiter().GetResult();
        End();

        Begin("input service + keymap + legacy import");
        var inputService = new Paperbunkr.App.Services.Input.InputService(
            Paperbunkr.App.Services.Input.InputActionCatalog.CreateWithCoreActions(),
            new Paperbunkr.App.Services.Input.JsonKeymapStore(Paperbunkr.App.Services.Input.JsonKeymapStore.DefaultPath(), log: _ => { }),
            new Paperbunkr.App.Services.Input.AvaloniaInputSuppressionProbe(),
            _ => { });
        Paperbunkr.App.Services.Input.LegacyKeyBindingImporter.ImportOnce(inputService, PaperbunkrDb.CreateContext);
        using (var settingsContext = PaperbunkrDb.CreateContext())
        {
            inputService.GamepadEnabled = settingsContext.GetOrCreateAppSettings().GamepadEnabled;
        }

        Paperbunkr.App.Services.Input.InputServiceLocator.Current = inputService;
        End();

        Begin("theme apply");
        var themeService = new ThemeService();
        themeService.ApplyPersistedSettings();
        themeService.InitializeAutoMode();
        End();

        Begin("MainViewModel ctor");
        var transitionCoordinator = new NavigationTransitionCoordinator(
            SharedElementTransitionService.Shared,
            isReducedMotion: themeService.GetReducedMotion,
            flightDuration: Paperbunkr.App.Theming.Motion.MotionPolicy.FlightDuration,
            easing: new CubicEaseOut());
        var mainViewModel = new MainViewModel(transitionCoordinator.RunAsync, themeService)
        {
            LoadScreensInBackground = Array.IndexOf(args, "--sync-screens") < 0,
        };
        End();

        Begin("MainWindow ctor");
        var mainWindow = new MainWindow { DataContext = mainViewModel, Width = 1366, Height = 768 };
        End();

        Begin("MainWindow show + first frame");
        mainWindow.Show();
        Frame();
        End();

        Begin("splash close");
        splash.Close();
        Frame();
        End();

        Begin("RestoreLastScreen (sync part)");
        mainViewModel.RestoreLastScreen();
        End();

        Begin("initial screen: pump until idle + frame");
        PumpUntilIdle(TimeSpan.FromSeconds(30));
        End();

        double total = Steps.Where(s => !s.Step.StartsWith("  ", StringComparison.Ordinal)).Sum(s => s.Ms);
        var (offCount, offMs) = EfUiThreadMonitor.TakeOffThread();

        Console.WriteLine($"=== startup probe (Debug={IsDebug()}, data={AppDataPaths.Root}) ===");
        Console.WriteLine($"{"runtime start -> Main",-52} {runtimeToMain,8:F0} ms");
        foreach (var (step, ms, uiEf, uiEfMs) in Steps)
        {
            Console.WriteLine($"{step,-52} {ms,8:F0} ms   EF-on-UI {uiEf,4} cmds {uiEfMs,7:F0} ms");
        }

        Console.WriteLine($"{"TOTAL Main -> initial screen idle",-52} {total,8:F0} ms  (+{runtimeToMain:F0} runtime)");
        Console.WriteLine($"EF off the UI thread: {offCount} commands, {offMs:F0} ms");
        EfUiThreadMonitor.PrintSummary("startup", AllUiHits);
        Console.WriteLine($"Private bytes {Process.GetCurrentProcess().PrivateMemorySize64 / 1048576.0:F0} MB, managed {GC.GetTotalMemory(false) / 1048576.0:F0} MB, GC pause total {GC.GetTotalPauseDuration().TotalMilliseconds:F0} ms, gen0/1/2 {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}");
        if (jsonOut)
        {
            Console.WriteLine("CSV," + string.Join(",", Steps.Select(s => $"{s.Step.Trim()}={s.Ms:F0}")) + $",TOTAL={total:F0}");
        }

        if (Array.IndexOf(args, "--screens") >= 0)
        {
            ScreenSwitchProbe.Run(mainWindow, mainViewModel);
        }

        mainWindow.Close();
        return 0;
    }

    private static string s_current = "";
    private static long s_stepStart;

    private static void Begin(string step)
    {
        s_current = step;
        EfUiThreadMonitor.Scope = step;
        s_stepStart = Stopwatch.GetTimestamp();
        Mark();
    }

    private static void End()
    {
        double ms = Stopwatch.GetElapsedTime(s_stepStart).TotalMilliseconds;
        var hits = EfUiThreadMonitor.TakeUiHits();
        AllUiHits.AddRange(hits);
        Steps.Add((s_current, ms, hits.Count, hits.Sum(h => h.Ms)));
    }

    private static void Mark() => s_mark = Stopwatch.GetTimestamp();

    private static void Sub(string step)
    {
        double ms = Stopwatch.GetElapsedTime(s_mark).TotalMilliseconds;
        lock (Steps)
        {
            Steps.Add((step, ms, 0, 0));
        }

        s_mark = Stopwatch.GetTimestamp();
    }

    internal static void Frame()
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    internal static void PumpUntilIdle(TimeSpan cap)
    {
        var sw = Stopwatch.StartNew();
        int quiet = 0;
        while (sw.Elapsed < cap && quiet < 30)
        {
            long t = Stopwatch.GetTimestamp();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            double busy = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            quiet = busy < 2 ? quiet + 1 : 0;
            Thread.Sleep(16);
        }
    }

    private static bool IsDebug()
    {
#if DEBUG
        return true;
#else
        return false;
#endif
    }
}
