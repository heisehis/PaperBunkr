using Avalonia;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

public class ReaderLayoutModelTests
{
    [Fact]
    public void ComputeOverscrollBump_ZeroPull_ReturnsZero() =>
        Assert.Equal(0, ReaderLayoutModel.ComputeOverscrollBump(pullDistance: 0, maxBump: 36));

    [Fact]
    public void ComputeOverscrollBump_NonPositiveMaxBump_ReturnsZero() =>
        Assert.Equal(0, ReaderLayoutModel.ComputeOverscrollBump(pullDistance: 100, maxBump: 0));

    [Fact]
    public void ComputeOverscrollBump_SmallPull_StaysWellUnderMaxBump()
    {
        double bump = ReaderLayoutModel.ComputeOverscrollBump(pullDistance: 10, maxBump: 36);

        Assert.True(bump > 0);
        Assert.True(bump < 10);
    }

    [Fact]
    public void ComputeOverscrollBump_LargePull_ApproachesButNeverReachesMaxBump()
    {
        double bump = ReaderLayoutModel.ComputeOverscrollBump(pullDistance: 100_000, maxBump: 36);

        Assert.True(bump < 36);
        Assert.True(bump > 35.9);
    }

    [Fact]
    public void ComputeOverscrollBump_MonotonicallyIncreasesWithPullDistance()
    {
        double small = ReaderLayoutModel.ComputeOverscrollBump(pullDistance: 20, maxBump: 36);
        double large = ReaderLayoutModel.ComputeOverscrollBump(pullDistance: 200, maxBump: 36);

        Assert.True(large > small);
    }

    [Fact]
    public void ComputeSinglePageLayout_ReturnsOnePage_FillingViewport()
    {
        var pages = ReaderLayoutModel.ComputeSinglePageLayout(pageIndex: 3, new Size(800, 600));

        var page = Assert.Single(pages);
        Assert.Equal(3, page.Index);
        Assert.Equal(new Rect(0, 0, 800, 600), page.Rect);
    }

    [Fact]
    public void ComputeContinuousLayout_Vertical_FitsEachPageToViewportWidth()
    {
        var sizes = new[] { new Size(800, 1200), new Size(400, 400) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 1);

        Assert.Equal(2, pages.Count);
        Assert.Equal(400, pages[0].Rect.Width);
        Assert.Equal(600, pages[0].Rect.Height);
        Assert.Equal(400, pages[1].Rect.Width);
        Assert.Equal(400, pages[1].Rect.Height);
    }

    [Fact]
    public void ComputeContinuousLayout_Vertical_StacksPagesByCumulativeHeight()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300), new Size(400, 900) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 5);

        Assert.Equal(0, pages[0].Rect.Y);
        Assert.Equal(600, pages[1].Rect.Y);
        Assert.Equal(900, pages[2].Rect.Y);
    }

    [Fact]
    public void ComputeContinuousLayout_Vertical_ScrollOffsetShiftsRectsUpward()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 600) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 200, new Size(400, 300), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 5);

        var page0 = pages.Single(p => p.Index == 0);
        Assert.Equal(-200, page0.Rect.Y);
    }

    [Fact]
    public void ComputeContinuousLayout_Horizontal_FitsEachPageToViewportHeight_AndStacksByWidth()
    {
        var sizes = new[] { new Size(800, 400), new Size(400, 400) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(100, 200), ReaderLayoutModel.Axis.Horizontal, virtualizationRadius: 5);

        Assert.Equal(200, pages[0].Rect.Height);
        Assert.Equal(400, pages[0].Rect.Width);
        Assert.Equal(0, pages[0].Rect.X);
        Assert.Equal(400, pages[1].Rect.X);
        Assert.Equal(200, pages[1].Rect.Width);
    }

    [Fact]
    public void ComputeContinuousLayout_OnlyVisiblePagesPlusRadius_AreReturned()
    {
        var sizes = Enumerable.Range(0, 10).Select(_ => new Size(400, 100)).ToArray();

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 300, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 2);

        Assert.Equal(Enumerable.Range(1, 5), pages.Select(p => p.Index));
    }

    [Fact]
    public void ComputeContinuousLayout_VirtualizationWindow_ClampsAtStartAndEnd()
    {
        var sizes = Enumerable.Range(0, 4).Select(_ => new Size(400, 100)).ToArray();

        var atStart = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 2);
        Assert.Equal(new[] { 0, 1, 2 }, atStart.Select(p => p.Index));

        var atEnd = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 300, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 2);
        Assert.Equal(new[] { 1, 2, 3 }, atEnd.Select(p => p.Index));
    }

    [Fact]
    public void ComputeContinuousLayout_Zoom_ScalesCrossAxisSize()
    {
        var sizes = new[] { new Size(400, 600) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical, zoom: 2.0);

        var page = Assert.Single(pages);
        Assert.Equal(800, page.Rect.Width);
        Assert.Equal(1200, page.Rect.Height);
    }

    [Fact]
    public void ComputeContinuousLayout_ZoomedPage_IsCenteredByDefault()
    {
        var sizes = new[] { new Size(400, 600) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical, zoom: 2.0);

        Assert.Equal(-200, pages[0].Rect.X);
    }

    [Fact]
    public void ComputeContinuousLayout_CrossAxisPanOffset_ShiftsZoomedPageSideways()
    {
        var sizes = new[] { new Size(400, 600) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical, zoom: 2.0, crossAxisPanOffset: 50);

        Assert.Equal(-150, pages[0].Rect.X);
    }

    [Fact]
    public void ComputeContinuousLayout_DefaultZoomAndPan_MatchesUnzoomedBehavior()
    {
        var sizes = new[] { new Size(400, 600) };

        var withDefaults = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical);
        var explicitUnzoomed = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical, zoom: 1.0, crossAxisPanOffset: 0.0);

        Assert.Equal(explicitUnzoomed[0].Rect, withDefaults[0].Rect);
    }

    [Fact]
    public void ComputeContinuousLayout_EmptyPageList_ReturnsEmpty()
    {
        var pages = ReaderLayoutModel.ComputeContinuousLayout(Array.Empty<Size>(), 0, new Size(400, 600), ReaderLayoutModel.Axis.Vertical);
        Assert.Empty(pages);
    }

    [Fact]
    public void ComputeContinuousLayout_ScrollPastEveryPage_ReturnsEmpty()
    {
        var sizes = new[] { new Size(400, 100) };
        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 1000, new Size(400, 100), ReaderLayoutModel.Axis.Vertical);
        Assert.Empty(pages);
    }

    [Fact]
    public void ComputeContinuousLayout_MainAxisGap_InsertsSpaceBetweenPages()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 5, mainAxisGap: 20);

        Assert.Equal(0, pages[0].Rect.Y);
        Assert.Equal(620, pages[1].Rect.Y);
    }

    [Fact]
    public void ComputeContinuousLayout_ZeroGap_MatchesMergedWebtoonBehavior()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300) };

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 5, mainAxisGap: 0);

        Assert.Equal(600, pages[1].Rect.Y);
    }

    [Fact]
    public void ComputeContinuousLayout_ReverseMainAxis_StacksPageZeroAtTrailingEdge()
    {
        var sizes = new[] { new Size(200, 400), new Size(200, 400) };

        var forward = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(100, 400), ReaderLayoutModel.Axis.Horizontal, virtualizationRadius: 5);
        var reversed = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, new Size(100, 400), ReaderLayoutModel.Axis.Horizontal, virtualizationRadius: 5, reverseMainAxis: true);

        Assert.Equal(0, forward[0].Rect.X);

        Assert.Equal(-100, reversed[0].Rect.X);
        Assert.Equal(100, reversed[0].Rect.X + reversed[0].Rect.Width);
    }

    [Fact]
    public void ComputeTotalMainAxisSize_IncludesGapsBetweenPages_ButNotAfterLastPage()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300), new Size(400, 100) };

        double total = ReaderLayoutModel.ComputeTotalMainAxisSize(sizes, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, mainAxisGap: 20);

        Assert.Equal(1040, total);
    }

    [Fact]
    public void ComputeTotalMainAxisSize_SumsEveryPagesScaledMainAxisSize()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300) };

        double total = ReaderLayoutModel.ComputeTotalMainAxisSize(sizes, new Size(400, 100), ReaderLayoutModel.Axis.Vertical);

        Assert.Equal(900, total);
    }

    [Fact]
    public void ComputeTotalMainAxisSize_ScalesWithZoom()
    {
        var sizes = new[] { new Size(400, 600) };

        double total = ReaderLayoutModel.ComputeTotalMainAxisSize(sizes, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, zoom: 2.0);

        Assert.Equal(1200, total);
    }

    [Fact]
    public void NearestPageToViewportCenter_Vertical_PicksPageWhoseMidpointIsClosestToCenter()
    {
        var pages = new[]
        {
            new ReaderLayoutModel.LayoutPage(0, new Rect(0, 0, 400, 150)),
            new ReaderLayoutModel.LayoutPage(1, new Rect(0, 150, 400, 100)),
            new ReaderLayoutModel.LayoutPage(2, new Rect(0, 250, 400, 400)),
        };

        int nearest = ReaderLayoutModel.NearestPageToViewportCenter(pages, new Size(400, 400), ReaderLayoutModel.Axis.Vertical);

        Assert.Equal(1, nearest);
    }

    [Fact]
    public void NearestPageToViewportCenter_Horizontal_UsesXMidpoint()
    {
        var pages = new[]
        {
            new ReaderLayoutModel.LayoutPage(0, new Rect(0, 0, 50, 300)),
            new ReaderLayoutModel.LayoutPage(1, new Rect(50, 0, 200, 300)),
        };

        int nearest = ReaderLayoutModel.NearestPageToViewportCenter(pages, new Size(300, 300), ReaderLayoutModel.Axis.Horizontal);

        Assert.Equal(1, nearest);
    }

    [Fact]
    public void NearestPageToViewportCenter_EmptyList_ReturnsNegativeOne()
    {
        int nearest = ReaderLayoutModel.NearestPageToViewportCenter(Array.Empty<ReaderLayoutModel.LayoutPage>(), new Size(400, 400), ReaderLayoutModel.Axis.Vertical);
        Assert.Equal(-1, nearest);
    }

    [Fact]
    public void ComputeStackOffsetOfPage_ZeroForFirstPage()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300) };

        double offset = ReaderLayoutModel.ComputeStackOffsetOfPage(sizes, targetIndex: 0, new Size(400, 100), ReaderLayoutModel.Axis.Vertical);

        Assert.Equal(0, offset);
    }

    [Fact]
    public void ComputeStackOffsetOfPage_SumsEveryPageBeforeTarget_ExcludingTargetItself()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300), new Size(400, 900) };

        double offset = ReaderLayoutModel.ComputeStackOffsetOfPage(sizes, targetIndex: 2, new Size(400, 100), ReaderLayoutModel.Axis.Vertical);

        Assert.Equal(900, offset);
    }

    [Fact]
    public void ComputeStackOffsetOfPage_IncludesGapsBeforeTarget()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300) };

        double offset = ReaderLayoutModel.ComputeStackOffsetOfPage(sizes, targetIndex: 1, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, mainAxisGap: 20);

        Assert.Equal(620, offset);
    }

    [Fact]
    public void ComputeStackOffsetOfPage_ScalesWithZoom()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300) };

        double offset = ReaderLayoutModel.ComputeStackOffsetOfPage(sizes, targetIndex: 1, new Size(400, 100), ReaderLayoutModel.Axis.Vertical, zoom: 2.0);

        Assert.Equal(1200, offset);
    }

    [Fact]
    public void ComputeStackOffsetOfPage_MatchesComputeContinuousLayoutsOwnStackOffsets()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 300), new Size(400, 900) };
        var viewport = new Size(400, 100);

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 0, viewport, ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 5);

        for (int i = 0; i < sizes.Length; i++)
        {
            double offset = ReaderLayoutModel.ComputeStackOffsetOfPage(sizes, i, viewport, ReaderLayoutModel.Axis.Vertical);
            Assert.Equal(pages[i].Rect.Y, offset);
        }
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(0.5)]
    [InlineData(2.37)]
    public void ComputeStripBandRect_AdjacentBands_ShareAnExactBoundary_NoGapNoOverlap(double displayScaleHint)
    {
        var native = new Size(800, 24000);
        var stripRect = new Rect(0, 0, native.Width * displayScaleHint, native.Height * displayScaleHint);
        const int bandHeight = 4096;

        int bandCount = (int)Math.Ceiling(native.Height / bandHeight);
        Rect? previous = null;
        for (int b = 0; b < bandCount; b++)
        {
            var rect = ReaderLayoutModel.ComputeStripBandRect(stripRect, native, ReaderLayoutModel.Axis.Vertical, b, bandHeight);

            if (previous is { } prev)
            {
                Assert.Equal(prev.Bottom, rect.Top);
            }
            Assert.Equal(stripRect.X, rect.X);
            Assert.Equal(stripRect.Width, rect.Width);
            previous = rect;
        }

        Assert.Equal(stripRect.Bottom, previous!.Value.Bottom, precision: 9);
    }

    [Fact]
    public void ComputeStripBandRect_LastBand_ClippedToRemainingHeight()
    {
        var native = new Size(800, 10000);
        var stripRect = new Rect(0, 0, 800, 10000);
        const int bandHeight = 4096;

        var lastBand = ReaderLayoutModel.ComputeStripBandRect(stripRect, native, ReaderLayoutModel.Axis.Vertical, bandIndex: 2, bandHeight);

        Assert.Equal(8192, lastBand.Top);
        Assert.Equal(10000, lastBand.Bottom);
        Assert.Equal(1808, lastBand.Height);
    }

    [Fact]
    public void ComputeStripBandRect_HorizontalAxis_UsesWidthAsMainAxis()
    {
        var native = new Size(24000, 800);
        var stripRect = new Rect(0, 0, 12000, 400);
        const int bandHeight = 4096;

        var band0 = ReaderLayoutModel.ComputeStripBandRect(stripRect, native, ReaderLayoutModel.Axis.Horizontal, bandIndex: 0, bandHeight);

        Assert.Equal(0, band0.X);
        Assert.Equal(4096 * 0.5, band0.Width);
        Assert.Equal(stripRect.Y, band0.Y);
        Assert.Equal(stripRect.Height, band0.Height);
    }

    [Fact]
    public void ComputeStripBandRect_BandEntirelyPastNativeHeight_ReturnsDefault()
    {
        var native = new Size(800, 5000);
        var stripRect = new Rect(0, 0, 800, 5000);

        var band = ReaderLayoutModel.ComputeStripBandRect(stripRect, native, ReaderLayoutModel.Axis.Vertical, bandIndex: 5, bandHeightSourcePixels: 4096);

        Assert.Equal(default, band);
    }

    private static void AssertAnchorSurvivesZoom(
        Size[] sizes, double scrollOffset, double zoom, double crossPan, Size viewport,
        ReaderLayoutModel.Axis axis, Point anchor, double targetZoom, double mainAxisGap = 0, bool reverse = false)
    {
        var identityBefore = FindAnchorIdentity(sizes, scrollOffset, zoom, crossPan, viewport, axis, anchor, mainAxisGap, reverse);

        var (newScroll, newCrossPan) = ReaderLayoutModel.ComputeContinuousZoomAnchor(
            sizes, scrollOffset, zoom, crossPan, viewport, axis, anchor, targetZoom, mainAxisGap, reverse);

        var identityAfter = FindAnchorIdentity(sizes, newScroll, targetZoom, newCrossPan, viewport, axis, anchor, mainAxisGap, reverse);

        Assert.Equal(identityBefore.PageIndex, identityAfter.PageIndex);
        Assert.Equal(identityBefore.Fraction, identityAfter.Fraction, precision: 4);
        Assert.Equal(identityBefore.CrossFraction, identityAfter.CrossFraction, precision: 4);
    }

    private readonly record struct AnchorIdentity(int PageIndex, double Fraction, double CrossFraction);

    private static AnchorIdentity FindAnchorIdentity(
        Size[] sizes, double scrollOffset, double zoom, double crossPan, Size viewport,
        ReaderLayoutModel.Axis axis, Point anchor, double mainAxisGap, bool reverse)
    {
        var layout = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset, viewport, axis,
            virtualizationRadius: sizes.Length, zoom: zoom, crossAxisPanOffset: crossPan,
            mainAxisGap: mainAxisGap, reverseMainAxis: reverse);

        double viewportMainSize = axis == ReaderLayoutModel.Axis.Vertical ? viewport.Height : viewport.Width;
        double anchorMain = axis == ReaderLayoutModel.Axis.Vertical ? anchor.Y : anchor.X;
        double anchorCross = axis == ReaderLayoutModel.Axis.Vertical ? anchor.X : anchor.Y;

        double ToStackSpace(double viewportMainCoord) => reverse
            ? viewportMainSize + scrollOffset - viewportMainCoord
            : viewportMainCoord + scrollOffset;

        double s = ToStackSpace(anchorMain);

        int onPageIndex = -1;
        double onPageFraction = 0;
        double onPageCrossFraction = 0;
        int referencePageIndex = -1;
        double referenceStackEnd = 0;

        foreach (var page in layout)
        {
            double top = axis == ReaderLayoutModel.Axis.Vertical ? page.Rect.Top : page.Rect.Left;
            double bottom = axis == ReaderLayoutModel.Axis.Vertical ? page.Rect.Bottom : page.Rect.Right;
            double crossTop = axis == ReaderLayoutModel.Axis.Vertical ? page.Rect.Left : page.Rect.Top;
            double crossSize = axis == ReaderLayoutModel.Axis.Vertical ? page.Rect.Width : page.Rect.Height;
            double stackA = ToStackSpace(top);
            double stackB = ToStackSpace(bottom);
            double stackStart = Math.Min(stackA, stackB);
            double stackEnd = Math.Max(stackA, stackB);

            if (stackEnd > stackStart && s >= stackStart && s <= stackEnd)
            {
                onPageIndex = page.Index;
                onPageFraction = Math.Clamp((s - stackStart) / (stackEnd - stackStart), 0, 1);
                onPageCrossFraction = crossSize > 0 ? Math.Clamp((anchorCross - crossTop) / crossSize, 0, 1) : 0.5;
            }

            if (stackEnd <= s && (referencePageIndex < 0 || page.Index > referencePageIndex))
            {
                referencePageIndex = page.Index;
                referenceStackEnd = stackEnd;
            }
        }

        if (onPageIndex >= 0)
        {
            return new AnchorIdentity(onPageIndex, onPageFraction, onPageCrossFraction);
        }

        double pixelOffset = s - referenceStackEnd;
        return new AnchorIdentity(-2 - referencePageIndex, pixelOffset, 0);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_OnAPage_KeepsThePointVisuallyFixed()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 800), new Size(400, 500) };
        var viewport = new Size(400, 300);

        AssertAnchorSurvivesZoom(sizes, scrollOffset: 0, zoom: 1.0, crossPan: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchor: new Point(200, 150), targetZoom: 2.0);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_NearAPageBoundary_KeepsThePointVisuallyFixed()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 800) };
        var viewport = new Size(400, 300);

        AssertAnchorSurvivesZoom(sizes, scrollOffset: 590, zoom: 1.0, crossPan: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchor: new Point(200, 5), targetZoom: 1.5);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_InAGap_KeepsThePointVisuallyFixed_NotClampedToEdge()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 800) };
        var viewport = new Size(400, 300);
        const double gap = 20;

        AssertAnchorSurvivesZoom(sizes, scrollOffset: 590, zoom: 1.0, crossPan: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchor: new Point(200, 20), targetZoom: 2.5, mainAxisGap: gap);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_BeforeTheFirstPage_KeepsThePointVisuallyFixed()
    {
        var sizes = new[] { new Size(400, 600) };
        var viewport = new Size(400, 300);

        AssertAnchorSurvivesZoom(sizes, scrollOffset: -50, zoom: 1.0, crossPan: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchor: new Point(200, 10), targetZoom: 1.8);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_AfterTheLastPage_KeepsThePointVisuallyFixed()
    {
        var sizes = new[] { new Size(400, 200) };
        var viewport = new Size(400, 300);

        AssertAnchorSurvivesZoom(sizes, scrollOffset: 0, zoom: 1.0, crossPan: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchor: new Point(200, 250), targetZoom: 2.0);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_ReverseMainAxis_KeepsThePointVisuallyFixed()
    {
        var sizes = new[] { new Size(600, 400), new Size(800, 400), new Size(500, 400) };
        var viewport = new Size(300, 400);

        AssertAnchorSurvivesZoom(sizes, scrollOffset: 100, zoom: 1.0, crossPan: 0, viewport,
            ReaderLayoutModel.Axis.Horizontal, anchor: new Point(120, 200), targetZoom: 2.2, reverse: true);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_CrossAxisPan_KeepsThePointVisuallyFixed()
    {
        var sizes = new[] { new Size(400, 600) };
        var viewport = new Size(400, 300);

        AssertAnchorSurvivesZoom(sizes, scrollOffset: 0, zoom: 1.5, crossPan: 60, viewport,
            ReaderLayoutModel.Axis.Vertical, anchor: new Point(350, 100), targetZoom: 2.5);
    }

    [Fact]
    public void ComputeContinuousZoomAnchor_BoundaryFlip_NoDiscontinuity()
    {
        var sizes = new[] { new Size(400, 600), new Size(400, 800) };
        var viewport = new Size(400, 300);
        const double gap = 20;

        var (scrollJustBefore, _) = ReaderLayoutModel.ComputeContinuousZoomAnchor(
            sizes, currentScrollOffset: 590, currentZoom: 1.0, currentCrossAxisPanOffset: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchorPoint: new Point(200, 9.999), targetZoom: 2.0, mainAxisGap: gap);

        var (scrollJustAfter, _) = ReaderLayoutModel.ComputeContinuousZoomAnchor(
            sizes, currentScrollOffset: 590, currentZoom: 1.0, currentCrossAxisPanOffset: 0, viewport,
            ReaderLayoutModel.Axis.Vertical, anchorPoint: new Point(200, 10.001), targetZoom: 2.0, mainAxisGap: gap);

        Assert.True(Math.Abs(scrollJustAfter - scrollJustBefore) < 1.0,
            $"a 0.002px anchor difference produced a {Math.Abs(scrollJustAfter - scrollJustBefore):F3}px scroll discontinuity");
    }

    [Fact]
    public void ContinuousLayout_At25PercentZoom_KeepsTheVirtualizationWindowBounded()
    {
        var sizes = Enumerable.Range(0, 500).Select(_ => new Size(800, 1200)).ToList();

        var pages = ReaderLayoutModel.ComputeContinuousLayout(sizes, scrollOffset: 100_000, new Size(1000, 800), ReaderLayoutModel.Axis.Vertical, virtualizationRadius: 2, zoom: 0.25);

        Assert.InRange(pages.Count, 1, 20);
    }

    [Fact]
    public void PartGrid_BelowFit_IsASingleWholePage()
    {
        var grid = PagePartMath.ComputePartGrid(new Size(1000, 800), new PixelSize(800, 1200), 0.25);

        Assert.Equal((1, 1), grid);
    }
}
