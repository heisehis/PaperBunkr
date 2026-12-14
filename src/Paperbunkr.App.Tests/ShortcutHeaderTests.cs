using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Tests;

public class ShortcutHeaderTests
{
    [Theory]
    [InlineData("Open", InputActionIds.Activate)]
    [InlineData("Rename…", InputActionIds.RenameItem)]
    [InlineData("Delete", InputActionIds.DeleteItem)]
    [InlineData("Refresh", InputActionIds.Refresh)]
    public void CommonMenuHeaders_MapToTheirAction(string header, string expected) =>
        Assert.Equal(expected, ShortcutHints.ActionForHeader(header));

    [Fact]
    public void AnOrdinaryHeader_HasNoAction() => Assert.Null(ShortcutHints.ActionForHeader("Add to collection"));
}
