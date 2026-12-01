using System;
using cYo.Projects.ComicRack.Engine;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public sealed partial class PluginPackageRowViewModel : ViewModelBase
{
    private readonly PackageManager.Package _package;
    private readonly Action<PluginPackageRowViewModel> _onSelect;

    public PluginPackageRowViewModel(PackageManager.Package package, bool isBroken, Action<PluginPackageRowViewModel> onSelect, bool isUpdatePending = false)
    {
        _package = package;
        IsBroken = isBroken;
        _onSelect = onSelect;
        IsUpdatePending = isUpdatePending;
    }

    public PackageManager.Package Package => _package;

    public string Name => _package.Name;

    public string? Version => string.IsNullOrEmpty(_package.Version) ? null : _package.Version;

    public bool IsUpdatePending { get; }

    public bool IsNativeTier => _package.IsNativeTier;

    public bool IsPending => _package.PackageType is PackageManager.PackageType.PendingInstall or PackageManager.PackageType.PendingRemove;

    public bool IsBroken { get; }

    [RelayCommand]
    private void Select() => _onSelect(this);
}
