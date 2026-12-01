using System.Threading.Tasks;
using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class SeriesCardSampleTests
{
    [Fact]
    public void ComputePanoramaWidth_SquareAspectRatio_ReturnsHeight()
    {
        double width = SeriesCardSample.ComputePanoramaWidth(1.0);

        Assert.Equal(SeriesCardSample.PanoramaHeight, width);
    }

    [Fact]
    public void ComputePanoramaWidth_LandscapeCover_WiderThanHeight()
    {
        double width = SeriesCardSample.ComputePanoramaWidth(2.0);

        Assert.Equal(SeriesCardSample.PanoramaHeight * 2, width);
        Assert.True(width > SeriesCardSample.PanoramaHeight);
    }

    [Fact]
    public void ComputePanoramaWidth_PortraitCover_NarrowerThanHeight()
    {
        double width = SeriesCardSample.ComputePanoramaWidth(SeriesCardSample.DefaultCoverAspectRatio);

        Assert.True(width < SeriesCardSample.PanoramaHeight);
    }

    [Theory]
    [InlineData(2.0 / 3.0)]
    [InlineData(0.65)]
    [InlineData(0.70)]
    public void ComputePanoramaWidth_OrdinaryPortraitCover_IsNotClampedUp(double aspectRatio)
    {
        double width = SeriesCardSample.ComputePanoramaWidth(aspectRatio);

        Assert.Equal(aspectRatio * SeriesCardSample.PanoramaHeight, width, precision: 6);
        Assert.True(width > SeriesCardSample.PanoramaMinWidth);
    }

    [Fact]
    public void ComputePanoramaWidth_ExtremeWideCover_ClampsToMaxWidth()
    {
        double width = SeriesCardSample.ComputePanoramaWidth(10.0);

        Assert.Equal(SeriesCardSample.PanoramaMaxWidth, width);
    }

    [Fact]
    public void ComputePanoramaWidth_ExtremeTallCover_ClampsToMinWidth()
    {
        double width = SeriesCardSample.ComputePanoramaWidth(0.05);

        Assert.Equal(SeriesCardSample.PanoramaMinWidth, width);
    }

    [Fact]
    public void FromSeries_Publisher_AggregatesFromIssues_NotTheStaleSeriesLevelField()
    {
        var series = new Series { Name = "Absolute Batman", Publisher = null };
        series.Issues.Add(new Issue { Id = 1, Number = "1", Publisher = "DC Comics" });
        series.Issues.Add(new Issue { Id = 2, Number = "2", Publisher = "DC Comics" });

        var card = SeriesCardSample.FromSeries(series);

        Assert.Equal("DC Comics", card.Publisher);
        Assert.True(card.HasPublisher);
    }

    [Fact]
    public void FromSeries_Publisher_UsesSeriesLevelFieldWhenExplicitlySet()
    {
        var series = new Series { Name = "S", Publisher = "Legacy CE Publisher" };
        series.Issues.Add(new Issue { Id = 1, Number = "1", Publisher = "Some Other Publisher" });

        var card = SeriesCardSample.FromSeries(series);

        Assert.Equal("Legacy CE Publisher", card.Publisher);
    }

    [Fact]
    public void FromSeries_Publisher_NoIssuesAndNoSeriesLevelField_IsNull()
    {
        var series = new Series { Name = "S", Publisher = null };

        var card = SeriesCardSample.FromSeries(series);

        Assert.Null(card.Publisher);
        Assert.False(card.HasPublisher);
    }

    [Fact]
    public void CoverBrush_IsImmutable_SoItSurvivesBeingBuiltOffTheUiThread()
    {
        Assert.IsAssignableFrom<IImmutableBrush>(SeriesCardSample.Gradient("#111111", "#222222"));
        Assert.IsAssignableFrom<IImmutableBrush>(SeriesCardSample.CoverBrushFor("Any Series Name"));
    }

    [Fact]
    public async Task FromSeries_BuiltOnBackgroundThread_BrushPropertiesReadableFromCaller()
    {
        var series = new Series { Name = "Off-thread Series" };

        var card = await Task.Run(() => SeriesCardSample.FromSeries(series));

        var gradient = Assert.IsAssignableFrom<IGradientBrush>(card.CoverBrush);
        Assert.Equal(2, gradient.GradientStops.Count);
    }
}
