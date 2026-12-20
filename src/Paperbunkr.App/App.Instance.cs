using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;

namespace Paperbunkr.App;

public partial class App
{
    private QuickReaderViewModel? _quickViewModel;
    private QuickReaderWindow? _quickWindow;
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;
    private bool _upgrading;

    private void ListenForOtherLaunches(IClassicDesktopStyleApplicationLifetime desktop) =>
        SingleInstance.Current?.SetHandler(args => Dispatcher.UIThread.Post(() => OnOtherLaunch(desktop, args)));

    private void OnOtherLaunch(IClassicDesktopStyleApplicationLifetime desktop, string[] args)
    {
        if (_upgrading)
        {
            Dispatcher.UIThread.Post(() => OnOtherLaunch(desktop, args), DispatcherPriority.Background);
            return;
        }

        try
        {
            if (_quickWindow is { IsClosingDown: true })
            {
                DetachQuickReader(desktop);
                _standby = true;
            }

            if (_standby)
            {
                if (StartupMode.TryGetReaderPath(args, out var comic))
                {
                    OpenComicFromStandby(desktop, comic);
                }
                else
                {
                    OpenFullAppFromStandby(desktop, args);
                }

                return;
            }

            switch (InstanceRouting.Route(_quickWindow is not null, args, out var path))
            {
                case InstanceRoute.ReadInQuickReader:
                    _quickViewModel!.Open(path);
                    BringToFront(_quickWindow!);
                    break;
                case InstanceRoute.BecomeFullApp:
                    BringToFront(_quickWindow!);
                    _ = BecomeFullAppAsync(desktop, args, null);
                    break;
                default:
                    if (_mainWindow is not null)
                    {
                        _mainWindow.BringToFront();
                        _mainViewModel?.OpenFromArguments(args);
                    }

                    break;
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Couldn't handle another launch: {ex.GetType().Name} {ex.Message}");
        }
    }

    private static void BringToFront(Window window)
    {
        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
        bool topmost = window.Topmost;
        window.Topmost = true;
        window.Topmost = topmost;
    }

    private async Task BecomeFullAppAsync(IClassicDesktopStyleApplicationLifetime desktop, string[] args, string? addOrOpenPath)
    {
        if (_upgrading || _quickViewModel is null || _quickWindow is null)
        {
            return;
        }

        _upgrading = true;
        var quickViewModel = _quickViewModel;
        var quickWindow = _quickWindow;
        var progress = new SplashViewModel();
        progress.PropertyChanged += (_, _) => quickViewModel.UpgradeStatus = progress.StatusMessage;
        quickViewModel.UpgradeStatus = progress.StatusMessage;
        try
        {
            var handover = new StartupHandover(
                args,
                PrepareAsync: async () =>
                {
                    quickViewModel.Reader.SuspendReading();
                    return addOrOpenPath is null ? null : await ExternalFileImport.AddAsync(addOrOpenPath, new RecentReaderFiles());
                },
                CurrentPage: () => quickViewModel.Reader.CurrentPageNumber,
                Place: window => PlaceLike(window, quickWindow),
                Finish: () =>
                {
                    quickViewModel.Reader.SuspendReading();
                    desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
                    _quickWindow = null;
                    _quickViewModel = null;
                    quickWindow.CloseForHandOver();
                });

            await RunStartupSequenceAsync(desktop, null, progress, DateTime.UtcNow, 5, handover);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Opening the full app failed: {ex}");
            quickViewModel.ShowError("Couldn't open your library", ex.Message);
        }
        finally
        {
            quickViewModel.UpgradeStatus = null;
            _upgrading = false;
        }
    }

    private static void PlaceLike(Window target, Window source)
    {
        target.WindowStartupLocation = WindowStartupLocation.Manual;
        target.Position = source.Position;
        target.Width = Math.Max(source.ClientSize.Width, target.MinWidth);
        target.Height = Math.Max(source.ClientSize.Height, target.MinHeight);
        target.WindowState = source.WindowState;
    }
}

internal sealed record StartupHandover(
    string[] Args,
    Func<Task<int?>> PrepareAsync,
    Func<int> CurrentPage,
    Action<MainWindow> Place,
    Action Finish);
