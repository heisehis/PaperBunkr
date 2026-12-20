using System;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App;

public partial class App
{
    private StandbyTrayIcon? _standbyIcon;
    private bool _standby;
    private string[]? _launchArgs;

    private void OnQuickWindowClosed(IClassicDesktopStyleApplicationLifetime desktop, QuickReaderWindow window)
    {
        (window.DataContext as ViewModels.QuickReaderViewModel)?.Reader.ReleaseReading();
        window.DataContext = null;
        if (!ReferenceEquals(window, _quickWindow))
        {
            return;
        }

        DetachQuickReader(desktop);
        if (UiSettingsStore.Current.KeepReadyInTray && SingleInstance.Current is { IsPrimary: true })
        {
            EnterStandby(desktop);
        }
        else
        {
            desktop.Shutdown();
        }
    }

    private void DetachQuickReader(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _quickWindow = null;
        _quickViewModel = null;
        desktop.MainWindow = null;
    }

    private void EnterStandby(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _standby = true;
        if (_standbyIcon is null)
        {
            _standbyIcon = new StandbyTrayIcon();
            _standbyIcon.OpenRequested += () => OpenFullAppFromStandby(desktop, Array.Empty<string>());
            _standbyIcon.QuitRequested += () =>
            {
                _standbyIcon?.Dispose();
                desktop.Shutdown();
            };
        }

        _standbyIcon.IsVisible = true;
        GC.Collect();
        DiagnosticsService.LogMilestone("Standing by for the next comic.");
    }

    private void LeaveStandby()
    {
        _standby = false;
        if (_standbyIcon is not null)
        {
            _standbyIcon.IsVisible = false;
        }
    }

    private void OpenComicFromStandby(IClassicDesktopStyleApplicationLifetime desktop, string path)
    {
        LeaveStandby();
        var lookup = LibraryLookup.Find(path);
        _quickTheme?.ApplySettings(lookup.Settings ?? new AppSettings());
        ShowQuickReader(desktop, path, lookup);
        BringToFront(_quickWindow!);
    }

    private void OpenFullAppFromStandby(IClassicDesktopStyleApplicationLifetime desktop, string[] args)
    {
        if (!_standby)
        {
            return;
        }

        LeaveStandby();
        _launchArgs = args;
        desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
        _ = RunDesktopStartupAsync(desktop);
    }
}
