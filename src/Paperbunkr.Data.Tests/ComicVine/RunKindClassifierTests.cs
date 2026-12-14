using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.Data.Tests.ComicVine;

public sealed class RunKindClassifierTests
{
    private static ComicVineVolumeSearchResult Run(string name, string? publisher = "DC Comics") => new(1, name, "2020", publisher, 10, null);

    [Theory]
    [InlineData("Batman", "DC Comics", RunKind.SameName)]
    [InlineData("The Batman", "DC Comics", RunKind.SameName)]
    [InlineData("Absolute Batman", "DC Comics", RunKind.SimilarName)]
    [InlineData("Batman 2026 Annual", "DC Comics", RunKind.AnnualOrSpecial)]
    [InlineData("Batman: Hush TPB", "DC Comics", RunKind.Collected)]
    [InlineData("Batman Omnibus", "DC Comics", RunKind.Collected)]
    [InlineData("Batman", "Panini Comics", RunKind.Reprint)]
    public void Classifies_each_kind_of_run(string name, string publisher, RunKind expected) =>
        Assert.Equal(expected, RunKindClassifier.Classify(Run(name, publisher), "Batman (2027)"));

    [Fact]
    public void A_reprint_publisher_wins_over_the_format_and_the_format_over_the_name()
    {
        Assert.Equal(RunKind.Reprint, RunKindClassifier.Classify(Run("Batman Annual", "Panini Comics"), "Batman"));
        Assert.Equal(RunKind.AnnualOrSpecial, RunKindClassifier.Classify(Run("Batman Annual"), "Batman Annual"));
    }

    [Fact]
    public void The_group_matching_the_books_own_format_comes_first()
    {
        Assert.Equal(new[] { RunKind.SameName, RunKind.SimilarName, RunKind.AnnualOrSpecial, RunKind.Collected, RunKind.Reprint },
            RunKindClassifier.GroupOrder(ComicFormatKind.Regular));
        Assert.Equal(new[] { RunKind.Collected, RunKind.SameName, RunKind.SimilarName, RunKind.AnnualOrSpecial, RunKind.Reprint },
            RunKindClassifier.GroupOrder(ComicFormatKind.TradePaperback));
        Assert.Equal(RunKind.AnnualOrSpecial, RunKindClassifier.GroupOrder(ComicFormatKind.Annual)[0]);
    }
}
