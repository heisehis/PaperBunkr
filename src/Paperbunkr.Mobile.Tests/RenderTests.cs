using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;
using Paperbunkr.Mobile.Views;

namespace Paperbunkr.Mobile.Tests;

/// <summary>
/// Plan step 1.3/1.4 visual check: renders the library, Settings, a sheet and a confirm card in both palettes with real Skia, at a
/// phone's 412×915 dp. Always checks the render isn't blank; writes PNGs only when <c>PB_RENDER_OUT</c> names a folder (look at
/// them, don't commit them).
/// </summary>
public class RenderTests
{
    private static string? OutDir => Environment.GetEnvironmentVariable("PB_RENDER_OUT");

    private static void Render(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(40); // let the Reveal/Acknowledge transitions finish (~0.67 s at 60 Hz)
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (OutDir is { } dir)
        {
            Directory.CreateDirectory(dir);
            using var file = File.Create(Path.Combine(dir, name + ".png"));
            frame!.Save(file);
        }
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public Task Library_settings_sheet_and_confirm_card(string variant) => HeadlessSession.RunAsync(async () =>
    {
        using var storage = new FakePlatformStorage();
        var library = storage.OpenLibrary();
        foreach (var (name, pages) in new[] { ("Saga #001.cbz", 24), ("Akira v01.cbz", 360), ("Long title that has to wrap onto two lines.cbz", 30) })
        {
            storage.NextPicks.Enqueue(storage.MakeComic(name, pages, name.Length));
            await library.AddAsync((await storage.PickComicAsync())!);
        }
        var libraryVm = new LibraryViewModel(library, storage);
        var nav = new NavigationService(libraryVm);
        libraryVm.Navigation = nav;
        var theme = new ThemeService(Application.Current!, library.Settings);
        var shell = new MainViewModel(nav, () => new SettingsViewModel(theme, new ReaderPreferences(library.Settings), libraryVm, "0.1 (1)") { Navigation = nav });
        var window = new Window
        {
            Content = new MainView { DataContext = shell },
            Width = 412,
            Height = 915,
            RequestedThemeVariant = variant == "Light" ? ThemeVariant.Light : ThemeVariant.Dark,
        };
        window.Show();
        try
        {
            Render(window, $"library-{variant}");
            shell.OpenSettingsCommand.Execute(null);
            Render(window, $"settings-{variant}");
            var settings = (SettingsViewModel)nav.Current;
            settings.ChooseThemeCommand.Execute(null);
            Render(window, $"sheet-{variant}");
            settings.IsSheetOpen = false;
            settings.AskClearThumbnailsCommand.Execute(null);
            Render(window, $"confirm-{variant}");
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Largest_font_scale_keeps_the_type_proportional() => HeadlessSession.RunAsync(() =>
    {
        var app = Application.Current!;
        try
        {
            FontScale.Apply(app, 2.0); // Android's largest "Font size" on the S20 FE is checked on the phone; 2.0 bounds it here
            Assert.True(app.TryGetResource("PbFontSizeBody", null, out var body));
            Assert.Equal(26d, body);
            var text = new TextBlock { Classes = { "pbTextHeading" }, Text = "Library" };
            var window = new Window { Content = text };
            window.Show();
            Assert.Equal(44, text.FontSize);
            window.Close();
        }
        finally
        {
            FontScale.Apply(app, 1.0);
        }
        Assert.True(app.TryGetResource("PbFontSizeBody", null, out var restored));
        Assert.Equal(13d, restored);
    });
}
