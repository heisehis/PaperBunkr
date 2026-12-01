using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;
using Paperbunkr.Mobile.Views;

namespace Paperbunkr.Mobile.Tests;

/// <summary>Plan step 1.6: each setting persists (a fresh view model over a reopened database sees it) and takes effect.</summary>
public class SettingsViewModelTests
{
    private sealed class FakeThumbnails : IThumbnailStore
    {
        public long Size { get; set; } = 3 * 1024 * 1024;
        public int Cleared { get; private set; }
        public long BudgetBytes => 32L * 1024 * 1024;
        public long SizeOnDisk() => Size;

        public Task<int> ClearAsync()
        {
            Cleared++;
            int removed = Size == 0 ? 0 : 7;
            Size = 0;
            return Task.FromResult(removed);
        }
    }

    private static SettingsViewModel Create(LibraryService library, IThumbnailStore? thumbnails = null)
    {
        var theme = new ThemeService(Application.Current!, library.Settings);
        theme.Initialize(); // as the app does at start
        return new(theme, new ReaderPreferences(library.Settings), thumbnails ?? new FakeThumbnails(), "0.1 (1)");
    }

    private static void Choose(SettingsViewModel vm, string label)
    {
        Assert.True(vm.IsSheetOpen);
        vm.Sheet!.Options.Single(o => o.Label == label).ChooseCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.IsSheetOpen); // closes after the tap, one tick later
    }

    [Fact]
    public Task Defaults_follow_CE_and_the_design() => HeadlessSession.RunAsync(() =>
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
        using var storage = new FakePlatformStorage();
        var vm = Create(storage.OpenLibrary());
        Assert.Equal("Follow system", vm.ThemeText);
        Assert.Equal("Left to right", vm.DirectionText);   // CE DisplayWorkspace.RightToLeftReading = false
        Assert.Equal("Fit width", vm.FitText);             // CE BookPageLayout PageDisplayMode = FitWidth
        Assert.Equal("Slide", vm.PageTurnText);            // design §4 (CE: Fade)
        Assert.True(vm.KeepScreenOn);                      // design §5 Reader
        Assert.Equal("0.1 (1)", vm.AppVersion);
    });

    [Fact]
    public Task Theme_persists_and_switches_the_palette_now() => HeadlessSession.RunAsync(() =>
    {
        using var storage = new FakePlatformStorage();
        var app = Application.Current!;
        try
        {
            var vm = Create(storage.OpenLibrary());
            vm.ChooseThemeCommand.Execute(null);
            Assert.Equal("Theme", vm.Sheet!.Title);
            Assert.True(vm.Sheet.Options.Single(o => o.Label == "Follow system").IsSelected);
            Choose(vm, "Light");

            Assert.Equal(ThemeVariant.Light, app.RequestedThemeVariant);
            Assert.True(app.TryGetResource("PbSurface1Color", app.ActualThemeVariant, out var surface));
            Assert.Equal(Avalonia.Media.Color.Parse("#F7F3EC"), surface);   // Daylight canvas
            Assert.Equal("Light", vm.ThemeText);

            var reopened = Create(storage.OpenLibrary());                // a restart reads it back
            Assert.Equal("Light", reopened.ThemeText);
            new ThemeService(app, storage.OpenLibrary().Settings).Initialize();
            Assert.Equal(ThemeVariant.Light, app.RequestedThemeVariant);

            reopened.ChooseThemeCommand.Execute(null);
            Choose(reopened, "Dark");
            Assert.True(app.TryGetResource("PbSurface1Color", app.ActualThemeVariant, out surface));
            Assert.Equal(Avalonia.Media.Color.Parse("#0A0B0D"), surface);   // desktop default dark

            reopened.ChooseThemeCommand.Execute(null);
            Choose(reopened, "Follow system");
            Assert.Equal(ThemeVariant.Default, app.RequestedThemeVariant);
        }
        finally
        {
            app.RequestedThemeVariant = ThemeVariant.Default;
        }
    });

    [Fact]
    public Task Reader_defaults_persist() => HeadlessSession.RunAsync(() =>
    {
        using var storage = new FakePlatformStorage();
        var library = storage.OpenLibrary();
        var vm = Create(library);

        vm.ChooseDirectionCommand.Execute(null);
        Choose(vm, "Right to left (manga)");
        vm.ChooseFitCommand.Execute(null);
        Choose(vm, "Fit page");
        vm.ChoosePageTurnCommand.Execute(null);
        Choose(vm, "Crossfade");
        vm.KeepScreenOn = false;

        var settings = storage.OpenLibrary().Settings;                   // straight from the reopened database
        Assert.Equal("RightToLeft", settings.Get(SettingKeys.DefaultDirection));
        Assert.Equal("FitPage", settings.Get(SettingKeys.DefaultFit));
        Assert.Equal("Crossfade", settings.Get(SettingKeys.PageTurnAnimation));
        Assert.Equal("false", settings.Get(SettingKeys.KeepScreenOn));
        var prefs = new ReaderPreferences(settings);
        Assert.Equal((ReadingDirection.RightToLeft, FitMode.FitPage, PageTurnAnimation.Crossfade, false),
            (prefs.DefaultDirection, prefs.DefaultFit, prefs.PageTurn, prefs.KeepScreenOn));

        var reopened = Create(storage.OpenLibrary());
        Assert.Equal(("Right to left (manga)", "Fit page", "Crossfade", false),
            (reopened.DirectionText, reopened.FitText, reopened.PageTurnText, reopened.KeepScreenOn));
    });

    [Fact]
    public Task Choosing_the_selected_option_still_closes_the_sheet() => HeadlessSession.RunAsync(() =>
    {
        using var storage = new FakePlatformStorage();
        var vm = Create(storage.OpenLibrary());
        vm.ChooseFitCommand.Execute(null);
        Choose(vm, "Fit width");
        Assert.Equal("Fit width", vm.FitText);
    });

    [Fact]
    public Task Clearing_thumbnails_asks_first_and_updates_the_size() => HeadlessSession.RunAsync(async () =>
    {
        using var storage = new FakePlatformStorage();
        var thumbnails = new FakeThumbnails();
        var vm = Create(storage.OpenLibrary(), thumbnails);
        Assert.StartsWith("3.0 MB of 32 MB", vm.CacheSizeText);

        vm.AskClearThumbnailsCommand.Execute(null);
        Assert.True(vm.IsClearConfirmOpen);
        vm.CancelClearThumbnailsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.IsClearConfirmOpen);
        Assert.Equal(0, thumbnails.Cleared);

        vm.AskClearThumbnailsCommand.Execute(null);
        await vm.ConfirmClearThumbnailsCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.IsClearConfirmOpen);
        Assert.Equal(1, thumbnails.Cleared);
        Assert.StartsWith("0.0 MB of 32 MB", vm.CacheSizeText);
        Assert.Contains("cleared", vm.StatusMessage);
    });

    [Fact]
    public Task The_library_clears_its_real_thumbnail_files_and_resets_its_tiles() => HeadlessSession.RunAsync(async () =>
    {
        using var storage = new FakePlatformStorage();
        var library = storage.OpenLibrary();
        var vm = new LibraryViewModel(library, storage);
        Directory.CreateDirectory(storage.Paths.ThumbnailDirectory);
        File.WriteAllBytes(storage.Paths.ThumbnailPath(Guid.NewGuid()), new byte[2048]);
        IThumbnailStore store = vm;
        Assert.Equal(2048, store.SizeOnDisk());

        Assert.Equal(1, await store.ClearAsync());
        Assert.Equal(0, store.SizeOnDisk());
    });

    [Fact]
    public Task About_lists_what_the_app_ships_with_each_licence() => HeadlessSession.RunAsync(() =>
    {
        using var storage = new FakePlatformStorage();
        var vm = Create(storage.OpenLibrary());
        var licences = vm.Licences.ToDictionary(l => l.Name.Split(' ')[0], l => l.Licence);
        Assert.Equal("Apache-2.0", licences["SQLitePCLRaw"]);
        Assert.Equal("Public domain", licences["SQLite"]);
        Assert.Equal("MIT", licences["Microsoft.Data.Sqlite"]);
        Assert.Equal("MIT", licences["Fluent"]);
        Assert.DoesNotContain(vm.Licences, l => l.Name.Contains("FluentIcons", StringComparison.Ordinal)); // not shipped
    });

    [Fact]
    public Task Settings_view_shows_every_section_and_its_sheet_and_card_open() => HeadlessSession.RunAsync(() =>
    {
        using var storage = new FakePlatformStorage();
        var library = storage.OpenLibrary();
        var nav = new NavigationService(new object());
        var vm = Create(library);
        vm.Navigation = nav;
        nav.NavigateTo(vm);
        var shell = new MainViewModel(nav);
        var window = new Window { Content = new MainView { DataContext = shell }, Width = 412, Height = 915 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
            foreach (var section in new[] { "Settings", "Appearance", "Reader", "Storage", "About" })
                Assert.Contains(section, texts);
            Assert.False(shell.ShowAppHeader); // Settings has its own back header

            vm.ChooseThemeCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var sheet = window.GetVisualDescendants().OfType<Controls.BottomSheet>().Single();
            Assert.True(sheet.IsOpen);
            Assert.True(nav.CanGoBack);
            Assert.True(nav.GoBack());         // Android back closes the sheet first...
            Dispatcher.UIThread.RunJobs();
            Assert.False(vm.IsSheetOpen);
            Assert.Same(vm, nav.Current);      // ...and only the next back leaves Settings
            Assert.True(nav.GoBack());
            Assert.NotSame(vm, nav.Current);
        }
        finally
        {
            window.Close();
        }
    });
}
