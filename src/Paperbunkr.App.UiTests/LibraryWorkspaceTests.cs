using FlaUI.Core.AutomationElements;

namespace Paperbunkr.App.UiTests;

public class LibraryWorkspaceTests : IDisposable
{
    private readonly AppFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void FreshProfile_ShowsNeutralWorkspaceLabel()
    {
        Window window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        Assert.Contains("Workspace", LibraryToolbarDriver.WorkspaceButtonName(window));
        Assert.DoesNotContain("Manga", LibraryToolbarDriver.WorkspaceButtonName(window));
    }

    [Fact]
    public void ApplyingABuiltIn_TakesEffect_AndSurvivesRestart()
    {
        Window window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        LibraryToolbarDriver.ApplyWorkspace(window, "Manga");
        Assert.Contains("Manga", LibraryToolbarDriver.WorkspaceButtonName(window));

        _fixture.Restart();
        window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        Assert.Contains("Manga", LibraryToolbarDriver.WorkspaceButtonName(window));

        LibraryToolbarDriver.SelectSort(window, "LibrarySortOption_DateAdded");
        Assert.DoesNotContain("Manga", LibraryToolbarDriver.WorkspaceButtonName(window));
    }
}
