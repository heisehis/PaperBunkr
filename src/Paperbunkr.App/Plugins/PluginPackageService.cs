using System.Collections.Generic;
using System.Linq;
using cYo.Projects.ComicRack.Engine;

namespace Paperbunkr.App.Plugins;

public sealed class PluginPackageService
{
    private readonly string _rootDirectory;
    private readonly string _stagingDirectory;
    private PackageManager? _manager;

    public PluginPackageService() : this(PluginPaths.RootDirectory, PluginPaths.StagingDirectory)
    {
    }

    public PluginPackageService(string rootDirectory, string stagingDirectory)
    {
        _rootDirectory = rootDirectory;
        _stagingDirectory = stagingDirectory;
    }

    private PackageManager Manager => _manager ??= new PackageManager(_rootDirectory, _stagingDirectory, commit: true);

    public IReadOnlyList<PackageManager.Package> GetPackages() =>
        Manager.GetPackages().OrderBy(p => p.Name).ToList();

    public bool PackageFileExists(string zipFile) => Manager.PackageFileExists(zipFile);

    public PackageManager.Package? GetInstalledPackageByKey(string key) => Manager.GetInstalledPackageByKey(key);

    public bool Install(string zipFile)
    {
        if (!Manager.Install(zipFile))
        {
            return false;
        }

        if (IsPendingNativeTier(zipFile))
        {
            return true;
        }

        Manager.Commit();
        return true;
    }

    public void Uninstall(PackageManager.Package package)
    {
        Manager.Uninstall(package);
        if (!package.IsNativeTier)
        {
            Manager.Commit();
        }
    }

    public void ApplyPendingChanges() => Manager.Commit();

    private bool IsPendingNativeTier(string zipFile)
    {
        string? name = PackageManager.Package.GetName(zipFile);
        return Manager.GetPackages().Any(p =>
            p.Name == name && p.PackageType == PackageManager.PackageType.PendingInstall && p.IsNativeTier);
    }
}
