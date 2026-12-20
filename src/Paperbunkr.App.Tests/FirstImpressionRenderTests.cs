using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services.Splash;
using Paperbunkr.App.Views;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class FirstImpressionRenderTests
{
    [Theory]
    [InlineData("dots", "#1A1A1A", "#F7931E", "#F5F0E6")]
    [InlineData("ticker", "#ECE5D4", "#B3261E", "#16140F")]
    [InlineData("arcade-grid", "#1A1033", "#FF71CE", "#F3E9FF")]
    [InlineData("blueprint-draft", "#0C3A6B", "#FFD54A", "#E6F2FF")]
    [InlineData("matrix-rain", "#030803", "#00FF41", "#B8FFC8")]
    [InlineData("screentone-impact", "#F5F0E6", "#A52A2A", "#16140F")]
    [InlineData("kraft-fiber", "#E8D4AD", "#805A32", "#30251A")]
    [InlineData("golden-sunburst", "#241A13", "#D6A744", "#FFF2D1")]
    [InlineData("crimson-ink", "#1B1115", "#D9485F", "#FCE9E7")]
    [InlineData("risograph-register", "#F5EFE1", "#E34855", "#182039")]
    [InlineData("dune-heat", "#18130F", "#D79B52", "#EFE0C5")]
    [InlineData("reading-lamplight", "#171513", "#DBA85B", "#F2E9D6")]
    [InlineData("abyss-current", "#061A24", "#2AD7C5", "#D5F4F1")]
    [InlineData("tokyo-neon", "#100B19", "#FF5FA2", "#F5E9FF")]
    [InlineData("sunset-marquee", "#2A1325", "#FF9C5B", "#FFE4BD")]
    [InlineData("canopy-leaves", "#10231B", "#75B86A", "#E5F1D6")]
    [InlineData("nordic-snow", "#142431", "#A8D8F0", "#F3FBFF")]
    [InlineData("graphite-hatch", "#1B1B1C", "#C6BDAA", "#F0ECE4")]
    [InlineData("windows-ribbon", "#F5F7FA", "#4D83D5", "#1D2736")]
    [InlineData("daylight-paper", "#F7F3EC", "#985A27", "#2A2620")]
    [InlineData("colorblind-signal", "#101820", "#F0C94A", "#F5F5F0")]
    [InlineData("contrast-hardline", "#000000", "#FFFFFF", "#FFFFFF")]
    public void TheSplash_RendersItsThemeEffect(string effect, string surface, string accent, string text)
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                var palette = SplashPalette.Default with
                {
                    Surface = Color.Parse(surface),
                    Accent = Color.Parse(accent),
                    AccentText = Color.Parse(accent),
                    Text = Color.Parse(text),
                    Effect = effect,
                };
                var window = new SplashWindow(reducedMotion: true, ambientMotionEnabled: false, palette);
                window.Show();
                RunLayout(window);
                Snap(window, $"splash-{effect}.png");
                window.Close();
            });
            return 0;
        });
    }

    [Fact]
    public void TheCrashAndRecoveryWindows_UseTheFixedBrandPalette()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("daylight", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                var crash = new CrashReportWindow("System.IO.IOException: The process cannot access the file", allowContinue: true);
                crash.Show();
                RunLayout(crash);
                var background = Assert.IsAssignableFrom<ISolidColorBrush>(crash.TryFindResource("PbSurface3Brush", out var found) ? found : null);
                Assert.Equal(Color.Parse("#231E17"), background.Color);
                Snap(crash, "crash-window.png");
                crash.Close();

                var recovery = new DatabaseRecoveryWindow("SQLite reported a structural problem.", new[] { "backup-1.db", "backup-2.db" });
                recovery.Show();
                RunLayout(recovery);
                Snap(recovery, "recovery-window.png");
                recovery.Close();
            });
            return 0;
        });
    }

    private static void Snap(Window window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Max(1, window.Width), (int)Math.Max(1, window.Height)));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
    }
}
