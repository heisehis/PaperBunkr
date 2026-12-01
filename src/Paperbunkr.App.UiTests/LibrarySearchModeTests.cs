using FlaUI.Core.AutomationElements;

namespace Paperbunkr.App.UiTests;

public class LibrarySearchModeTests : IDisposable
{
    private readonly AppFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void SwitchSearchMode_UpdatesButtonLabel()
    {
        var window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        var searchModeButton = LibraryToolbarDriver.Find(window, "LibrarySearchModeButton");
        Assert.Contains("All", searchModeButton.Name);

        searchModeButton.AsButton().Invoke();
        LibraryToolbarDriver.Invoke(window, "LibrarySearchModeOption_Writer");

        Assert.Contains("Writer", LibraryToolbarDriver.Find(window, "LibrarySearchModeButton").Name);
    }
}
