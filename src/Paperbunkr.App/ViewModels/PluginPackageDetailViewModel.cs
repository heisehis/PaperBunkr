using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using cYo.Projects.ComicRack.Engine;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public sealed partial class PluginPackageDetailViewModel : ViewModelBase
{
    private readonly PackageManager.Package _package;
    private readonly PluginHostService _host;
    private readonly IFilePickerService _filePicker;
    private readonly Action _onRefreshRequested;
    private readonly Action<string> _openFolder;

    public PluginPackageDetailViewModel(
        PackageManager.Package package,
        IReadOnlyList<Command> commands,
        PluginHostService host,
        IFilePickerService filePicker,
        string? loadError,
        bool hasConfigure,
        Action onRemoved,
        Action onRefreshRequested,
        string? requiresApi = null,
        Action<string>? openFolder = null)
    {
        _openFolder = openFolder ?? (path => cYo.Common.Win32.FileExplorer.OpenFolder(path));
        _package = package;
        _host = host;
        _filePicker = filePicker;
        _onRefreshRequested = onRefreshRequested;
        DeleteConfirm = new TwoStepConfirm(onRemoved, idleLabel: "Remove", armedLabel: "Confirm remove?");

        Commands = new ObservableCollection<PluginCommandRowViewModel>(
            commands.Select(c => new PluginCommandRowViewModel(c, host)));

        EnabledState = commands.Count == 0
            ? true
            : commands.All(c => c.Enabled)
                ? true
                : commands.All(c => !c.Enabled)
                    ? false
                    : null;

        LoadError = loadError;
        HasConfigure = hasConfigure;
        LogPane = host.DeveloperMode ? new PluginLogPaneViewModel(package.Key, host.LogFiles, filePicker) : null;
        NetworkText = PluginNetworkHosts.Describe(host.Engine.NetworkHosts.GetValueOrDefault(package.Key));
        RequiresApiText = string.IsNullOrWhiteSpace(requiresApi) ? null : $"Requires API {requiresApi.Trim()}";
    }

    public string? RequiresApiText { get; }

    public bool HasRequiresApi => RequiresApiText is not null;

    public string NetworkText { get; }

    public PluginLogPaneViewModel? LogPane { get; }

    public bool HasLogPane => LogPane is not null;

    public bool ShowNativeReloadNote => LogPane is not null && IsNativeTier;

    public string PackageKey => _package.Key;

    public string Name => _package.Name;

    public string? Version => string.IsNullOrEmpty(_package.Version) ? null : _package.Version;

    public string? Author => string.IsNullOrEmpty(_package.Author) ? null : _package.Author;

    public bool IsNativeTier => _package.IsNativeTier;

    public bool IsPending => _package.PackageType is PackageManager.PackageType.PendingInstall or PackageManager.PackageType.PendingRemove;

    public string? LoadError { get; }

    public bool HasLoadError => LoadError is not null;

    public bool HasConfigure { get; }

    [RelayCommand]
    private async Task Configure() => await _host.OpenPluginSettingsAsync(_package.Key);

    [RelayCommand]
    private void OpenLogFolder()
    {
        try
        {
            string folder = _host.LogFiles.Directory;
            System.IO.Directory.CreateDirectory(folder);
            _openFolder(folder);
        }
        catch (System.Exception)
        {
        }
    }

    public bool ShowReload => !IsNativeTier;

    [RelayCommand]
    private void Reload()
    {
        _host.RediscoverPlugins();

        Avalonia.Threading.Dispatcher.UIThread.Post(_onRefreshRequested);
    }

    [RelayCommand]
    private async Task CopyError()
    {
        if (LoadError is not null)
        {
            await _filePicker.SetClipboardTextAsync(LoadError);
        }
    }

    public bool? EnabledState { get; }

    [RelayCommand]
    private void MasterEnabledClick()
    {
        bool next = EnabledState != true;
        _host.SetPackageEnabled(_package.Key, next);

        Avalonia.Threading.Dispatcher.UIThread.Post(_onRefreshRequested);
    }

    public TwoStepConfirm DeleteConfirm { get; }

    public ObservableCollection<PluginCommandRowViewModel> Commands { get; }
}
