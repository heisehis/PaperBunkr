using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.App.Models;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ShellRenderTests : IDisposable
{
    private readonly string? _originalDb;
    private readonly string? _originalRoot;
    private readonly string _root;
    private readonly CoverCacheTestRedirect _covers;

    public ShellRenderTests()
    {
        _originalDb = PaperbunkrDbContext.DatabasePathOverride;
        _originalRoot = AppDataPaths.RootOverride;
        _root = Path.Combine(Path.GetTempPath(), $"pb_probe_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        AppDataPaths.RootOverride = _root;
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_root, "paperbunkr.db");
        _covers = new CoverCacheTestRedirect();
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Probe series" };
        context.Add(new Issue { Series = series, Number = "1", FilePath = "probe-1.cbz" });
        context.SaveChanges();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDb;
        AppDataPaths.RootOverride = _originalRoot;
        _covers.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void TheShell_RendersTitleStrip_Badge_ProgressLine_AndTightLayout()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                var previous = InputServiceLocator.Current;
                InputServiceLocator.Current = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
                try
                {
                    var vm = new MainViewModel();
                    var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
                    window.Show();
                    vm.GoLibraryCommand.Execute(null);
                    vm.Library.LoadFromDatabase();
                    RunLayout(window);
                    TestDispatcher.Drain();
                    RunLayout(window);

                    Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                        t => t.IsEffectivelyVisible && t.Text == "Probe series");
                    Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                        t => t.IsEffectivelyVisible && t.Text == "Library" && t.Foreground is not null);
                    Snap(window, "shell-01-library.png");

                    var job = vm.Activity.StartJob(ActivityJobKind.LibraryScan, "Scan");
                    job.Report(42, 100, "42 / 100");
                    vm.Activity.RaiseAlert(Paperbunkr.App.Services.WantedNotices.NewReleases(2, new[] { "Saga #54", "Bone #1" }, DateTime.UtcNow));
                    RunLayout(window);
                    TestDispatcher.Drain();
                    RunLayout(window);
                    Assert.True(vm.HasWantedAttention);
                    Assert.True(vm.StatusBar.HasActiveJobs);
                    Snap(window, "shell-02-job-and-badge.png");

                    window.Width = 1050;
                    RunLayout(window);
                    TestDispatcher.Drain();
                    RunLayout(window);
                    Assert.True(vm.IsTightWindow);
                    Snap(window, "shell-03-tight.png");

                    window.Width = 1366;
                    vm.OpenShortcutSheet();
                    RunLayout(window);
                    TestDispatcher.Drain();
                    RunLayout(window);
                    Assert.True(vm.ShortcutSheet.IsOpen);
                    Snap(window, "shell-04-shortcuts.png");
                    window.Close();
                }
                finally { InputServiceLocator.Current = previous; }
            });
            return 0;
        });
    }

    [Fact]
    public void TheActivityDrawer_OpensWithVisibleContent()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                var previous = InputServiceLocator.Current;
                InputServiceLocator.Current = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
                try
                {
                    var vm = new MainViewModel();
                    var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
                    window.Show();
                    vm.GoLibraryCommand.Execute(null);
                    vm.Library.LoadFromDatabase();
                    var job = vm.Activity.StartJob(ActivityJobKind.LibraryScan, "Scan");
                    job.Report(42, 100, "42 / 100");
                    RunLayout(window);
                    TestDispatcher.Drain();

                    Paperbunkr.App.Theming.Motion.MotionPolicy.SetTimeScaleForTests(0);
                    vm.ActivityCenter.OpenDrawerCommand.Execute(null);
                    for (int i = 0; i < 60; i++)
                    {
                        RunLayout(window);
                        TestDispatcher.Drain();
                        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick(5);
                        System.Threading.Thread.Sleep(20);
                    }

                    Snap(window, "shell-05-drawer.png");
                    var drawer = window.GetVisualDescendants().OfType<ActivityDrawerView>().Single();
                    var root = drawer.GetVisualDescendants().OfType<Border>().First(b => b.Name == "DrawerRoot");
                    Assert.True(drawer.Classes.Contains("open"), "open class");
                    double beforeTransitionsRemoved = root.Opacity;
                    string transitionInfo = $"count {root.Transitions?.Count}";
                    root.Transitions = null;
                    RunLayout(window);
                    TestDispatcher.Drain();
                    Assert.True(root.Opacity > 0.9, $"after removing transitions opacity {root.Opacity} (before {beforeTransitionsRemoved}); transitions [{transitionInfo}]");
                    Assert.True(root.Opacity > 0.9, $"DrawerRoot opacity {root.Opacity}, bounds {root.Bounds}, classes {string.Join(',', drawer.Classes)}");
                    Assert.True(vm.ActivityCenter.IsDrawerOpen);
                    Assert.True(drawer.IsEffectivelyVisible, "drawer visible");
                    Assert.True(drawer.Opacity > 0.9, $"drawer opacity {drawer.Opacity}");
                    Assert.True(drawer.Bounds.Height > 100, $"drawer height {drawer.Bounds.Height}");
                    Paperbunkr.App.Theming.Motion.MotionPolicy.SetTimeScaleForTests(1);
                    window.Close();
                }
                finally { InputServiceLocator.Current = previous; }
            });
            return 0;
        });
    }

    private static void Snap(Window window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)window.Width, (int)window.Height));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
    }
}
