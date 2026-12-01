using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class BulkFieldRegistryTests
{
    private static BulkFieldDescriptor Find(string label) => Assert.Single(BulkFieldRegistry.All, f => f.Label == label);

    [Fact]
    public void TextScalarField_RoundTrips_AndNullsOutOnEmpty()
    {
        var descriptor = Find("Title");
        var issue = new Issue();

        descriptor.Set(issue, "New Title");
        Assert.Equal("New Title", descriptor.Get(issue));

        descriptor.Set(issue, "   ");
        Assert.Null(descriptor.Get(issue));
        Assert.Null(issue.Title);
    }

    [Fact]
    public void NumericField_RoundTrips_AndParsesInvalidToNull()
    {
        var descriptor = Find("Count");
        var issue = new Issue();

        descriptor.Set(issue, "5");
        Assert.Equal(5, issue.Count);
        Assert.Equal("5", descriptor.Get(issue));

        descriptor.Set(issue, "not-a-number");
        Assert.Null(issue.Count);
    }

    [Fact]
    public void AlternateCountField_RoundTrips_AndParsesInvalidToNull()
    {
        var descriptor = Find("Alternate Count");
        var issue = new Issue();

        descriptor.Set(issue, "3");
        Assert.Equal(3, issue.AlternateCount);
        Assert.Equal("3", descriptor.Get(issue));

        descriptor.Set(issue, "not-a-number");
        Assert.Null(issue.AlternateCount);
    }

    [Fact]
    public void VolumeField_RoundTrips_AsText()
    {
        var descriptor = Find("Volume");
        var issue = new Issue();

        descriptor.Set(issue, "1A");
        Assert.Equal("1A", issue.Volume);
        Assert.Equal("1A", descriptor.Get(issue));

        descriptor.Set(issue, "   ");
        Assert.Null(issue.Volume);
    }

    [Fact]
    public void EnumField_RoundTrips()
    {
        var descriptor = Find("Color Mode");
        var issue = new Issue();

        descriptor.Set(issue, nameof(ColorMode.BlackAndWhite));
        Assert.Equal(ColorMode.BlackAndWhite, issue.ColorMode);
        Assert.Equal(nameof(ColorMode.BlackAndWhite), descriptor.Get(issue));

        descriptor.Set(issue, nameof(ColorMode.Color));
        Assert.Equal(ColorMode.Color, issue.ColorMode);
    }

    [Fact]
    public void RatingField_RoundTrips_AndClearsToNull()
    {
        var descriptor = Find("My Rating");
        var issue = new Issue();

        descriptor.Set(issue, "4");
        Assert.Equal(4f, issue.Rating);
        Assert.Equal("4", descriptor.Get(issue));

        descriptor.Set(issue, string.Empty);
        Assert.Null(issue.Rating);
    }

    [Fact]
    public void ListField_IsFlaggedAndPassesThroughVerbatim()
    {
        var descriptor = Find("Writer");
        Assert.True(descriptor.IsListField);

        var issue = new Issue();
        descriptor.Set(issue, "Jack Kirby, Stan Lee");
        Assert.Equal("Jack Kirby, Stan Lee", descriptor.Get(issue));
    }

    [Fact]
    public void ScalarField_IsNotFlaggedAsListField()
    {
        Assert.False(Find("Title").IsListField);
    }

    [Fact]
    public void Find_ReturnsTheDescriptorWithTheGivenLabel()
    {
        var descriptor = BulkFieldRegistry.Find("Writer");

        Assert.Equal("Writer", descriptor.Label);
        Assert.True(descriptor.IsListField);
    }

    [Fact]
    public void Find_UnknownLabel_ThrowsRatherThanReturningNull()
    {
        Assert.Throws<ArgumentException>(() => BulkFieldRegistry.Find("Not A Real Field"));
    }

    [Theory]
    [InlineData("Story Arc Number")]
    [InlineData("Series")]
    [InlineData("Series Complete")]
    [InlineData("Manga")]
    [InlineData("Enable Proposed")]
    public void DeliberatelyExcludedFields_AreNotInRegistry(string label)
    {
        Assert.DoesNotContain(BulkFieldRegistry.All, f => f.Label == label);
    }
}
