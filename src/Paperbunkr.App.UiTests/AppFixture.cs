using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using Application = FlaUI.Core.Application;

namespace Paperbunkr.App.UiTests;

public sealed class AppFixture : IDisposable
{
    private readonly string _dbPath;
    private readonly string _dataDir;
    private Application? _app;
    private UIA3Automation? _automation;

    public Window Window { get; private set; } = null!;

    public string DbPath => _dbPath;

    public AppFixture()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_uitest_{Guid.NewGuid():N}.db");
        _dataDir = Path.Combine(Path.GetTempPath(), $"paperbunkr_uitest_data_{Guid.NewGuid():N}");
        Launch();
    }

    private void Launch()
    {
        string exePath = FindAppExePath();
        var psi = new ProcessStartInfo(exePath) { UseShellExecute = false };
        psi.EnvironmentVariables["PAPERBUNKR_DB_PATH"] = _dbPath;
        psi.EnvironmentVariables["PAPERBUNKR_DATA_DIR"] = _dataDir;

        _app = Application.Launch(psi);
        _automation = new UIA3Automation();
        Window = _app.GetMainWindow(_automation, TimeSpan.FromSeconds(120))
            ?? throw new InvalidOperationException("Paperbunkr main window did not appear within 120s.");

        DismissMigrationOverlayIfPresent();
    }

    private void DismissMigrationOverlayIfPresent()
    {
        var closeButton = Window.FindFirstDescendant(cf => cf.ByAutomationId("MigrationOverlayCloseButton"));
        closeButton?.AsButton().Invoke();
    }

    public void Restart()
    {
        CloseCurrentProcess();
        Launch();
    }

    private void CloseCurrentProcess()
    {
        if (_app is null)
        {
            return;
        }

        _automation?.Dispose();
        _automation = null;

        try
        {
            _app.Close();
        }
        catch
        {
        }

        for (int i = 0; i < 50 && !_app.HasExited; i++)
        {
            Thread.Sleep(100);
        }

        if (!_app.HasExited)
        {
            _app.Kill();
        }

        _app.Dispose();
        _app = null;
    }

    private static string FindAppExePath()
    {
        var netDir = new DirectoryInfo(AppContext.BaseDirectory);
        string config = netDir.Parent?.Name
            ?? throw new InvalidOperationException($"Could not determine build configuration from '{netDir.FullName}'.");
        string? srcDir = netDir.Parent?.Parent?.Parent?.Parent?.FullName;
        if (srcDir is null)
        {
            throw new InvalidOperationException($"Could not locate the src/ directory from '{netDir.FullName}'.");
        }

        string appBinDir = Path.Combine(srcDir, "Paperbunkr.App", "bin", config);
        if (!Directory.Exists(appBinDir))
        {
            throw new FileNotFoundException(
                $"Paperbunkr.App build output not found at '{appBinDir}' - build the solution first.", appBinDir);
        }

        string? exePath = Directory
            .EnumerateFiles(appBinDir, "Paperbunkr.App.exe", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (exePath is null)
        {
            throw new FileNotFoundException(
                $"Paperbunkr.App.exe not found under '{appBinDir}' - build the solution first.", appBinDir);
        }

        return exePath;
    }

    public void Dispose()
    {
        CloseCurrentProcess();

        try
        {
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch (IOException)
        {
        }

        try
        {
            if (Directory.Exists(_dataDir))
            {
                Directory.Delete(_dataDir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
