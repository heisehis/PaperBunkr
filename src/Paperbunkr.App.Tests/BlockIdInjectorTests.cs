using cYo.Projects.ComicRack.Engine.IO.Provider.Books;

namespace Paperbunkr.App.Tests;

public class BlockIdInjectorTests
{
    [Fact]
    public void Inject_AssignsSequentialIds_ToEveryBlockLevelElement()
    {
        string html = "<h1>Title</h1><p>First.</p><p>Second.</p>";

        string result = BlockIdInjector.Inject(html);

        Assert.Equal("<h1 id=\"pb-p1\">Title</h1><p id=\"pb-p2\">First.</p><p id=\"pb-p3\">Second.</p>", result);
    }

    [Fact]
    public void Inject_IsDeterministic_SameInputProducesSameIds()
    {
        string html = "<p>One</p><blockquote>Two</blockquote><li>Three</li>";

        string first = BlockIdInjector.Inject(html);
        string second = BlockIdInjector.Inject(html);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Inject_LeavesExistingIdAttribute_Untouched()
    {
        string html = "<p id=\"already-set\">Text.</p><p>Next.</p>";

        string result = BlockIdInjector.Inject(html);

        Assert.Contains("<p id=\"already-set\">Text.</p>", result);
        Assert.Contains("<p id=\"pb-p1\">Next.</p>", result);
    }

    [Fact]
    public void Inject_PreservesExistingAttributes_OnTheSameTag()
    {
        string html = "<p class=\"pb-highlight\">Text.</p>";

        string result = BlockIdInjector.Inject(html);

        Assert.Equal("<p class=\"pb-highlight\" id=\"pb-p1\">Text.</p>", result);
    }

    [Fact]
    public void Inject_IgnoresNonBlockElements_LikeInlineSpansAndImages()
    {
        string html = "<p>Some <strong>bold</strong> text.</p><img src=\"data:image/png;base64,ABC\" />";

        string result = BlockIdInjector.Inject(html);

        Assert.DoesNotContain("<strong id=", result);
        Assert.DoesNotContain("<img id=", result);
        Assert.Contains("<p id=\"pb-p1\">", result);
    }

    [Fact]
    public void Blocks_ListsEachBlockIdWithItsPlainText()
    {
        string html = BlockIdInjector.Inject("<h1>Title</h1><p>Fish &amp;  <em>chips</em>\n now.</p><p id=\"own\">Kept</p>");

        var blocks = BlockIdInjector.Blocks(html);

        Assert.Equal(new[] { ("pb-p1", "Title"), ("pb-p2", "Fish & chips now."), ("own", "Kept") }, blocks);
    }
}
