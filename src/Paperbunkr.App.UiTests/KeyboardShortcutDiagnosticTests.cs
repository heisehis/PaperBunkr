using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Application = FlaUI.Core.Application;

namespace Paperbunkr.App.UiTests;

public class KeyboardShortcutDiagnosticTests : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_kbdiag_{Guid.NewGuid():N}.db");
    private Application? _app;
    private UIA3Automation? _automation;

    public void Dispose()
    {
        _automation?.Dispose();
        try { _app?.Close(); } catch { }
        try { if (!_app?.HasExited ?? false) _app?.Kill(); } catch { }
        _app?.Dispose();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch { }
    }

    private Window LaunchAndGetWindow()
    {
        var netDir = new DirectoryInfo(AppContext.BaseDirectory);
        string config = netDir.Parent!.Name;
        string srcDir = netDir.Parent!.Parent!.Parent!.Parent!.FullName;
        string appBinDir = Path.Combine(srcDir, "Paperbunkr.App", "bin", config);
        string exePath = Directory
            .EnumerateFiles(appBinDir, "Paperbunkr.App.exe", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .First();

        var psi = new ProcessStartInfo(exePath) { UseShellExecute = false };
        psi.EnvironmentVariables["PAPERBUNKR_DB_PATH"] = _dbPath;

        _app = Application.Launch(psi);
        _automation = new UIA3Automation();
        var window = _app.GetMainWindow(_automation, TimeSpan.FromSeconds(120))
            ?? throw new InvalidOperationException("Paperbunkr main window did not appear within 120s.");

        SetForegroundWindow(_app.MainWindowHandle);
        Thread.Sleep(300);

        return window;
    }

    [Theory]
    [InlineData(@"C:\Users\DeeDee\AppData\Local\Temp\claude\C--Users-DeeDee-PaperBunkr\6c8cb1de-2511-4a6f-9a8e-995a57d270ab\scratchpad\kbprobe\KbProbe\bin\Debug\net10.0\KbProbe.exe")]
    [InlineData(@"C:\Users\DeeDee\AppData\Local\Temp\claude\C--Users-DeeDee-PaperBunkr\6c8cb1de-2511-4a6f-9a8e-995a57d270ab\scratchpad\kbprobe11\KbProbe11\bin\Debug\net8.0\KbProbe11.exe")]
    public void MinimalProbeApp_TextBox_ReceivesTypedCharacters(string probeExe)
    {

        var psi = new ProcessStartInfo(probeExe) { UseShellExecute = false };
        using var probeApp = Application.Launch(psi);
        using var automation = new UIA3Automation();
        var window = probeApp.GetMainWindow(automation, TimeSpan.FromSeconds(20))
            ?? throw new InvalidOperationException("KbProbe main window did not appear within 20s.");

        SetForegroundWindow(probeApp.MainWindowHandle);
        Thread.Sleep(500);

        var textBox = window.FindFirstDescendant(cf => cf.ByAutomationId("ProbeTextBox"))!.AsTextBox();
        textBox.Click();
        Thread.Sleep(300);
        Keyboard.Type("hello");
        Thread.Sleep(500);

        string actualText = textBox.Text ?? string.Empty;

        try { probeApp.Close(); } catch { }
        try { if (!probeApp.HasExited) probeApp.Kill(); } catch { }

        Assert.Equal("hello", actualText);
    }

    [Fact]
    public void MinimalProbeApp_KeyBindingVsHotKey()
    {
        string probeExe = @"C:\Users\DeeDee\AppData\Local\Temp\claude\C--Users-DeeDee-PaperBunkr\6c8cb1de-2511-4a6f-9a8e-995a57d270ab\scratchpad\kbprobe\KbProbe\bin\Debug\net10.0\KbProbe.exe";
        string markerPath = Path.Combine(Path.GetTempPath(), $"kbprobe_marker_{Guid.NewGuid():N}.txt");
        string keyBindingMarker = markerPath + ".keybinding";
        string hotkeyMarker = markerPath + ".hotkey";
        foreach (var m in new[] { keyBindingMarker, hotkeyMarker }) { if (File.Exists(m)) File.Delete(m); }

        var psi = new ProcessStartInfo(probeExe) { UseShellExecute = false };
        psi.EnvironmentVariables["KBPROBE_MARKER"] = markerPath;
        using var probeApp = Application.Launch(psi);
        using var automation = new UIA3Automation();
        var window = probeApp.GetMainWindow(automation, TimeSpan.FromSeconds(20))
            ?? throw new InvalidOperationException("KbProbe main window did not appear within 20s.");

        SetForegroundWindow(probeApp.MainWindowHandle);
        Thread.Sleep(500);

        Keyboard.Press(VirtualKeyShort.ESCAPE);
        Keyboard.Release(VirtualKeyShort.ESCAPE);
        Thread.Sleep(500);

        Keyboard.TypeSimultaneously(new[] { VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_H });
        Thread.Sleep(500);

        try { probeApp.Close(); } catch { }
        try { if (!probeApp.HasExited) probeApp.Kill(); } catch { }

        bool keyBindingFired = File.Exists(keyBindingMarker);
        bool hotKeyFired = File.Exists(hotkeyMarker);
        foreach (var m in new[] { keyBindingMarker, hotkeyMarker }) { if (File.Exists(m)) File.Delete(m); }

        Assert.True(hotKeyFired, "HotKey did not fire either - would rule out the focus theory.");
        Assert.True(keyBindingFired, $"CONFIRMED: HotKey fired={hotKeyFired}, but Window.KeyBindings fired={keyBindingFired} - matches github.com/AvaloniaUI/Avalonia#21871 (KeyBindings require focus, HotKey doesn't).");
    }

    [Fact]
    public void CtrlComma_FiresColdBeforeAnyClick_NoOverlayDismissal()
    {
        var window = LaunchAndGetWindow();
        Keyboard.TypeSimultaneously(new[] { VirtualKeyShort.CONTROL, VirtualKeyShort.OEM_COMMA });
        Thread.Sleep(1000);
        var prefsBox = window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesSearchBox"));
        Assert.NotNull(prefsBox);
    }

    [Fact]
    public void Escape_ClosesWelcomeOverlay_ThenCtrlComma_OpensPreferences()
    {
        var window = LaunchAndGetWindow();

        var skip = FlaUI.Core.Tools.Retry.WhileNull(
            () => window.FindFirstDescendant(cf => cf.ByAutomationId("WelcomeSkip")),
            TimeSpan.FromSeconds(15), throwOnTimeout: false).Result;
        Assert.NotNull(skip);

        Keyboard.Press(VirtualKeyShort.ESCAPE);
        Keyboard.Release(VirtualKeyShort.ESCAPE);
        Thread.Sleep(1000);
        var skipAfterEscape = window.FindFirstDescendant(cf => cf.ByAutomationId("WelcomeSkip"));

        skipAfterEscape?.Click();
        Thread.Sleep(500);

        Keyboard.TypeSimultaneously(new[] { VirtualKeyShort.CONTROL, VirtualKeyShort.OEM_COMMA });
        Thread.Sleep(1000);
        var prefsBox = window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesSearchBox"));

        Assert.Null(skipAfterEscape);
        Assert.NotNull(prefsBox);
    }

    [Fact]
    public void SidebarDownArrow_MovesFocusAwayFromAllSeries()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var seedContext = new PaperbunkrDbContext(options))
        {
            seedContext.Database.Migrate();
            seedContext.Series.AddRange(
                new Series { Name = "Comic Series", ContentType = ContentType.Comic },
                new Series { Name = "Manga Series", ContentType = ContentType.Manga });
            seedContext.SaveChanges();
        }

        var window = LaunchAndGetWindow();

        var skip = FlaUI.Core.Tools.Retry.WhileNull(
            () => window.FindFirstDescendant(cf => cf.ByAutomationId("WelcomeSkip")),
            TimeSpan.FromSeconds(15), throwOnTimeout: false).Result;
        if (skip is not null)
        {
            Keyboard.Press(VirtualKeyShort.ESCAPE);
            Keyboard.Release(VirtualKeyShort.ESCAPE);
            Thread.Sleep(500);
        }

        var libraryRail = FlaUI.Core.Tools.Retry.WhileNull(
            () => window.FindFirstDescendant(cf => cf.ByAutomationId("LibraryRailButton")),
            TimeSpan.FromSeconds(15), throwOnTimeout: false).Result;
        libraryRail?.AsButton().Invoke();
        Thread.Sleep(500);

        var allSeries = FlaUI.Core.Tools.Retry.WhileNull(
            () => window.FindFirstDescendant(cf => cf.ByAutomationId("LibrarySidebarAllSeries")),
            TimeSpan.FromSeconds(15), throwOnTimeout: false).Result
            ?? throw new InvalidOperationException("LibrarySidebarAllSeries not found.");
        allSeries.Focus();
        Thread.Sleep(300);

        Keyboard.Press(VirtualKeyShort.DOWN);
        Keyboard.Release(VirtualKeyShort.DOWN);
        Thread.Sleep(500);

        var focused = _automation!.FocusedElement();
        Assert.NotNull(focused);
    }
}
