using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.UiTests;

public class LiveFolderWatchToggleTests : IDisposable
{
    private readonly AppFixture _fixture = new();
    private readonly string _watchedFolderPath;

    public LiveFolderWatchToggleTests()
    {
        _watchedFolderPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_uitest_watchfolder_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_watchedFolderPath);

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_fixture.DbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.WatchedFolders.Add(new WatchedFolder { Path = _watchedFolderPath, Watch = false });
        context.SaveChanges();
    }

    public void Dispose()
    {
        _fixture.Dispose();
        try
        {
            if (Directory.Exists(_watchedFolderPath)) Directory.Delete(_watchedFolderPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private bool ReadWatchFlag()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_fixture.DbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        return context.WatchedFolders.Single(w => w.Path == _watchedFolderPath).Watch;
    }

    [Fact]
    public void WatchCheckBox_RendersUnchecked_ForASeededUnwatchedFolder()
    {
        var window = _fixture.Window;
        window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesRailButton"))!.AsButton().Invoke();
        window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesLibrariesTabButton"))!.AsButton().Invoke();

        var checkBox = window.FindFirstDescendant(cf => cf.ByAutomationId("WatchedFolderWatchCheckBox"))!.AsCheckBox();

        Assert.Equal(ToggleState.Off, checkBox.ToggleState);
        Assert.False(ReadWatchFlag());
    }

    [Fact]
    public void TogglingWatchCheckBox_PersistsToDatabase_AndSurvivesRestart()
    {
        var window = _fixture.Window;
        window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesRailButton"))!.AsButton().Invoke();
        window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesLibrariesTabButton"))!.AsButton().Invoke();

        var checkBox = window.FindFirstDescendant(cf => cf.ByAutomationId("WatchedFolderWatchCheckBox"))!.AsCheckBox();
        checkBox.Toggle();

        Assert.Equal(ToggleState.On, checkBox.ToggleState);
        Assert.True(ReadWatchFlag());

        _fixture.Restart();
        window = _fixture.Window;
        window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesRailButton"))!.AsButton().Invoke();
        window.FindFirstDescendant(cf => cf.ByAutomationId("PreferencesLibrariesTabButton"))!.AsButton().Invoke();

        var checkBoxAfterRestart = window.FindFirstDescendant(cf => cf.ByAutomationId("WatchedFolderWatchCheckBox"))!.AsCheckBox();
        Assert.Equal(ToggleState.On, checkBoxAfterRestart.ToggleState);
    }
}
