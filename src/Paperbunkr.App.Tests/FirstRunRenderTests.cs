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
public class FirstRunRenderTests : IDisposable
{
    private readonly string? _originalDb;
    private readonly string? _originalRoot;
    private readonly string _root;
    private readonly CoverCacheTestRedirect _covers;

    public FirstRunRenderTests()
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
    [InlineData("default", 1366, 768)]
    [InlineData("newsprint:paper", 1024, 640)]
    [InlineData("arcade:dark", 1366, 768)]
    [InlineData("blueprint:cyanotype", 1366, 768)]
    public void TheWelcomeAndEveryTourStep_FitAndPointAtTheirTarget(string themeKey, int width, int height)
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
                    var window = new MainWindow { DataContext = vm, Width = width, Height = height };
                    window.Show();
                    Settle(window);
                    string name = themeKey.Replace(':', '-');

                    vm.OpenWelcomeOverlayCommand.Execute(true);
                    vm.Welcome.ApplyLookCommand.Execute(themeKey);
                    Settle(window);
                    var preview = window.GetVisualDescendants().OfType<SplashEffectLayer>().Single(l => l.Name == "Preview");
                    preview.Stop();
                    preview.ShowStatic();
                    RunLayout(window);
                    Snap(window, $"welcome-{name}.png", width, height);
                    var skip = window.GetVisualDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "WelcomeSkip");
                    var skipBottom = skip.TranslatePoint(new Point(skip.Bounds.Width, skip.Bounds.Height), window)!.Value;
                    Assert.True(skipBottom.X <= width && skipBottom.Y <= height, $"Skip ends at {skipBottom}");

                    vm.Welcome.SkipCommand.Execute(null);
                    vm.DeclineTourCommand.Execute(null);
                    vm.GoLibraryCommand.Execute(null);
                    Settle(window);
                    var stay = new CommunityToolkit.Mvvm.Input.RelayCommand(() => { });
                    var tour = new WelcomeTourOverlayViewModel(stay, stay, stay, stay, stay, stay, stay, stay, () => { }, stay);
                    var overlay = window.GetVisualDescendants().OfType<WelcomeTourOverlay>().Single();
                    overlay.DataContext = tour;
                    ((Control)overlay.Parent!).IsVisible = true;
                    tour.Open();
                    for (int step = 0; step < tour.Steps.Count; step++)
                    {
                        Settle(window);
                        Assert.Equal(step, tour.CurrentStepIndex);
                        var callout = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Callout");
                        var ring = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Ring");
                        var target = window.FindControl<Control>(tour.CurrentStep.TargetElementName)!;
                        var targetAt = target.TranslatePoint(default, window)!.Value;
                        var ringAt = ring.TranslatePoint(default, window)!.Value;
                        Assert.InRange(ringAt.X - targetAt.X, -8, -4);
                        Assert.InRange(ringAt.Y - targetAt.Y, -8, -4);
                        var calloutAt = callout.TranslatePoint(default, window)!.Value;
                        Assert.True(calloutAt.X >= 0 && calloutAt.Y >= 0 && calloutAt.X + callout.Bounds.Width <= width && calloutAt.Y + callout.Bounds.Height <= height, $"callout at {calloutAt} size {callout.Bounds.Size}");
                        if (step is 0 or 2 or 8)
                        {
                            Snap(window, $"tour-{name}-{step}.png", width, height);
                        }

                        if (step < tour.Steps.Count - 1)
                        {
                            tour.NextCommand.Execute(null);
                        }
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
