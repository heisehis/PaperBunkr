using System;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Paperbunkr.App.Services;

public sealed class StandbyTrayIcon : IDisposable
{
    private readonly TrayIcon _trayIcon;

    public StandbyTrayIcon()
    {
        _trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Paperbunkr.App/Assets/paperbunkr.ico"))),
            ToolTipText = "Paperbunkr is ready to open comics",
            IsVisible = false,
        };
        _trayIcon.Clicked += (_, _) => OpenRequested?.Invoke();

        var open = new NativeMenuItem("Open Paperbunkr");
        open.Click += (_, _) => OpenRequested?.Invoke();
        var quit = new NativeMenuItem("Quit");
        quit.Click += (_, _) => QuitRequested?.Invoke();
        _trayIcon.Menu = new NativeMenu { Items = { open, new NativeMenuItemSeparator(), quit } };
    }

    public event Action? OpenRequested;

    public event Action? QuitRequested;

    public bool IsVisible
    {
        get => _trayIcon.IsVisible;
        set => _trayIcon.IsVisible = value;
    }

    public void Dispose()
    {
        _trayIcon.IsVisible = false;
        _trayIcon.Dispose();
    }
}
