using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class BarcodeMatchTests
{
    [Fact]
    public void UpcMatches_TreatsAddOnDigitsAsTheSameBook()
    {
        Assert.True(BarcodeMatch.UpcMatches("75960620237300111", "759606202373"));
        Assert.True(BarcodeMatch.UpcMatches("759606202373", "759606202373"));
    }

    [Fact]
    public void UpcMatches_IgnoresPunctuation()
    {
        Assert.True(BarcodeMatch.UpcMatches("7-59606-20237-3", "759606202373"));
    }

    [Fact]
    public void UpcMatches_RejectsDifferentAndShortCodes()
    {
        Assert.False(BarcodeMatch.UpcMatches("759606202373", "759606202380"));
        Assert.False(BarcodeMatch.UpcMatches("12345", "12345"));
        Assert.False(BarcodeMatch.UpcMatches(null, "759606202373"));
    }

    [Fact]
    public void IsbnMatches_ConvertsIsbn10ToIsbn13()
    {
        Assert.True(BarcodeMatch.IsbnMatches("0-7851-3040-9", "9780785130406"));
        Assert.True(BarcodeMatch.IsbnMatches("9780785130406", "978-0-7851-3040-6"));
    }

    [Fact]
    public void IsbnMatches_RejectsDifferentAndInvalid()
    {
        Assert.False(BarcodeMatch.IsbnMatches("9780785130406", "9780785130413"));
        Assert.False(BarcodeMatch.IsbnMatches("12345", "12345"));
        Assert.Null(BarcodeMatch.NormalizeIsbn("not an isbn"));
    }

    [Fact]
    public void Matches_AcceptsEitherIdentifier()
    {
        Assert.True(BarcodeMatch.Matches(null, "9780785130406", null, "978-0-7851-3040-6"));
        Assert.True(BarcodeMatch.Matches("759606202373", null, "75960620237300111", null));
        Assert.False(BarcodeMatch.Matches("759606202373", null, null, "9780785130406"));
    }
}
