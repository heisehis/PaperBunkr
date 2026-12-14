using System.Diagnostics;
using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.ScrollHarness;

internal static class ReaderTurnProbe
{
    private const int PageWidth = 1988;
    private const int PageHeight = 3056;

    public static int Run(string[] args)
    {
        int pages = 60;
        string root = Path.Combine(Path.GetTempPath(), $"pb_reader_probe_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        AppDataPaths.RootOverride = root;
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(root, "probe.db");
        try
        {
            IconProvider.Current.Register<FontAwesomeIconProvider>().Register<MaterialDesignIconProvider>();
            bool stub = Array.IndexOf(args, "--stub-drawing") >= 0;
            AppBuilder.Configure<Paperbunkr.App.App>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = stub })
                .SetupWithoutStarting();

            EfUiThreadMonitor.Install();
            string cbz = ReadArgValue(args, "--cbz") ?? BuildCbz(root, pages);
            Console.WriteLine($"Comic: {cbz} ({new FileInfo(cbz).Length / 1048576.0:F1} MB)");
            int issueId = Seed(cbz, pages);

            Console.WriteLine($"=== reader page turns (Debug={IsDebug()}, stubDrawing={stub}, window 1366x768) ===");
            Console.WriteLine($"{"scenario",-44} {"turns",5} {"handler p50",11} {"index p50",10} {"bitmap p50",11} {"p95",7} {"max",7} {">100ms",7} {"no-move",8} {"no-bmp",7}");
            RunPaged(issueId, "single page, reading pace (350 ms)", PageLayoutMode.Single, Key.Right, 30, 350);
            RunPaged(issueId, "single page, key held (60 ms)", PageLayoutMode.Single, Key.Right, 30, 60);
            RunPaged(issueId, "two-page spread, reading pace", PageLayoutMode.Double, Key.Right, 20, 350);
            RunPaged(issueId, "two-page spread, key held (60 ms)", PageLayoutMode.Double, Key.Right, 20, 60);
            RunContinuous(issueId);
            Console.WriteLine($"Private bytes {Process.GetCurrentProcess().PrivateMemorySize64 / 1048576.0:F0} MB, GC pause total {GC.GetTotalPauseDuration().TotalMilliseconds:F0} ms");
            return 0;
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static (Window Window, ReaderScreen Screen, ReaderScreenViewModel Vm) Open(int issueId, PageLayoutMode layout, ReadingMode mode)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var settings = context.GetOrCreateAppSettings();
            settings.DefaultPageLayoutMode = layout;
            foreach (var series in context.Series)
            {
                series.ReadingMode = mode;
            }

            context.SaveChanges();
        }

        var input = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore(), new AvaloniaInputSuppressionProbe());
        var vm = new ReaderScreenViewModel(goBack: () => { }, input);
        var screen = new ReaderScreen { DataContext = vm };
        var window = new Window { Width = 1366, Height = 768, Content = screen };
        InputHost.Attach(window, vm.Input);
        window.Show();
        vm.LoadIssue(issueId);
        screen.PageCanvasControl.Focus();
        PumpUntil(() => screen.PageCanvasControl.Page is not null && screen.PageCanvasControl.Bounds.Width > 0, 10_000);
        PumpFor(800);
        ReaderPerfStats.Current.Reset();
        return (window, screen, vm);
    }

    private static void RunPaged(int issueId, string name, PageLayoutMode layout, Key key, int turns, int paceMs)
    {
        var (window, screen, vm) = Open(issueId, layout, ReadingMode.LeftToRight);
        var canvas = screen.PageCanvasControl;
        var handler = new List<double>();
        var moved = new List<double>();
        var shown = new List<double>();
        int noMove = 0;
        int noBitmap = 0;
        EfUiThreadMonitor.Scope = name;
        EfUiThreadMonitor.TakeUiHits();
        try
        {
            for (int i = 0; i < turns; i++)
            {
                int before = vm.CurrentPageIndex;
                var beforeBitmap = canvas.Page;
                long t0 = Stopwatch.GetTimestamp();
                Press(window, key);
                handler.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                if (!PumpUntil(() => vm.CurrentPageIndex != before, 3000))
                {
                    noMove++;
                    PumpFor(paceMs);
                    continue;
                }

                moved.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                bool ok = PumpUntil(() => canvas.Page is not null && !ReferenceEquals(canvas.Page, beforeBitmap), 3000);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                if (ok)
                {
                    shown.Add(ms);
                }
                else
                {
                    noBitmap++;
                }

                PumpFor(Math.Max(0, paceMs - (int)ms));
            }

            Report(name, handler, moved, shown, noMove, noBitmap);
            EfUiThreadMonitor.PrintSummary(name, EfUiThreadMonitor.TakeUiHits());
            Console.WriteLine($"    overlay: {ReaderPerfStats.Current.Snapshot().ToString().Replace("\n", "\n    overlay: ", StringComparison.Ordinal)}");
        }
        finally
        {
            window.Close();
            PumpFor(200);
        }
    }

    private static void RunContinuous(int issueId)
    {
        var (window, screen, vm) = Open(issueId, PageLayoutMode.Single, ReadingMode.VerticalContinuous);
        try
        {
            var pdHandler = new List<double>();
            var pdMoved = new List<double>();
            int pdNoMove = 0;
            for (int i = 0; i < 15; i++)
            {
                int before = vm.CurrentPageIndex;
                long t0 = Stopwatch.GetTimestamp();
                Press(window, Key.PageDown);
                pdHandler.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                if (PumpUntil(() => vm.CurrentPageIndex != before, 3000))
                {
                    pdMoved.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                }
                else
                {
                    pdNoMove++;
                }

                PumpFor(350);
            }

            Report("continuous, PageDown across boundaries", pdHandler, pdMoved, new List<double>(), pdNoMove, 0);
            Console.WriteLine($"    overlay: {ReaderPerfStats.Current.Snapshot().ToString().Replace("\n", "\n    overlay: ", StringComparison.Ordinal)}");
            ReaderPerfStats.Current.Reset();

            var busy = new List<double>();
            for (int frame = 0; frame < 360; frame++)
            {
                long t0 = Stopwatch.GetTimestamp();
                Press(window, Key.Down);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                busy.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                double left = 16.7 - Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                if (left > 1)
                {
                    PumpFor((int)left);
                }
            }

            busy.Sort();
            Console.WriteLine(
                $"{"continuous, arrow held 360 frames",-44} reached page {vm.CurrentPageIndex + 1}; frame busy p50 {Pct(busy, .5):F1} ms p95 {Pct(busy, .95):F1} ms max {busy[^1]:F0} ms, frames >16.7 ms: {busy.Count(b => b > 16.7)}");
            Console.WriteLine($"    overlay: {ReaderPerfStats.Current.Snapshot().ToString().Replace("\n", "\n    overlay: ", StringComparison.Ordinal)}");
        }
        finally
        {
            window.Close();
            PumpFor(200);
        }
    }

    private static void Report(string name, List<double> handler, List<double> moved, List<double> shown, int noMove, int noBitmap)
    {
        handler.Sort();
        moved.Sort();
        shown.Sort();
        var worst = shown.Count > 0 ? shown : moved;
        Console.WriteLine(
            $"{name,-44} {handler.Count,5} {Pct(handler, .5),10:F1}m {Pct(moved, .5),9:F0}m {Pct(shown, .5),10:F0}m {Pct(worst, .95),6:F0}m {(worst.Count == 0 ? 0 : worst[^1]),6:F0}m {worst.Count(s => s > 100),7} {noMove,8} {noBitmap,7}");
    }

    private static double Pct(List<double> sorted, double p) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * p))];

    private static void Press(Window window, Key key)
    {
        var physical = key switch
        {
            Key.Right => PhysicalKey.ArrowRight,
            Key.Left => PhysicalKey.ArrowLeft,
            Key.Down => PhysicalKey.ArrowDown,
            Key.Up => PhysicalKey.ArrowUp,
            Key.PageDown => PhysicalKey.PageDown,
            _ => PhysicalKey.Space,
        };
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
    }

    private static bool PumpUntil(Func<bool> condition, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return true;
            }

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(1);
        }

        return condition();
    }

    private static void PumpFor(int ms)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(4);
        }
        while (sw.ElapsedMilliseconds < ms);
    }

    private static int Seed(string cbz, int pages)
    {
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Probe Series", ContentType = ContentType.Comic, Publisher = "Image" };
        context.Series.Add(series);
        context.SaveChanges();
        var issue = new Issue
        {
            SeriesId = series.Id,
            Number = "1",
            FilePath = cbz,
            FileSize = new FileInfo(cbz).Length,
            PageCount = pages,
            AddedTime = DateTime.UtcNow,
        };
        context.Issues.Add(issue);
        context.SaveChanges();
        return issue.Id;
    }

    private static string BuildCbz(string root, int pages)
    {
        string cache = Path.Combine(Path.GetTempPath(), "pb_reader_probe_cache");
        Directory.CreateDirectory(cache);
        string path = Path.Combine(cache, $"probe_{pages}p_{PageWidth}x{PageHeight}.cbz");
        if (File.Exists(path))
        {
            return path;
        }

        string temp = path + ".tmp";
        using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
        {
            for (int p = 0; p < pages; p++)
            {
                var random = new Random(p * 7919);
                using var target = new RenderTargetBitmap(new PixelSize(PageWidth, PageHeight), new Vector(96, 96));
                using (var ctx = target.CreateDrawingContext())
                {
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256))), null, new Rect(0, 0, PageWidth, PageHeight));
                    for (int i = 0; i < 2500; i++)
                    {
                        var color = Color.FromRgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
                        ctx.DrawRectangle(new SolidColorBrush(color), null, new Rect(random.Next(PageWidth), random.Next(PageHeight), random.Next(4, 160), random.Next(4, 160)));
                    }
                }

                var entry = zip.CreateEntry($"page_{p:D3}.jpg", CompressionLevel.NoCompression);
                using var stream = entry.Open();
                target.Save(stream, new JpegBitmapEncoderOptions { Quality = 88 });
            }
        }

        File.Move(temp, path, overwrite: true);
        return path;
    }

    private static string? ReadArgValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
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
