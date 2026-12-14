using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class TrayStatusTests
{
    [Theory]
    [InlineData(false, null, "", 0, "Idle")]
    [InlineData(false, null, "", 2, "Idle · 2 alerts")]
    [InlineData(false, null, "", 1, "Idle · 1 alert")]
    [InlineData(true, "Scanning Marvel run", "42%", 0, "Scanning Marvel run · 42%")]
    [InlineData(true, "Scrape", "", 1, "Scrape · 1 alert")]
    [InlineData(true, null, "", 0, "Working")]
    public void TheTrayStatus_SaysWhatIsHappening(bool jobs, string? title, string percent, int alerts, string expected) =>
        Assert.Equal(expected, TrayIconService.ComposeStatus(jobs, title, percent, alerts));
}
