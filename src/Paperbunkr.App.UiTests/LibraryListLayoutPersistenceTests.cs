using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace Paperbunkr.App.UiTests;

public class LibraryListLayoutPersistenceTests : IDisposable
{
    private readonly AppFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void SortFieldChange_SurvivesRestart()
    {
        Window window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        LibraryToolbarDriver.SelectSort(window, "LibrarySortOption_FileSize");
        Assert.Contains("File Size", LibraryToolbarDriver.SortChipText(window));

        _fixture.Restart();
        window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        Assert.Contains("File Size", LibraryToolbarDriver.SortChipText(window));
    }

    [Fact]
    public void ViewModeChange_SurvivesRestart()
    {
        Window window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        LibraryToolbarDriver.SelectViewMode(window, "LibraryViewSwitch_List");
        Assert.Contains("List", LibraryToolbarDriver.DisplayButtonName(window));

        _fixture.Restart();
        window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        Assert.Contains("List", LibraryToolbarDriver.DisplayButtonName(window));
    }

    [Fact]
    public void FilterCheckboxChange_SurvivesRestart()
    {
        Window window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        var unreadOnly = LibraryToolbarDriver.Find(window, "LibraryFilterUnreadOnly").AsCheckBox();
        unreadOnly.IsChecked = true;
        Assert.Equal(ToggleState.On, unreadOnly.ToggleState);

        _fixture.Restart();
        window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        var unreadOnlyAfterRestart = LibraryToolbarDriver.Find(window, "LibraryFilterUnreadOnly").AsCheckBox();
        Assert.Equal(ToggleState.On, unreadOnlyAfterRestart.ToggleState);
    }
}
