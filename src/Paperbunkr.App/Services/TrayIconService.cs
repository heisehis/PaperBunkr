using System;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Paperbunkr.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly TrayIcon _trayIcon;

    public event Action? RestoreRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Paperbunkr.App/Assets/paperbunkr.ico"))),
            ToolTipText = "Paperbunkr",
            IsVisible = false,
        };
        _trayIcon.Clicked += (_, _) => RestoreRequested?.Invoke();

        var restoreItem = new NativeMenuItem("Restore");
        restoreItem.Click += (_, _) => RestoreRequested?.Invoke();

        var exitItem = new NativeMenuItem("Exit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _trayIcon.Menu = new NativeMenu { Items = { restoreItem, exitItem } };
    }

    public bool IsVisible
    {
        get => _trayIcon.IsVisible;
        set => _trayIcon.IsVisible = value;
    }

    private bool? _dotShown;

    public void SetAccentDot(bool show, bool rerender = false)
    {
        if (_dotShown == show && !rerender)
        {
            return;
        }

        try
        {
            _trayIcon.Icon = TaskbarBadgeIcons.RenderTray(show);
            _dotShown = show;
        }
        catch
        {
        }
    }

    public void Dispose() => _trayIcon.Dispose();
}
