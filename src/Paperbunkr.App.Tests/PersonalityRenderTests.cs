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
public class PersonalityRenderTests : IDisposable
{
    private readonly string? _originalDb;
    private readonly string? _originalRoot;
    private readonly string _root;
    private readonly CoverCacheTestRedirect _covers;

    public PersonalityRenderTests()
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
    [InlineData("newsprint:paper", "top", "pbDialogSheet")]
    [InlineData("arcade:dark", "left", "pbDialogNeon")]
    [InlineData("blueprint:cyanotype", "top", "pbDialogTitleblock")]
    [InlineData("matrix:dark", "top", "pbDialogTerminal")]
    [InlineData("screentone:paper", "left", "pbDialogSpeech")]
    [InlineData("kraft", "left", "pbDialogSheet")]
    [InlineData("nordic_frost:dark", "left", "pbDialogFrosted")]
    [InlineData("nordic_frost:light", "left", "pbDialogFrosted")]
    [InlineData("windows_11:dark", "left", "pbDialogFrosted")]
    [InlineData("windows_11:light", "left", "pbDialogFrosted")]
    [InlineData("tokyo_midnight:dark", "left", "pbDialogNeon")]
    [InlineData("tokyo_midnight:daybreak", "left", "pbDialogSheet")]
    [InlineData("sunset_boulevard:dusk", "top", "pbDialogMarquee")]
    [InlineData("sunset_boulevard:dawn", "top", "pbDialogFrosted")]
    [InlineData("crimson_ink:dark", "left", "pbDialogSheet")]
    [InlineData("crimson_ink:paper", "left", "pbDialogSheet")]
    [InlineData("dune:day", "left", "pbDialogTitleblock")]
    [InlineData("dune:night", "left", "pbDialogTitleblock")]
    [InlineData("golden_age:day", "left", "pbDialogDeco")]
    [InlineData("golden_age:midnight", "left", "pbDialogDeco")]
    public void ATierAThemeChangesTheShell_AndTheDialogFrame(string themeKey, string rail, string dialogClass)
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
                    Assert.Equal(rail, PersonalityRuntime.Current.Rail);
                    Assert.Empty(PersonalityRuntime.Current.Issues);

                    var vm = new MainViewModel();
                    var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
                    window.Show();
                    vm.GoLibraryCommand.Execute(null);
                    vm.Library.LoadFromDatabase();
                    RunLayout(window);
                    TestDispatcher.Drain();
                    RunLayout(window);
                    Assert.Contains(dialogClass, window.Classes);
                    Assert.Equal(rail == "top", vm.IsRailTop);
                    Snap(window, $"pers-{themeKey.Replace(':', '-')}-library.png", 1366, 768);

                    var dialog = new Window
                    {
                        Width = 700,
                        Height = 420,
                        Content = new DialogCard { Title = "Edit collection", Subtitle = "Name it and pick a cover.", Content = new TextBlock { Text = "Marvel run" }, Footer = new Button { Content = "Save" } },
                    };
                    using var sync = PersonalityClassSync.Attach(dialog);
                    dialog.Show();
                    RunLayout(dialog);
                    Snap(dialog, $"pers-{themeKey.Replace(':', '-')}-dialog.png", 700, 420);
                    dialog.Close();
                    window.Close();
                }
                finally { InputServiceLocator.Current = previous; }
            });
            return 0;
        });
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
