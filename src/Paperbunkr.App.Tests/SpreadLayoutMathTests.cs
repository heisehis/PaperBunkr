using Avalonia;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

public class SpreadLayoutMathTests
{
    [Fact]
    public void IsPairEligible_BothPortrait_ReturnsTrue() =>
        Assert.True(SpreadLayoutMath.IsPairEligible(new PixelSize(600, 900), new PixelSize(500, 1000)));

    [Fact]
    public void IsPairEligible_BothSquare_ReturnsTrue() =>
        Assert.True(SpreadLayoutMath.IsPairEligible(new PixelSize(600, 600), new PixelSize(500, 500)));

    [Fact]
    public void IsPairEligible_FirstLandscape_ReturnsFalse() =>
        Assert.False(SpreadLayoutMath.IsPairEligible(new PixelSize(1200, 800), new PixelSize(600, 900)));

    [Fact]
    public void IsPairEligible_SecondLandscape_ReturnsFalse() =>
        Assert.False(SpreadLayoutMath.IsPairEligible(new PixelSize(600, 900), new PixelSize(1200, 800)));

    [Fact]
    public void IsPairEligible_BothLandscape_ReturnsFalse() =>
        Assert.False(SpreadLayoutMath.IsPairEligible(new PixelSize(1200, 800), new PixelSize(1100, 700)));

    [Fact]
    public void ComputeCombinedSize_SameAspectDifferentSize_SplitsEvenly()
    {
        var result = SpreadLayoutMath.ComputeCombinedSize(new PixelSize(400, 800), new PixelSize(300, 600));

        Assert.Equal(800, result.Combined.Width);
        Assert.Equal(800, result.Combined.Height);
        Assert.Equal(0.5, result.LeftWidthFraction, precision: 6);
    }

    [Fact]
    public void ComputeCombinedSize_DifferentAspects_WeightsWiderPageMoreHeavily()
    {
        var result = SpreadLayoutMath.ComputeCombinedSize(new PixelSize(600, 900), new PixelSize(800, 1000));

        Assert.True(result.LeftWidthFraction < 0.5);
    }

    [Fact]
    public void SplitSpread_SubRectsSumToSourceWidth()
    {
        var destRect = new Rect(10, 20, 800, 400);

        var (left, right) = SpreadLayoutMath.SplitSpread(destRect, leftWidthFraction: 0.6);

        Assert.Equal(destRect.X, left.X);
        Assert.Equal(destRect.Width, left.Width + right.Width, precision: 6);
        Assert.Equal(left.X + left.Width, right.X, precision: 6);
        Assert.Equal(destRect.Height, left.Height);
        Assert.Equal(destRect.Height, right.Height);
    }

    [Fact]
    public void SplitSpread_AtHalf_ProducesEqualSubRects()
    {
        var destRect = new Rect(0, 0, 800, 400);

        var (left, right) = SpreadLayoutMath.SplitSpread(destRect, leftWidthFraction: 0.5);

        Assert.Equal(400, left.Width);
        Assert.Equal(400, right.Width);
    }
}
