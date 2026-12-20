using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Splash;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.App.Views.Splash;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class SplashSceneRenderTests
{
    private static string Skins([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", "Paperbunkr.App", "Assets", "Skins"));

    [Fact]
    public void EveryNonDefaultEffect_HasItsOwnScene()
    {
        var scenes = PersonalityAxes.SplashEffects.Where(e => e != "dots").Select(e => SplashScenes.Create(e)).ToList();

        Assert.All(scenes, Assert.NotNull);
        Assert.Equal(scenes.Count, scenes.Select(s => s!.GetType()).Distinct().Count());
        Assert.Null(SplashScenes.Create("dots"));
    }

    [Fact]
    public void EveryBuiltInTheme_DrawsItsSplashMidEntranceAndSettled()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
                foreach (string key in ThemeCatalog.BuiltInKeys)
                {
                    var document = ThemeDocumentParser.Parse(File.ReadAllText(Path.Combine(Skins(), key, "theme.json")), key, new List<ThemeDiagnostic>())!;
                    var resolved = ThemeResolver.Resolve(document, document.DefaultVariant.Id);
                    var palette = SplashPalette.FromTheme(LegacyThemeAdapter.FromResolved(resolved))! with { Effect = ThemeService.EffectFor(resolved) };
                    var window = new SplashWindow(reducedMotion: true, ambientMotionEnabled: false, palette) { DataContext = new SplashViewModel() };
                    window.Show();
                    ((SplashViewModel)window.DataContext).ReportPhase(3, 5, "Indexing covers…");
                    var layer = window.FindControl<SplashEffectLayer>("Effects")!;
                    foreach (var (seconds, label) in new[] { (0.45, "mid"), (3.0, "end") })
                    {
                        layer.ShowAt(seconds);
                        RunLayout(window);
                        using var bitmap = new RenderTargetBitmap(new PixelSize(512, 372));
                        bitmap.Render(window);
                        if (!string.IsNullOrEmpty(folder))
                        {
                            Directory.CreateDirectory(folder);
                            bitmap.Save(Path.Combine(folder, $"scene-{label}-{key}.png"), PngBitmapEncoderOptions.Default);
                        }
                    }

                    window.Close();
                }
            });
            return 0;
        });
    }
}
