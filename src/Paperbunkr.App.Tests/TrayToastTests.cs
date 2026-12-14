using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class TrayToastTests
{
    [Fact]
    public void TheScript_EscapesMarkupAndQuotes_AndTrimsLongText()
    {
        string script = TrayToastService.BuildScript("Scan <failed> & it's bad", new string('x', 500));

        Assert.Contains("Scan &lt;failed&gt; &amp; it&apos;s bad", script);
        Assert.DoesNotContain(new string('x', 201), script);
        Assert.Contains("CreateToastNotifier", script);
    }

    [Fact]
    public void TheEncodedCommand_RoundTripsAsUtf16()
    {
        string script = TrayToastService.BuildScript("a", "b");

        Assert.Equal(script, System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(TrayToastService.Encode(script))));
    }
}

public class UpdateNotesTests
{
    [Fact]
    public void PlainNotes_StripsMarkupAndKeepsLines()
    {
        string text = Paperbunkr.App.ViewModels.UpdateAvailableOverlayViewModel.PlainNotes("<h2>New</h2><ul><li>Faster scan</li><li>A &amp; B</li></ul>");

        Assert.Equal("New\nFaster scan\nA & B", text);
        Assert.Equal(string.Empty, Paperbunkr.App.ViewModels.UpdateAvailableOverlayViewModel.PlainNotes(null));
    }
}
