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

public partial class App : Application
{
    private MainViewModel? mainViewModel;
    private MainView? currentView;
    private ThemeService? themeService;
    private ReaderPreferences? readerPreferences;

    public ThemeService? Theme => themeService;

    public static Func<Func<IStorageProvider?>, IPlatformStorage>? PlatformStorageFactory { get; set; }

    public static string? DisplayVersion { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        ApplyAccentToFluent();
    }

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
