using System.IO.Compression;
using cYo.Projects.ComicRack.Engine;
using Paperbunkr.App.Plugins;

namespace Paperbunkr.App.Tests;

public sealed class PluginPackageServiceNativeTierTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _rootDirectory;
    private readonly string _stagingDirectory;

    public PluginPackageServiceNativeTierTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), $"paperbunkr_native_tier_test_{Guid.NewGuid():N}");
        _rootDirectory = Path.Combine(_testRoot, "plugins");
        _stagingDirectory = Path.Combine(_testRoot, "plugin-staging");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testRoot))
            {
                Directory.Delete(_testRoot, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    private string BuildZip(string tierAttribute, IReadOnlyDictionary<string, string> entries, string? version = null)
    {
        string zipPath = Path.Combine(_testRoot, $"{Guid.NewGuid():N}.zip");
        Directory.CreateDirectory(_testRoot);

        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        string versionAttribute = version is null ? string.Empty : $" version=\"{version}\"";
        string manifest =
            $"""
             <Plugin key="fixture" name="Fixture"{tierAttribute}{versionAttribute}>
             </Plugin>
             """;
        WriteEntry(archive, "plugin.xml", manifest);

        foreach (var (path, content) in entries)
        {
            WriteEntry(archive, path, content);
        }

        return zipPath;
    }

    private static void WriteEntry(ZipArchive archive, string entryPath, string content)
    {
        var entry = archive.CreateEntry(entryPath);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    [Fact]
    public void Script_tier_package_stays_flattened_through_install_and_commit()
    {
        string zipPath = BuildZip(
            tierAttribute: string.Empty,
            entries: new Dictionary<string, string>
            {
                ["startup.csx"] = "return \"ok\";",
                ["runtimes/win-x64/native/fake.dll"] = "not a real dll",
            });

        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);
        bool installed = service.Install(zipPath);

        Assert.True(installed);
        var package = Assert.Single(service.GetPackages());
        string installedDir = Path.Combine(_rootDirectory, package.Name);

        Assert.True(File.Exists(Path.Combine(installedDir, "fake.dll")));
        Assert.False(Directory.Exists(Path.Combine(installedDir, "runtimes")));
    }

    [Fact]
    public void Native_tier_package_preserves_subfolder_structure_through_install_and_commit()
    {
        string zipPath = BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string>
            {
                ["MyPlugin.dll"] = "not a real dll",
                ["runtimes/win-x64/native/e_sqlite3.dll"] = "not a real native dll",
            });

        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);
        bool installed = service.Install(zipPath);
        Assert.True(installed);

        service.ApplyPendingChanges();

        var package = Assert.Single(service.GetPackages());
        Assert.True(package.Installed);
        string installedDir = Path.Combine(_rootDirectory, package.Name);

        string nativeDllPath = Path.Combine(installedDir, "runtimes", "win-x64", "native", "e_sqlite3.dll");
        Assert.True(File.Exists(nativeDllPath), $"Expected preserved nested path at {nativeDllPath}");
        Assert.True(File.Exists(Path.Combine(installedDir, "MyPlugin.dll")));
    }

    [Fact]
    public void Script_tier_install_commits_immediately_no_restart_needed()
    {
        string zipPath = BuildZip(tierAttribute: string.Empty, entries: new Dictionary<string, string> { ["startup.csx"] = "return 1;" });
        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);

        service.Install(zipPath);

        var package = Assert.Single(service.GetPackages());
        Assert.True(package.Installed);
        Assert.Equal(PackageManager.PackageType.Installed, package.PackageType);
    }

    [Fact]
    public void Native_tier_install_stays_pending_until_ApplyPendingChanges_is_called()
    {
        string zipPath = BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string> { ["MyPlugin.dll"] = "not a real dll" });
        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);

        service.Install(zipPath);

        var pending = Assert.Single(service.GetPackages());
        Assert.Equal(PackageManager.PackageType.PendingInstall, pending.PackageType);
        Assert.True(pending.Installed);

        service.ApplyPendingChanges();

        var applied = Assert.Single(service.GetPackages());
        Assert.Equal(PackageManager.PackageType.Installed, applied.PackageType);
        string installedDllPath = Path.Combine(_rootDirectory, applied.Name, "MyPlugin.dll");
        Assert.True(File.Exists(installedDllPath));
    }

    [Fact]
    public void Native_tier_uninstall_of_an_installed_package_stays_pending_until_ApplyPendingChanges()
    {
        string zipPath = BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string> { ["MyPlugin.dll"] = "not a real dll" });
        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);
        service.Install(zipPath);
        service.ApplyPendingChanges();
        var installed = Assert.Single(service.GetPackages());

        service.Uninstall(installed);

        var stillPresent = Assert.Single(service.GetPackages());
        Assert.Equal(PackageManager.PackageType.PendingRemove, stillPresent.PackageType);
        Assert.True(Directory.Exists(Path.Combine(_rootDirectory, installed.Name)));

        service.ApplyPendingChanges();

        Assert.Empty(service.GetPackages());
    }

    [Fact]
    public void Package_Version_reads_plugin_xmls_own_version_attribute()
    {
        string zipPath = BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string> { ["MyPlugin.dll"] = "not a real dll" },
            version: "1.2.3");
        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);
        service.Install(zipPath);
        service.ApplyPendingChanges();

        var installed = Assert.Single(service.GetPackages());
        Assert.Equal("1.2.3", installed.Version);
    }

    [Fact]
    public void Installing_a_newer_same_name_native_package_updates_cleanly_with_no_manual_remove_call()
    {
        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);
        service.Install(BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string> { ["MyPlugin.dll"] = "v1" },
            version: "1.0.0"));
        service.ApplyPendingChanges();
        var original = Assert.Single(service.GetPackages());
        Assert.Equal(PackageManager.PackageType.Installed, original.PackageType);

        service.Install(BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string> { ["MyPlugin.dll"] = "v2" },
            version: "1.1.0"));

        var afterInstall = service.GetPackages();
        Assert.Equal(2, afterInstall.Count);
        Assert.Contains(afterInstall, p => p.PackageType == PackageManager.PackageType.Installed && p.Version == "1.0.0");
        Assert.Contains(afterInstall, p => p.PackageType == PackageManager.PackageType.PendingInstall && p.Version == "1.1.0");

        service.ApplyPendingChanges();

        var afterCommit = Assert.Single(service.GetPackages());
        Assert.Equal(PackageManager.PackageType.Installed, afterCommit.PackageType);
        Assert.Equal("1.1.0", afterCommit.Version);
        string dllPath = Path.Combine(_rootDirectory, afterCommit.Name, "MyPlugin.dll");
        Assert.Equal("v2", File.ReadAllText(dllPath));
    }

    [Fact]
    public void Installing_a_newer_version_under_a_different_display_name_auto_stages_the_old_one_for_removal()
    {
        var service = new PluginPackageService(_rootDirectory, _stagingDirectory);
        service.Install(BuildZip(
            tierAttribute: " tier=\"Native\" assembly=\"MyPlugin.dll\"",
            entries: new Dictionary<string, string> { ["MyPlugin.dll"] = "v1" },
            version: "1.0.0"));
        service.ApplyPendingChanges();

        string renamedZip = Path.Combine(_testRoot, $"{Guid.NewGuid():N}.zip");
        using (var archive = ZipFile.Open(renamedZip, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "plugin.xml", """<Plugin key="fixture" name="Fixture Renamed" tier="Native" assembly="MyPlugin.dll" version="2.0.0"></Plugin>""");
            WriteEntry(archive, "MyPlugin.dll", "v2");
        }

        service.Install(renamedZip);

        var afterInstall = service.GetPackages();
        Assert.Equal(2, afterInstall.Count);
        Assert.Contains(afterInstall, p => p.PackageType == PackageManager.PackageType.PendingRemove && p.Name == "Fixture");
        Assert.Contains(afterInstall, p => p.PackageType == PackageManager.PackageType.PendingInstall && p.Name == "Fixture Renamed");

        service.ApplyPendingChanges();

        var afterCommit = Assert.Single(service.GetPackages());
        Assert.Equal("Fixture Renamed", afterCommit.Name);
        Assert.Equal("2.0.0", afterCommit.Version);
    }
}
