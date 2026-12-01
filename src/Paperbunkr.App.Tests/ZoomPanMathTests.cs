using Avalonia;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class ZoomPanMathTests
{
    [Fact]
    public void ClampZoom_BelowMin_ClampsToMin() => Assert.Equal(ZoomPanMath.MinZoom, ZoomPanMath.ClampZoom(0.1));

    [Fact]
    public void ClampZoom_AboveMax_ClampsToMax() => Assert.Equal(ZoomPanMath.MaxZoom, ZoomPanMath.ClampZoom(10));

    [Fact]
    public void ClampZoom_WithinRange_Unchanged() => Assert.Equal(2.5, ZoomPanMath.ClampZoom(2.5));

    [Fact]
    public void ClampPan_AtFitZoom_AlwaysZero_RegardlessOfProposedOffset()
    {
        var (x, y) = ZoomPanMath.ClampPan(new Size(400, 300), new PixelSize(400, 300), ZoomPanMath.FitZoom, 500, -500);

        Assert.Equal(0, x);
        Assert.Equal(0, y);
    }

    [Fact]
    public void ClampPan_SquareAspectMatch_ClampsSymmetrically()
    {
        var (x, y) = ZoomPanMath.ClampPan(new Size(400, 400), new PixelSize(400, 400), zoom: 2, proposedX: 500, proposedY: -500);

        Assert.Equal(200, x);
        Assert.Equal(-200, y);
    }

    [Fact]
    public void ClampPan_LetterboxedAxis_StaysZeroEvenWhenOtherAxisOverflows()
    {
        var (x, y) = ZoomPanMath.ClampPan(new Size(400, 300), new PixelSize(200, 300), zoom: 1.5, proposedX: 999, proposedY: 999);

        Assert.Equal(0, x);
        Assert.Equal(75, y, precision: 6);
    }

    [Fact]
    public void ComputeBaseScale_DegenerateInputs_ReturnsZero()
    {
        Assert.Equal(0, ZoomPanMath.ComputeBaseScale(new Size(0, 300), new PixelSize(400, 300)));
        Assert.Equal(0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(0, 300)));
    }

    [Fact]
    public void ComputeBaseScale_Original_AlwaysReturnsOne()
    {
        Assert.Equal(1.0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(800, 300), ImageFitMode.Original));
        Assert.Equal(1.0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(100, 50), ImageFitMode.Original, fitOnlyIfOversized: true));
    }

    [Fact]
    public void ComputeBaseScale_Fit_ReturnsMinRatio_MatchingPreExistingDefaultBehavior()
    {
        Assert.Equal(0.5, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(800, 300)));
        Assert.Equal(0.5, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(800, 300), ImageFitMode.Fit));
    }

    [Fact]
    public void ComputeBaseScale_BestFit_ReturnsMaxRatio_OppositeOfFit()
    {
        Assert.Equal(1.0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(800, 300), ImageFitMode.BestFit));
    }

    [Fact]
    public void ComputeBaseScale_FitWidthAndFitHeight_UseOnlyTheirOwnDimension()
    {
        Assert.Equal(0.5, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(800, 900), ImageFitMode.FitWidth));
        Assert.Equal(300.0 / 900.0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(800, 900), ImageFitMode.FitHeight), precision: 6);
    }

    [Fact]
    public void ComputeBaseScale_FitOnlyIfOversized_FitAndBestFit_SkipAsymmetrically()
    {
        var canvas = new Size(400, 300);
        var image = new PixelSize(200, 600);

        double fitScale = ZoomPanMath.ComputeBaseScale(canvas, image, ImageFitMode.Fit, fitOnlyIfOversized: true);
        double bestFitScale = ZoomPanMath.ComputeBaseScale(canvas, image, ImageFitMode.BestFit, fitOnlyIfOversized: true);

        Assert.Equal(0.5, fitScale, precision: 6);
        Assert.Equal(1.0, bestFitScale, precision: 6);
    }

    [Fact]
    public void ComputeBaseScale_FitWidth_FitOnlyIfOversized_SkipsWhenWidthAlreadyFits()
    {
        Assert.Equal(1.0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(100, 50), ImageFitMode.FitWidth, fitOnlyIfOversized: true));
    }

    [Fact]
    public void ComputeBaseScale_FitHeight_FitOnlyIfOversized_SkipsWhenHeightAlreadyFits()
    {
        Assert.Equal(1.0, ZoomPanMath.ComputeBaseScale(new Size(400, 300), new PixelSize(100, 50), ImageFitMode.FitHeight, fitOnlyIfOversized: true));
    }

    [Fact]
    public void HasOverflow_Original_NativeSizeBiggerThanCanvas_ReturnsTrue()
    {
        Assert.True(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(800, 600), zoom: 1.0, ImageFitMode.Original));
    }

    [Fact]
    public void HasOverflow_Original_NativeSizeSmallerThanCanvas_ReturnsFalse()
    {
        Assert.False(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(100, 50), zoom: 1.0, ImageFitMode.Original));
    }

    [Fact]
    public void HasOverflow_FitWidth_TallImage_OverflowsVertically()
    {
        Assert.True(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(800, 1600), zoom: 1.0, ImageFitMode.FitWidth));
    }

    [Fact]
    public void HasOverflow_Fit_NeverOverflows_RegardlessOfAspectRatio()
    {
        Assert.False(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(800, 1600), zoom: 1.0, ImageFitMode.Fit));
        Assert.False(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(1600, 300), zoom: 1.0, ImageFitMode.Fit));
    }

    [Fact]
    public void HasOverflow_BestFit_MismatchedAspectRatio_AlwaysOverflowsOneDimension()
    {
        Assert.True(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(800, 1600), zoom: 1.0, ImageFitMode.BestFit));
    }

    [Fact]
    public void HasOverflow_FitPlusUserZoom_Overflows()
    {
        Assert.True(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(800, 600), zoom: 2.0, ImageFitMode.Fit));
    }

    [Fact]
    public void ComposeRotationDegrees_LandscapeImageWithAutoRotateOn_SubtractsNinety()
    {
        Assert.Equal(270, ZoomPanMath.ComposeRotationDegrees(0, autoRotate: true, new PixelSize(800, 600)));
    }

    [Fact]
    public void ComposeRotationDegrees_PortraitImageWithAutoRotateOn_NoContribution()
    {
        Assert.Equal(90, ZoomPanMath.ComposeRotationDegrees(90, autoRotate: true, new PixelSize(600, 800)));
    }

    [Fact]
    public void ComposeRotationDegrees_AutoRotateOff_NeverContributesRegardlessOfShape()
    {
        Assert.Equal(0, ZoomPanMath.ComposeRotationDegrees(0, autoRotate: false, new PixelSize(800, 600)));
    }

    [Fact]
    public void ComposeRotationDegrees_ComposesWithManualRotation_NotReplacingIt()
    {
        Assert.Equal(90, ZoomPanMath.ComposeRotationDegrees(180, autoRotate: true, new PixelSize(800, 600)));
    }

    [Fact]
    public void ComposeRotationDegrees_AlwaysWrapsToPositiveZeroTo360Range()
    {
        int result = ZoomPanMath.ComposeRotationDegrees(0, autoRotate: true, new PixelSize(800, 600));
        Assert.InRange(result, 0, 359);
    }

    [Fact]
    public void PanToCenterOn_ClickAtImageCenter_ReturnsZeroPan()
    {
        var (x, y) = ZoomPanMath.PanToCenterOn(new Size(400, 300), new PixelSize(400, 300), targetZoom: 2, clickPoint: new Point(200, 150));

        Assert.Equal(0, x, precision: 6);
        Assert.Equal(0, y, precision: 6);
    }

    [Fact]
    public void PanToCenterOn_ClickNearImageCorner_ClampedByMaxPan()
    {
        var (x, y) = ZoomPanMath.PanToCenterOn(new Size(400, 300), new PixelSize(400, 300), targetZoom: 2, clickPoint: new Point(10, 10));

        Assert.Equal(200, x, precision: 6);
        Assert.Equal(150, y, precision: 6);
    }

    [Fact]
    public void PanToCenterOn_ClickOutsideLetterboxedImage_FractionClampsTo0Or1()
    {
        var (x, y) = ZoomPanMath.PanToCenterOn(new Size(400, 300), new PixelSize(200, 300), targetZoom: 2, clickPoint: new Point(-500, 1000));

        Assert.Equal(0, x, precision: 6);
        Assert.Equal(-150, y, precision: 6);
    }

    [Fact]
    public void PanToKeepPointFixed_ZoomingIn_CursorPointMapsToSameScreenPosition()
    {
        var canvasSize = new Size(400, 300);
        var imageSize = new PixelSize(400, 300);
        var cursor = new Point(300, 200);

        double uBefore = ComputeCursorFraction(canvasSize, imageSize, zoom: 1, pan: new Point(0, 0), cursor).X;
        double vBefore = ComputeCursorFraction(canvasSize, imageSize, zoom: 1, pan: new Point(0, 0), cursor).Y;

        var (panX, panY) = ZoomPanMath.PanToKeepPointFixed(canvasSize, imageSize, currentZoom: 1, currentPan: new Point(0, 0), cursorPoint: cursor, targetZoom: 2);

        var after = ComputeCursorFraction(canvasSize, imageSize, zoom: 2, pan: new Point(panX, panY), cursor);

        Assert.Equal(uBefore, after.X, precision: 6);
        Assert.Equal(vBefore, after.Y, precision: 6);
    }

    [Fact]
    public void PanToKeepPointFixed_ResultIsAlreadyClamped_WhenAnchorNearImageEdge()
    {
        var canvasSize = new Size(400, 300);
        var imageSize = new PixelSize(400, 300);

        var (x, y) = ZoomPanMath.PanToKeepPointFixed(canvasSize, imageSize, currentZoom: 1, currentPan: new Point(0, 0), cursorPoint: new Point(0, 0), targetZoom: 4);

        var (maxX, maxY) = ZoomPanMath.ClampPan(canvasSize, imageSize, zoom: 4, proposedX: double.MaxValue / 2, proposedY: double.MaxValue / 2);
        Assert.Equal(maxX, x, precision: 6);
        Assert.Equal(maxY, y, precision: 6);
    }

    [Fact]
    public void PanToKeepPointFixed_FromAlreadyPannedState_StillAnchorsCorrectly()
    {
        var canvasSize = new Size(400, 300);
        var imageSize = new PixelSize(400, 300);
        var startPan = new Point(50, 30);
        var cursor = new Point(250, 180);

        var before = ComputeCursorFraction(canvasSize, imageSize, zoom: 2, pan: startPan, cursor);

        var (panX, panY) = ZoomPanMath.PanToKeepPointFixed(canvasSize, imageSize, currentZoom: 2, currentPan: startPan, cursorPoint: cursor, targetZoom: 3);

        var after = ComputeCursorFraction(canvasSize, imageSize, zoom: 3, pan: new Point(panX, panY), cursor);

        Assert.Equal(before.X, after.X, precision: 6);
        Assert.Equal(before.Y, after.Y, precision: 6);
    }

    private static Point ComputeCursorFraction(Size canvasSize, PixelSize imageSize, double zoom, Point pan, Point cursor)
    {
        double baseScale = ZoomPanMath.ComputeBaseScale(canvasSize, imageSize);
        double displayedW = imageSize.Width * baseScale * zoom;
        double displayedH = imageSize.Height * baseScale * zoom;
        double imageLeft = ((canvasSize.Width - displayedW) / 2) + pan.X;
        double imageTop = ((canvasSize.Height - displayedH) / 2) + pan.Y;

        return new Point((cursor.X - imageLeft) / displayedW, (cursor.Y - imageTop) / displayedH);
    }

    [Fact]
    public void Range_IsTwentyFivePercentToFourHundred_WithFitAtOneHundred()
    {
        Assert.Equal(0.25, ZoomPanMath.MinZoom);
        Assert.Equal(1.0, ZoomPanMath.FitZoom);
        Assert.Equal(4.0, ZoomPanMath.MaxZoom);
    }

    [Theory]
    [InlineData(0.25, -2.0)]
    [InlineData(0.5, -1.0)]
    [InlineData(1.0, 0.0)]
    [InlineData(2.0, 1.0)]
    [InlineData(4.0, 2.0)]
    public void Slider_IsLogarithmic_WithOneHundredPercentInTheMiddle(double zoom, double slider)
    {
        Assert.Equal(slider, ZoomPanMath.ZoomToSlider(zoom), 9);
        Assert.Equal(zoom, ZoomPanMath.SliderToZoom(slider), 9);
        Assert.Equal((ZoomPanMath.SliderMin + ZoomPanMath.SliderMax) / 2, ZoomPanMath.ZoomToSlider(ZoomPanMath.FitZoom));
    }

    [Fact]
    public void Slider_ClampsOutOfRangeValues()
    {
        Assert.Equal(ZoomPanMath.SliderMin, ZoomPanMath.ZoomToSlider(0.01));
        Assert.Equal(ZoomPanMath.SliderMax, ZoomPanMath.ZoomToSlider(50));
        Assert.Equal(ZoomPanMath.MinZoom, ZoomPanMath.SliderToZoom(-9), 9);
        Assert.Equal(ZoomPanMath.MaxZoom, ZoomPanMath.SliderToZoom(9), 9);
    }

    [Fact]
    public void Slider_EveryPositionMapsToADistinctZoom_NoSteps()
    {
        double previous = 0;
        for (double v = ZoomPanMath.SliderMin; v <= ZoomPanMath.SliderMax + 1e-9; v += 0.01)
        {
            double zoom = ZoomPanMath.SliderToZoom(v);
            Assert.True(zoom > previous);
            previous = zoom;
        }
    }

    [Fact]
    public void WheelZoomFactor_IsProportional_AndSymmetric()
    {
        double up = ZoomPanMath.WheelZoomFactor(1);
        double down = ZoomPanMath.WheelZoomFactor(-1);

        Assert.True(up > 1);
        Assert.Equal(1.0, up * down, 9);
        Assert.Equal(up * up, ZoomPanMath.WheelZoomFactor(2), 9);
        Assert.Equal(1.0, ZoomPanMath.WheelZoomFactor(0));
    }

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(1.0005, true)]
    [InlineData(1.01, false)]
    [InlineData(0.5, false)]
    public void IsFit_MeansWithinAHairOfOneHundredPercent(double zoom, bool expected) => Assert.Equal(expected, ZoomPanMath.IsFit(zoom));

    [Fact]
    public void ClampPan_BelowFit_IsAlwaysZero()
    {
        var (x, y) = ZoomPanMath.ClampPan(new Size(400, 300), new PixelSize(400, 300), 0.4, 80, -60);

        Assert.Equal(0, x);
        Assert.Equal(0, y);
    }

    [Fact]
    public void HasOverflow_BelowFit_IsFalse() =>
        Assert.False(ZoomPanMath.HasOverflow(new Size(400, 300), new PixelSize(400, 300), 0.25));
}
