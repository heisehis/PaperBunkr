using System.Diagnostics;
using System.Windows.Input;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;

namespace Paperbunkr.ScrollHarness;

internal static class ScreenSwitchProbe
{
    private static readonly string[] Route =
    {
        "GoLibraryCommand", "GoBooksCommand", "GoSmartCommand", "GoReadingCommand", "GoEventsCommand",
        "GoWantedCommand", "GoInsightsCommand", "GoPreferencesCommand", "GoHomeCommand",
    };

    private static readonly string[] BackAndForth =
    {
        "GoLibraryCommand", "GoReadingCommand", "GoLibraryCommand", "GoEventsCommand", "GoReadingCommand",
        "GoLibraryCommand", "GoBooksCommand", "GoLibraryCommand", "GoHomeCommand",
    };

    public static void Run(MainWindow window, MainViewModel vm)
    {
        Console.WriteLine();
        Console.WriteLine("=== screen switches (first visit, then second visit) ===");
        Console.WriteLine($"{"command",-24} {"visit",5} {"sync ms",8} {"layout",8} {"to idle ms",11} {"longest job ms",15} {"EF-on-UI cmds",14} {"EF-on-UI ms",12}");
        var hits = new List<EfUiThreadMonitor.Hit>();
        for (int visit = 1; visit <= 3; visit++)
        {
            double roundBusy = 0;
            double roundWorst = 0;
            var route = visit == 3 ? BackAndForth : Route;
            foreach (string name in route)
            {
                if (typeof(MainViewModel).GetProperty(name)?.GetValue(vm) is not ICommand command)
                {
                    Console.WriteLine($"{name,-24} missing");
                    continue;
                }

                EfUiThreadMonitor.Scope = $"{name} #{visit}";
                EfUiThreadMonitor.TakeUiHits();
                long t0 = Stopwatch.GetTimestamp();
                command.Execute(null);
                double sync = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                long tLayout = Stopwatch.GetTimestamp();
                window.UpdateLayout();
                double layout = Stopwatch.GetElapsedTime(tLayout).TotalMilliseconds;
                double longest = Math.Max(sync, layout);
                double busyTotal = sync + layout;
                int quiet = 0;
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed < TimeSpan.FromSeconds(20) && quiet < 30)
                {
                    long t = Stopwatch.GetTimestamp();
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    double busy = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                    longest = Math.Max(longest, busy);
                    busyTotal += busy;
                    quiet = busy < 2 ? quiet + 1 : 0;
                    Thread.Sleep(16);
                }

                double toIdle = Stopwatch.GetElapsedTime(t0).TotalMilliseconds - (30 * 17);
                var stepHits = EfUiThreadMonitor.TakeUiHits();
                hits.AddRange(stepHits);
                var host = window.GetVisualDescendants().OfType<Paperbunkr.App.Controls.RouteHost>().FirstOrDefault();
                var layer = host?.CurrentLayer;
                int visuals = layer?.GetVisualDescendants().Count() ?? 0;
                int logical = layer?.GetLogicalDescendants().Count() ?? 0;
                int hidden = layer?.GetLogicalDescendants().OfType<Avalonia.Controls.Control>().Count(c => !c.IsVisible) ?? 0;
                Console.WriteLine($"{name,-24} {visit,5} {sync,8:F0} {layout,8:F0} {toIdle,11:F0} {longest,15:F0} {stepHits.Count,14} {stepHits.Sum(h => h.Ms),12:F0}   UI busy {busyTotal:F0} ms, visuals {visuals}, logical {logical}, hidden {hidden}");
                roundBusy += busyTotal;
                roundWorst = Math.Max(roundWorst, longest);
            }

            Console.WriteLine($"ROUND {visit}{(visit == 3 ? " back-and-forth" : "")}: UI busy total {roundBusy:F0} ms over {route.Length} switches, worst single job {roundWorst:F0} ms");
        }

        EfUiThreadMonitor.PrintSummary("screen switches", hits);
        ReportMemoryAndIdle();
        ReadingSubViews(vm);
    }

    private static void ReportMemoryAndIdle()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var process = Process.GetCurrentProcess();
        process.Refresh();
        var cache = Paperbunkr.App.Services.GridCoverCache.Shared;
        Console.WriteLine(
            $"AFTER ROUTE: private {process.PrivateMemorySize64 / 1048576.0:F0} MB, managed {GC.GetTotalMemory(false) / 1048576.0:F0} MB, " +
            $"grid cover cache {cache.Bytes / 1048576.0:F1} MB ({cache.Count} covers)");

        var cpuBefore = process.TotalProcessorTime;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(10))
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(16);
        }

        process.Refresh();
        Console.WriteLine($"IDLE 10 s on the last screen: CPU {(process.TotalProcessorTime - cpuBefore).TotalMilliseconds:F0} ms");
    }

    private static void ReadingSubViews(MainViewModel vm)
    {
        Console.WriteLine();
        Console.WriteLine("=== Reading Lists sub-views built alone (build+attach / layout, two builds each) ===");
        var parts = new (string Name, Func<Avalonia.Controls.Control> Build)[]
        {
            ("ReadingGalleryView", () => new ReadingGalleryView { DataContext = vm.Reading.Gallery }),
            ("ReadingListPageView", () => new ReadingListPageView { DataContext = vm.Reading.List }),
            ("ReadingListReviewView", () => new ReadingListReviewView { DataContext = vm.Reading.Review }),
        };
        foreach (var (name, build) in parts)
        {
            var results = new List<string>();
            for (int round = 0; round < 2; round++)
            {
                var window = new Avalonia.Controls.Window { Width = 1366, Height = 768 };
                window.Show();
                long t0 = Stopwatch.GetTimestamp();
                var view = build();
                window.Content = view;
                double attach = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                long t1 = Stopwatch.GetTimestamp();
                window.UpdateLayout();
                double layout = Stopwatch.GetElapsedTime(t1).TotalMilliseconds;
                int visuals = view.GetVisualDescendants().Count();
                int logical = view.GetLogicalDescendants().Count();
                results.Add($"{attach:F0} / {layout:F0} ms ({visuals} visuals, {logical} logical)");
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }

            Console.WriteLine($"{name,-24} {string.Join("   then   ", results)}");
        }

        var property = typeof(Paperbunkr.App.Models.ReadingGalleryTile).GetProperty(nameof(Paperbunkr.App.Models.ReadingGalleryTile.ProgressSegments))!;
        var saved = vm.Reading.Gallery.Tiles.ToDictionary(t => t, t => t.ProgressSegments);
        foreach (var tile in vm.Reading.Gallery.Tiles)
        {
            property.SetValue(tile, Array.Empty<Paperbunkr.App.Models.ReadingProgressSegment>());
        }

        var variant = new List<string>();
        for (int round = 0; round < 2; round++)
        {
            var window = new Avalonia.Controls.Window { Width = 1366, Height = 768 };
            window.Show();
            long t0 = Stopwatch.GetTimestamp();
            var view = new ReadingGalleryView { DataContext = vm.Reading.Gallery };
            window.Content = view;
            window.UpdateLayout();
            variant.Add($"{Stopwatch.GetElapsedTime(t0).TotalMilliseconds:F0} ms ({view.GetVisualDescendants().Count()} visuals)");
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }

        foreach (var (tile, segments) in saved)
        {
            property.SetValue(tile, segments);
        }

        Console.WriteLine($"{"Gallery, no segments",-24} {string.Join("   then   ", variant)}");
    }
}
