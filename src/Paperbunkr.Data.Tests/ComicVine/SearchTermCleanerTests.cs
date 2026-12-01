using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.Data.Tests.ComicVine;

public class SearchTermCleanerTests
{
    [Theory]
    [InlineData("Batman: Dark Victory", "batman: dark victory")]
    [InlineData("Batman & Robin", "batman and robin")]
    [InlineData("Saga (2012) tbp", "saga 2012")]
    [InlineData("Hulk   Vs.   Wolverine", "hulk vs. wolverine")]
    [InlineData("Ultimate Spider-Man C2C", "ultimate spider-man")]
    [InlineData("Marvel's Avengers!", "marvel's avengers")]
    public void Clean_MatchesCesFirstPass(string input, string expected) =>
        Assert.Equal(expected, SearchTermCleaner.Clean(input, alternate: false));

    [Theory]
    [InlineData("fantastic 4", "fantastic four")]
    [InlineData("the eight", "the 8")]
    [InlineData("batman", "batman")]
    public void Clean_AlternateSwapsDigitsAndWords(string input, string expected) =>
        Assert.Equal(expected, SearchTermCleaner.Clean(input, alternate: true));

    [Fact]
    public void Clean_OnlyPunctuation_IsEmpty() =>
        Assert.Equal(string.Empty, SearchTermCleaner.Clean("!!! ??", alternate: false));
}
