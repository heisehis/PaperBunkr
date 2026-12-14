using System;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Paperbunkr.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly TrayIcon _trayIcon;

    private readonly NativeMenuItem _statusItem;

    public event Action? RestoreRequested;
    public event Action? ScanRequested;
    public event Action? ContinueRequested;
    public event Action? ExitRequested;

    public static string ComposeStatus(bool hasActiveJobs, string? jobTitle, string percentText, int alertCount)
    {
        string status = hasActiveJobs
            ? string.IsNullOrWhiteSpace(percentText) ? (jobTitle ?? "Working") : $"{jobTitle ?? "Working"} · {percentText}"
            : "Idle";
        if (alertCount > 0)
        {
            status += alertCount == 1 ? " · 1 alert" : $" · {alertCount} alerts";
        }

        return status;
    }

    public TrayIconService()
    {
        _trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Paperbunkr.App/Assets/paperbunkr.ico"))),
            ToolTipText = "Paperbunkr",
            IsVisible = false,
        };
        _trayIcon.Clicked += (_, _) => RestoreRequested?.Invoke();

        _statusItem = new NativeMenuItem("Idle") { IsEnabled = false };

        var restoreItem = new NativeMenuItem("Open Paperbunkr");
        restoreItem.Click += (_, _) => RestoreRequested?.Invoke();

        var continueItem = new NativeMenuItem("Continue reading");
        continueItem.Click += (_, _) => ContinueRequested?.Invoke();

        var scanItem = new NativeMenuItem("Scan library now");
        scanItem.Click += (_, _) => ScanRequested?.Invoke();

        var exitItem = new NativeMenuItem("Exit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _trayIcon.Menu = new NativeMenu { Items = { _statusItem, new NativeMenuItemSeparator(), restoreItem, continueItem, scanItem, new NativeMenuItemSeparator(), exitItem } };
    }

    public void UpdateStatus(string status)
    {
        _statusItem.Header = status;
        string tip = $"Paperbunkr — {status}";
        _trayIcon.ToolTipText = tip.Length > 120 ? tip[..120] : tip;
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
