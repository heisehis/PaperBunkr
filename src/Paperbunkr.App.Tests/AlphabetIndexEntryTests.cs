using Paperbunkr.App.Models;

namespace Paperbunkr.App.Tests;

public class AlphabetIndexEntryTests
{
    [Theory]
    [InlineData("Absolute Batman", "A")]
    [InlineData("  batman", "B")]
    [InlineData("2099", "#")]
    [InlineData("(Untitled)", "#")]
    [InlineData("", "#")]
    [InlineData(null, "#")]
    [InlineData("Émile", "#")]
    [InlineData("The Flash", "F")]
    [InlineData("L'Incal", "I")]
    [InlineData("The", "T")]
    [InlineData("Theory of Everything", "T")]
    public void LetterFor_UsesTheClickHandlersBucketRule(string? name, string expected)
        => Assert.Equal(expected, AlphabetIndexEntry.LetterFor(name));

    [Fact]
    public void Build_AlwaysReturnsAllTwentySevenInOrder_MarkingOnlyPresentLetters()
    {
        var entries = AlphabetIndexEntry.Build(new[] { "Absolute Batman", "Absolute Carnage", "Warhammer 40k", "2099" });

        Assert.Equal(27, entries.Count);
        Assert.Equal("A", entries[0].Letter);
        Assert.Equal("Z", entries[25].Letter);
        Assert.Equal("#", entries[26].Letter);

        var present = entries.Where(e => e.HasItems).Select(e => e.Letter).ToList();
        Assert.Equal(new[] { "A", "W", "#" }, present);
    }

    [Fact]
    public void Build_WithNoNames_HasNoPresentLetters()
        => Assert.DoesNotContain(AlphabetIndexEntry.Build(Array.Empty<string?>()), e => e.HasItems);

    [Fact]
    public void Build_WithGroupHeaders_TreatsEachSingleLetterHeaderAsPresent()
    {
        var entries = AlphabetIndexEntry.Build(new[] { "A", "C", "#" });

        Assert.Equal(new[] { "A", "C", "#" }, entries.Where(e => e.HasItems).Select(e => e.Letter));
    }
}
