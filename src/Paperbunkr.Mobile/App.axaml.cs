using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;
using Paperbunkr.Mobile.Views;

namespace Paperbunkr.Mobile;

/// <summary>
/// The mobile shell's application. Single-view only: Android hosts it through <see cref="IActivityApplicationLifetime"/>
/// (Avalonia 12's activity lifetime, which may ask for a new view when the activity is recreated), anything else through
/// <see cref="ISingleViewApplicationLifetime"/>. The view model is created once and reused, so a recreated view keeps the
/// navigation state; everything durable lives in the Core library service.
/// </summary>
public partial class App : Application
{
    private MainViewModel? mainViewModel;
    private MainView? currentView;
    private ThemeService? themeService;
    private ReaderPreferences? readerPreferences;

    public ThemeService? Theme => themeService;

    /// <summary>Set by the platform head before the app starts: builds its storage, given a way to reach the current
    /// <see cref="IStorageProvider"/> (for the picker). Null in headless tests and on platforms without a head yet, in which
    /// case the library shows its placeholder.</summary>
    public static Func<Func<IStorageProvider?>, IPlatformStorage>? PlatformStorageFactory { get; set; }

    /// <summary>The installed version (the Android head sets it from the package); Settings > About shows it.</summary>
    public static string? DisplayVersion { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        ApplyAccentToFluent();
    }

    /// <summary>Fluent's own controls (the check box) take their accent from its palettes, not from our token keys: give each
    /// palette the token's accent so they match (Dark = the desktop accent, Light = Daylight's).</summary>
    private void ApplyAccentToFluent()
    {
        if (Styles.OfType<FluentTheme>().FirstOrDefault() is not { } fluent)
            return;
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            if (Resources.TryGetResource("PbAccentColor", variant, out var value) && value is Color accent)
                fluent.Palettes[variant] = new ColorPaletteResources { Accent = accent };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IActivityApplicationLifetime activity)
            activity.MainViewFactory = CreateMainView;
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
            singleView.MainView = CreateMainView();

        // Background / foreground (plan Step 8): AppLifecycle is also fed by the Android activity (OnStop, OnTrimMemory).
        AppLifecycle.Current = new AppLifecycle(() => mainViewModel?.Navigation.Current);
        if (this.TryGetFeature<IActivatableLifetime>() is { } activatable)
        {
            activatable.Deactivated += (_, e) =>
            {
                if (e.Kind == ActivationKind.Background)
                    AppLifecycle.Current?.OnBackground();
            };
            activatable.Activated += (_, e) =>
            {
                if (e.Kind == ActivationKind.Background)
                    AppLifecycle.Current?.OnForeground();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    internal MainView CreateMainView()
    {
        if (mainViewModel is null)
        {
            var root = CreateRootPage(out var library);
            var navigation = new NavigationService(root);
            if (library is not null)
                library.Navigation = navigation;
            if (root is WelcomeViewModel welcome)
                welcome.Navigation = navigation;
            Func<object>? createSettings = themeService is not null && readerPreferences is not null && library is not null
                ? () => new SettingsViewModel(themeService, readerPreferences, library, DisplayVersion) { Navigation = navigation }
                : null;
            mainViewModel = new MainViewModel(navigation, createSettings);
        }
        currentView = new MainView { DataContext = mainViewModel };
        return currentView;
    }

    private object CreateRootPage(out LibraryViewModel? libraryViewModel)
    {
        if (PlatformStorageFactory is null)
        {
            libraryViewModel = null;
            return new LibraryPlaceholderViewModel();
        }
        var storage = PlatformStorageFactory(() => currentView is null ? null : TopLevel.GetTopLevel(currentView)?.StorageProvider);
        // Opening the database and the one-time catalog.json import run off the UI thread (design §6), but before the first
        // view: the root page depends on what the library holds.
        var library = Task.Run(() => new LibraryService(Database.Open(storage.Paths.DatabasePath), storage, storage.Paths))
            .GetAwaiter().GetResult();
        library.Log = message => Console.WriteLine("[Paperbunkr] library: " + message);
        LogStartup(library);

        var settings = library.Settings;
        themeService = new ThemeService(this, settings);
        themeService.Initialize();
        readerPreferences = new ReaderPreferences(settings);
        libraryViewModel = new LibraryViewModel(library, storage);
        return library.HasEverAdded
            ? libraryViewModel
            : new WelcomeViewModel(storage, library, libraryViewModel);
    }

    /// <summary>Logcat evidence for the import (plan step 1.2): counts and progress checksums, never titles or file names.</summary>
    private static void LogStartup(LibraryService library)
    {
        var import = library.ImportResult;
        var entries = library.Entries;
        string progress = $"{entries.Count} entries, {entries.Count(e => e.Progress.LastPageRead > 0)} with progress, "
            + $"sum current page {entries.Sum(e => (long)e.Progress.CurrentPage)}, sum last page read {entries.Sum(e => (long)e.Progress.LastPageRead)}, "
            + $"{entries.Count(e => e.DirectionOverride is not null)} direction overrides, {entries.Count(e => e.Inaccessible is not null)} unreachable";
        Console.WriteLine($"[Paperbunkr] startup: catalog import {import.Outcome}, imported {import.ImportedCount}; library {progress}; "
            + $"last used direction {library.LastUsedDirection?.ToString() ?? "none"}");
        if (import.Message is { } message)
            Console.WriteLine("[Paperbunkr] startup: import message: " + message);
        if (library.LoadProblem is { } problem)
            Console.WriteLine("[Paperbunkr] startup: database recovered: " + problem.Reason);
    }
}
