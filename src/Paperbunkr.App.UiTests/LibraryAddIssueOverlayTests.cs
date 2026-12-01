using FlaUI.Core.AutomationElements;

namespace Paperbunkr.App.UiTests;

public class LibraryAddIssueOverlayTests : IDisposable
{
    private readonly AppFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void PlusButton_OpensOverlay_CancelCloses()
    {
        var window = _fixture.Window;
        LibraryToolbarDriver.GoToLibrary(window);

        LibraryToolbarDriver.Invoke(window, "LibraryAddIssueButton");

        LibraryToolbarDriver.Find(window, "LibraryAddIssueConfirm");
        LibraryToolbarDriver.Invoke(window, "LibraryAddIssueCancel");

        Assert.Null(LibraryToolbarDriver.TryFind(window, "LibraryAddIssueConfirm"));
    }
}
