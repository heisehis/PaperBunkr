using Avalonia.Media;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class IssueCardSampleTests
{
    private static IssueCardSample Card(bool isRead, double readFraction) => new()
    {
        Title = "#1",
        CoverBrush = Brushes.Transparent,
        IsRead = isRead,
        ReadFraction = readFraction,
    };

    [Fact]
    public void TileGlyph_FullyRead_IsRead()
    {
        Assert.Equal(IssueTileGlyph.Read, Card(isRead: true, readFraction: 1).TileGlyph);
        Assert.Equal(IssueTileGlyph.Read, Card(isRead: true, readFraction: 0.4).TileGlyph);
    }

    [Fact]
    public void TileGlyph_PartlyRead_IsInProgress()
    {
        Assert.Equal(IssueTileGlyph.InProgress, Card(isRead: false, readFraction: 0.4).TileGlyph);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TileGlyph_UnstartedOrEdgeFraction_IsUnread(double fraction)
    {
        Assert.Equal(IssueTileGlyph.Unread, Card(isRead: false, readFraction: fraction).TileGlyph);
    }

    [Theory]
    [InlineData("Annual", "ANNUAL")]
    [InlineData("One Shot", "SPECIAL")]
    [InlineData("TPB", "TPB")]
    public void EditionRibbon_RecognizesStructuredFormatValues(string format, string expected)
    {
        var card = new IssueCardSample { Title = "#1", CoverBrush = Brushes.Transparent, Format = format };
        Assert.True(card.HasEditionRibbon);
        Assert.Equal(expected, card.EditionRibbonLabel);
    }

    [Theory]
    [InlineData("Batman #1 Variant Cover")]
    [InlineData("Issue 100")]
    [InlineData("Unknown format")]
    public void EditionRibbon_DoesNotInferFromAmbiguousText(string format)
    {
        var card = new IssueCardSample { Title = "#1", CoverBrush = Brushes.Transparent, Format = format };
        Assert.False(card.HasEditionRibbon);
        Assert.Null(card.EditionRibbonLabel);
    }
}
