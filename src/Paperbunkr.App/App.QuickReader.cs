using System;
using System.Diagnostics;
using Avalonia.Controls.ApplicationLifetimes;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Theming.Runtime;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App;

public partial class App
{
    private IInputService? _quickInput;
    private ThemeService? _quickTheme;

    private void RunQuickReaderStartup(IClassicDesktopStyleApplicationLifetime desktop, string path)
    {
        try
        {
            var watch = Stopwatch.StartNew();
            var lookup = LibraryLookup.Find(path);
            var settings = lookup.Settings ?? new AppSettings();
            var input = CreateInputService();
            input.GamepadEnabled = settings.GamepadEnabled;
            InputServiceLocator.Current = input;
            DiagnosticsService.LogMilestone($"  [t+{watch.ElapsedMilliseconds}ms] quick reader input ready.");

            var themeService = new ThemeService(PaperbunkrDb.CreateContext, null, new FileThemeOverrideStore(FileThemeOverrideStore.DefaultPath()));
            themeService.ApplySettings(settings);
            DiagnosticsService.LogMilestone($"  [t+{watch.ElapsedMilliseconds}ms] quick reader appearance ready.");

            _quickInput = input;
            _quickTheme = themeService;
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;
            ShowQuickReader(desktop, path, lookup);
            ListenForOtherLaunches(desktop);
        }
        catch (Exception ex)
        {
            DiagnosticsService.ReportFatalStartupError("Quick reader startup", ex);
        }
    }

    private void ShowQuickReader(IClassicDesktopStyleApplicationLifetime desktop, string path, LibraryLookupResult lookup)
    {
        var watch = Stopwatch.StartNew();
        var viewModel = new QuickReaderViewModel(_quickInput!);
        var window = new QuickReaderWindow(_quickInput!) { DataContext = viewModel };
        viewModel.CloseRequested += window.Close;
        viewModel.LibraryRequested += file => _ = BecomeFullAppAsync(desktop, Array.Empty<string>(), file);
        window.Closed += (_, _) => OnQuickWindowClosed(desktop, window);
        _quickViewModel = viewModel;
        _quickWindow = window;
        desktop.MainWindow = window;
        window.Show();
        BootstrapSentinel.Clear();
        DiagnosticsService.LogMilestone($"  [t+{watch.ElapsedMilliseconds}ms] quick reader window shown.");

        viewModel.Open(path, lookup);
        DiagnosticsService.LogMilestone($"  [t+{watch.ElapsedMilliseconds}ms] quick reader opened the file.");
    }

    private static InputService CreateInputService() =>
        new(
            InputActionCatalog.CreateWithCoreActions(),
            new JsonKeymapStore(JsonKeymapStore.DefaultPath(), log: DiagnosticsService.LogMilestone),
            new AvaloniaInputSuppressionProbe(),
            DiagnosticsService.LogMilestone);
}
