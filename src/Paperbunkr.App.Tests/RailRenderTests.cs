using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Theming;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests.Theming;

[Collection(nameof(AvaloniaTestCollection))]
[Trait("Speed", "Slow")]
public class RailRenderTests : IDisposable
{
    private readonly string? _originalDb;
    private readonly string? _originalRoot;
    private readonly string _root;
    private readonly CoverCacheTestRedirect _covers;

    public RailRenderTests()
    {
        _originalDb = PaperbunkrDbContext.DatabasePathOverride;
        _originalRoot = AppDataPaths.RootOverride;
        _root = Path.Combine(Path.GetTempPath(), $"pb_pers_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        AppDataPaths.RootOverride = _root;
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_root, "paperbunkr.db");
        _covers = new CoverCacheTestRedirect();
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Probe series" };
        context.Add(new Issue { Series = series, Number = "1", FilePath = "probe-1.cbz" });
        context.SaveChanges();
        UiSettingsStore.UseFile(Path.Combine(_root, "ui-settings.json"));
    }

    public void Dispose()
    {
        try
        {
            var baseline = new ThemeService(() => PaperbunkrDb.CreateContext());
            baseline.UseSplashStore(new Paperbunkr.App.Services.Splash.SplashThemeStore(Path.Combine(_root, "splash-theme.json")));
            baseline.ApplyTheme("default");
        }
        catch (InvalidOperationException)
        {
        }

        PersonalityRuntime.Reset();
        UiSettingsStore.UseFile(null);
        PaperbunkrDbContext.DatabasePathOverride = _originalDb;
        AppDataPaths.RootOverride = _originalRoot;
        _covers.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    [Theory]
    [InlineData("default")]
    [InlineData("newsprint:paper")]
    [InlineData("arcade:dark")]
    [InlineData("nordic_frost:light")]
    [InlineData("golden_age:midnight")]
    public void TheRailIndicator_FollowsTheActiveDestination(string themeKey)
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
                    var service = new ThemeService(() => PaperbunkrDb.CreateContext());
                    service.UseSplashStore(new Paperbunkr.App.Services.Splash.SplashThemeStore(Path.Combine(_root, "splash-theme.json")));
                    service.ApplyTheme(themeKey);
                    var vm = new MainViewModel();
                    var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
                    window.Show();
                    vm.GoLibraryCommand.Execute(null);
                    RunLayout(window);
                    TestDispatcher.Drain();
                    RunLayout(window);
                    string name = "rail-" + themeKey.Replace(':', '-');
                    Settle(window);
                    AssertIndicatorSitsOnActive(window);
                    Snap(window, $"{name}-closed.png", 1366, 768);
                    vm.GoPreferencesCommand.Execute(null);
                    Settle(window);
                    AssertIndicatorSitsOnActive(window);
                    vm.GoLibraryCommand.Execute(null);
                    Settle(window);
                    AssertIndicatorSitsOnActive(window);
                    if (!vm.IsRailTop)
                    {
                        vm.ToggleNavRailPinCommand.Execute(null);
                        for (int i = 0; i < 12; i++)
                        {
                            RunLayout(window);
                            TestDispatcher.Drain();
                            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick(5);
                            System.Threading.Thread.Sleep(30);
                        }

                        Snap(window, $"{name}-open.png", 1366, 768);
                        vm.ToggleNavRailPinCommand.Execute(null);
                    }

                    window.Close();
                }
                finally { InputServiceLocator.Current = previous; }
            });
            return 0;
        });
    }

    private static void Settle(Window window)
    {
        for (int i = 0; i < 16; i++)
        {
            RunLayout(window);
            TestDispatcher.Drain();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick(5);
            System.Threading.Thread.Sleep(30);
        }
    }

    private static void AssertIndicatorSitsOnActive(MainWindow window)
    {
        var indicator = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "RailIndicator");
        var active = window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("rail") && !b.Classes.Contains("pinToggle") && b.Classes.Contains("active"));
        Assert.True(indicator.IsVisible);
        var expected = active.TranslatePoint(default, window)!.Value;
        var actual = indicator.TranslatePoint(default, window)!.Value;
        Assert.InRange(actual.X, expected.X - 1.5, expected.X + 1.5);
        Assert.InRange(actual.Y, expected.Y - 1.5, expected.Y + 1.5);
        Assert.Equal(active.Bounds.Width, indicator.Width, 0.5);
    }

    private static void Snap(Window window, string name, int width, int height)
    {
        string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
    }
}
