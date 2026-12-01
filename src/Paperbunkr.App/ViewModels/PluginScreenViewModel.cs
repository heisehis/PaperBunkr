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
using Paperbunkr.Plugins.Abstractions.Ui;

namespace Paperbunkr.App.ViewModels;

public partial class PluginScreenViewModel : ViewModelBase
{
    private readonly IFilePickerService _filePicker;
    private readonly PluginPackageService _packageService;
    private readonly IDialogService _dialogs;
    private PluginHostService? _host;

    public PluginScreenViewModel(IFilePickerService filePicker, IDialogService dialogs)
        : this(filePicker, dialogs, new PluginPackageService())
    {
    }

    internal PluginScreenViewModel(IFilePickerService filePicker, IDialogService dialogs, PluginPackageService packageService)
    {
        _filePicker = filePicker;
        _dialogs = dialogs;
        _packageService = packageService;
    }

    public ObservableCollection<PluginPackageRowViewModel> Packages { get; } = new();

    public ObservableCollection<PluginPackageRowViewModel> FilteredPackages { get; } = new();

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private PluginPackageDetailViewModel? _selectedPackageDetail;

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    public void AttachHost(PluginHostService host)
    {
        _host = host;
        _developerMode = host.DeveloperMode;
        OnPropertyChanged(nameof(DeveloperMode));
        host.PluginsReloaded += _ => Refresh();
        Refresh();
    }

    private bool _developerMode;

    public bool DeveloperMode
    {
        get => _developerMode;
        set
        {
            if (!SetProperty(ref _developerMode, value))
            {
                return;
            }

            PluginDeveloperSettings.SaveDeveloperMode(value);
            if (_host is not null)
            {
                _host.DeveloperMode = value;
            }

            Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
        }
    }

    [RelayCommand]
    private async Task NewPlugin()
    {
        if (_host is null)
        {
            return;
        }

        string? key = await _host.OpenNewPluginDialogAsync();
        if (key is null)
        {
            return;
        }

        Refresh();
        if (Packages.FirstOrDefault(p => p.Package.Key == key) is { } row)
        {
            SelectPackage(row);
        }
    }

    partial void OnSelectedPackageDetailChanged(PluginPackageDetailViewModel? oldValue, PluginPackageDetailViewModel? newValue)
    {
        oldValue?.LogPane?.Stop();
        newValue?.LogPane?.Start();
    }

    public void Refresh()
    {
        string? selectedKey = SelectedPackageDetail?.PackageKey;

        Packages.Clear();
        SelectedPackageDetail = null;

        foreach (var group in _packageService.GetPackages().GroupBy(p => p.Key))
        {
            var candidates = group.ToList();
            PackageManager.Package package = candidates.FirstOrDefault(p => p.PackageType == PackageManager.PackageType.PendingInstall) ?? candidates[0];
            bool isUpdate = candidates.Count > 1;
            bool isBroken = IsPackageBroken(package);
            var row = new PluginPackageRowViewModel(package, isBroken, SelectPackage, isUpdate);
            Packages.Add(row);
        }

        ApplyFilter();

        if (selectedKey is not null)
        {
            var toReselect = Packages.FirstOrDefault(p => p.Package.Key == selectedKey);
            if (toReselect is not null)
            {
                SelectPackage(toReselect);
            }
        }
    }

    private void ApplyFilter()
    {
        FilteredPackages.Clear();
        var matches = string.IsNullOrWhiteSpace(FilterText)
            ? Packages
            : Packages.Where(p => p.Name.Contains(FilterText, System.StringComparison.OrdinalIgnoreCase));

        foreach (var package in matches)
        {
            FilteredPackages.Add(package);
        }
    }

    private void SelectPackage(PluginPackageRowViewModel row)
    {
        if (_host is null)
        {
            return;
        }

        var scopedCommands = _host.Engine.AllCommands.Where(c => c.PluginKey == row.Package.Key).ToList();
        var loadResult = _host.Engine.NativeLoadResults.GetValueOrDefault(row.Package.Key);
        var apiInfo = _host.Engine.PackageApiInfo.GetValueOrDefault(row.Package.Key);
        SelectedPackageDetail = new PluginPackageDetailViewModel(
            row.Package,
            scopedCommands,
            _host,
            _filePicker,
            loadError: loadResult?.LoadError ?? apiInfo?.BlockedReason,
            hasConfigure: loadResult?.Module is INativePluginSettingsUi || _host.Engine.SettingsSchemas.ContainsKey(row.Package.Key),
            onRemoved: () => RemovePackage(row.Package),
            onRefreshRequested: Refresh,
            requiresApi: apiInfo?.RequiresApi);
    }

    private bool IsPackageBroken(PackageManager.Package package)
    {
        if (_host is null)
        {
            return false;
        }

        if (package.IsNativeTier)
        {
            var loadResult = _host.Engine.NativeLoadResults.GetValueOrDefault(package.Key);
            if (loadResult?.LoadError is not null)
            {
                return true;
            }
        }

        if (_host.Engine.PackageApiInfo.GetValueOrDefault(package.Key)?.BlockedReason is not null)
        {
            return true;
        }

        var ownCommands = _host.Engine.AllCommands.Where(c => c.PluginKey == package.Key).ToList();
        return ownCommands.Count > 0 && ownCommands.All(c => c.IsBroken);
    }

    [RelayCommand]
    private async Task InstallPackage()
    {
        string? file = await _filePicker.PickPluginPackageFileAsync("Install Plugin Package");
        if (file is null)
        {
            return;
        }

        PackageManager.Package? incoming = TryPeekPackage(file);
        PackageManager.Package? installed = incoming is not null ? _packageService.GetInstalledPackageByKey(incoming.Key) : null;

        string about = DescribePackage(incoming, file);

        if (installed is not null)
        {
            string prompt = DescribeVersionChange(installed.Version, incoming!.Version) switch
            {
                VersionChange.Newer => $"Update \"{installed.Name}\" from v{installed.Version} to v{incoming.Version}?",
                VersionChange.Older => $"This build (v{incoming.Version}) is older than the installed v{installed.Version} of \"{installed.Name}\". Install it anyway?",
                VersionChange.Same => $"Reinstall \"{installed.Name}\" v{installed.Version}?",
                _ => $"\"{installed.Name}\" is already installed. Replace it with this build?",
            };
            bool proceed = await _dialogs.ConfirmAsync($"{prompt}\n\n{about}", confirmLabel: "Install", cancelLabel: "Cancel");
            if (!proceed)
            {
                return;
            }
        }
        else if (_packageService.PackageFileExists(file))
        {
            bool overwrite = await _dialogs.ConfirmAsync(
                $"A plugin package with this name is already installed. Overwrite it?\n\n{about}",
                confirmLabel: "Overwrite", cancelLabel: "Cancel");
            if (!overwrite)
            {
                return;
            }
        }
        else
        {
            string name = incoming?.Name ?? System.IO.Path.GetFileNameWithoutExtension(file);
            string version = string.IsNullOrEmpty(incoming?.Version) ? string.Empty : $" v{incoming!.Version}";
            bool proceed = await _dialogs.ConfirmAsync($"Install \"{name}\"{version}?\n\n{about}", title: "Install plugin",
                confirmLabel: "Install", cancelLabel: "Cancel");
            if (!proceed)
            {
                return;
            }
        }

        if (!_packageService.Install(file))
        {
            _host?.ShowToast("Plugin package", "That file isn't a readable plugin package (.pbplugin/.zip).");
            return;
        }

        _host?.RediscoverPlugins();
        Refresh();

        var justInstalled = Packages.FirstOrDefault(p => p.Package.PackageType == PackageManager.PackageType.PendingInstall);
        if (justInstalled is not null)
        {
            string verb = justInstalled.IsUpdatePending ? "updating" : "setting it up";
            _host?.ShowToast("Plugin package", $"Installed - restart Paperbunkr to finish {verb} (full read/write access to your library database).");
            _host?.RaisePendingRestartAlert(
                justInstalled.IsUpdatePending ? "Plugin update pending" : "Plugin install pending",
                justInstalled.IsUpdatePending
                    ? $"\"{justInstalled.Package.Name}\" v{justInstalled.Package.Version} is ready - restart to finish updating."
                    : $"\"{justInstalled.Package.Name}\" needs a restart to finish installing.",
                dedupeKey: "plugin-restart-pending");
        }
        else
        {
            _host?.ShowToast("Plugin package", "Installed - no restart needed.");
        }
    }

    private static PackageManager.Package? TryPeekPackage(string file)
    {
        try
        {
            return PackageManager.Package.CreateFromFile(file);
        }
        catch
        {
            return null;
        }
    }

    internal static string DescribePackage(PackageManager.Package? package, string file)
    {
        string tier = package?.IsNativeTier == true
            ? "Native plugin - full read/write access to your library database; takes effect after a restart."
            : "Script plugin.";
        return $"{tier}\n{PluginNetworkHosts.Describe(ReadDeclaredHosts(file))}.";
    }

    internal static IReadOnlyList<string> ReadDeclaredHosts(string packageFile)
    {
        string temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"pb-peek-{System.Guid.NewGuid():N}.xml");
        try
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(packageFile);
            var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.Name, "plugin.xml", System.StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return System.Array.Empty<string>();
            }

            System.IO.Compression.ZipFileExtensions.ExtractToFile(entry, temp);
            return XmlPluginInitializer.ReadManifest(temp) is { } manifest
                ? PluginNetworkHosts.Parse(manifest, out _) ?? (IReadOnlyList<string>)System.Array.Empty<string>()
                : System.Array.Empty<string>();
        }
        catch (System.Exception)
        {
            return System.Array.Empty<string>();
        }
        finally
        {
            try
            {
                System.IO.File.Delete(temp);
            }
            catch (System.Exception)
            {
            }
        }
    }

    private enum VersionChange { Unknown, Newer, Same, Older }

    private static VersionChange DescribeVersionChange(string? installedVersion, string? incomingVersion)
    {
        if (!System.Version.TryParse(installedVersion, out var installed) || !System.Version.TryParse(incomingVersion, out var incoming))
        {
            return VersionChange.Unknown;
        }

        return incoming.CompareTo(installed) switch
        {
            > 0 => VersionChange.Newer,
            0 => VersionChange.Same,
            _ => VersionChange.Older,
        };
    }

    private void RemovePackage(PackageManager.Package package)
    {
        _packageService.Uninstall(package);
        _host?.RediscoverPlugins();

        Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);

        if (package.IsNativeTier)
        {
            _host?.RaisePendingRestartAlert(
                "Plugin change pending",
                $"\"{package.Name}\" needs a restart to finish removing.",
                dedupeKey: "plugin-restart-pending");
        }
    }
}
