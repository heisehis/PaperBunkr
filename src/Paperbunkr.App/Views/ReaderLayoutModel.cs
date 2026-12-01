using System;
using System.Collections.Generic;
using Avalonia;

namespace Paperbunkr.App.Views;

public static class ReaderLayoutModel
{
    public enum Axis
    {
        Vertical,
        Horizontal
    }

    public readonly record struct LayoutPage(int Index, Rect Rect);

    public static IReadOnlyList<LayoutPage> ComputeSinglePageLayout(int pageIndex, Size viewportSize)
        => new[] { new LayoutPage(pageIndex, new Rect(viewportSize)) };

    public static IReadOnlyList<LayoutPage> ComputeContinuousLayout(
        IReadOnlyList<Size> pageNativeSizes,
        double scrollOffset,
        Size viewportSize,
        Axis axis,
        int virtualizationRadius = 2,
        double zoom = 1.0,
        double crossAxisPanOffset = 0.0,
        double mainAxisGap = 0.0,
        bool reverseMainAxis = false)
    {
        int count = pageNativeSizes.Count;
        if (count == 0 || viewportSize.Width <= 0 || viewportSize.Height <= 0)
        {
            return Array.Empty<LayoutPage>();
        }

        double viewportCrossSize = axis == Axis.Vertical ? viewportSize.Width : viewportSize.Height;
        double crossAxisSize = viewportCrossSize * zoom;
        double crossAxisStart = ((viewportCrossSize - crossAxisSize) / 2) + crossAxisPanOffset;
        double viewportMainSize = axis == Axis.Vertical ? viewportSize.Height : viewportSize.Width;

        var mainSizes = new double[count];
        var stackOffsets = new double[count];
        double cumulative = 0;
        for (int i = 0; i < count; i++)
        {
            var native = pageNativeSizes[i];
            double nativeCross = axis == Axis.Vertical ? native.Width : native.Height;
            double nativeMain = axis == Axis.Vertical ? native.Height : native.Width;
            double scale = nativeCross > 0 ? crossAxisSize / nativeCross : 0;

            mainSizes[i] = nativeMain * scale;
            stackOffsets[i] = cumulative;
            cumulative += mainSizes[i] + mainAxisGap;
        }

        int firstVisible = -1;
        int lastVisible = -1;
        for (int i = 0; i < count; i++)
        {
            bool intersectsViewport = stackOffsets[i] + mainSizes[i] > scrollOffset && stackOffsets[i] < scrollOffset + viewportMainSize;
            if (!intersectsViewport)
            {
                continue;
            }

            if (firstVisible < 0)
            {
                firstVisible = i;
            }

            lastVisible = i;
        }

        if (firstVisible < 0)
        {
            return Array.Empty<LayoutPage>();
        }

        int windowStart = Math.Max(0, firstVisible - virtualizationRadius);
        int windowEnd = Math.Min(count - 1, lastVisible + virtualizationRadius);

        var result = new List<LayoutPage>(windowEnd - windowStart + 1);
        for (int i = windowStart; i <= windowEnd; i++)
        {
            double mainPosition = stackOffsets[i] - scrollOffset;
            if (reverseMainAxis)
            {
                mainPosition = viewportMainSize - mainPosition - mainSizes[i];
            }

            var rect = axis == Axis.Vertical
                ? new Rect(crossAxisStart, mainPosition, crossAxisSize, mainSizes[i])
                : new Rect(mainPosition, crossAxisStart, mainSizes[i], crossAxisSize);
            result.Add(new LayoutPage(i, rect));
        }

        return result;
    }

    public static double ComputeTotalMainAxisSize(IReadOnlyList<Size> pageNativeSizes, Size viewportSize, Axis axis, double zoom = 1.0, double mainAxisGap = 0.0)
    {
        double viewportCrossSize = axis == Axis.Vertical ? viewportSize.Width : viewportSize.Height;
        double crossAxisSize = viewportCrossSize * zoom;

        double total = 0;
        foreach (var native in pageNativeSizes)
        {
            double nativeCross = axis == Axis.Vertical ? native.Width : native.Height;
            double nativeMain = axis == Axis.Vertical ? native.Height : native.Width;
            double scale = nativeCross > 0 ? crossAxisSize / nativeCross : 0;
            total += nativeMain * scale + mainAxisGap;
        }

        return Math.Max(0, total - mainAxisGap);
    }

    public static int NearestPageToViewportCenter(IReadOnlyList<LayoutPage> pages, Size viewportSize, Axis axis)
    {
        if (pages.Count == 0)
        {
            return -1;
        }

        double viewportCenter = axis == Axis.Vertical ? viewportSize.Height / 2 : viewportSize.Width / 2;

        int nearestIndex = -1;
        double nearestDistance = double.PositiveInfinity;
        foreach (var page in pages)
        {
            double pageCenter = axis == Axis.Vertical
                ? page.Rect.Y + (page.Rect.Height / 2)
                : page.Rect.X + (page.Rect.Width / 2);
            double distance = Math.Abs(pageCenter - viewportCenter);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = page.Index;
            }
        }

        return nearestIndex;
    }

    public static double ComputeStackOffsetOfPage(IReadOnlyList<Size> pageNativeSizes, int targetIndex, Size viewportSize, Axis axis, double zoom = 1.0, double mainAxisGap = 0.0)
    {
        double viewportCrossSize = axis == Axis.Vertical ? viewportSize.Width : viewportSize.Height;
        double crossAxisSize = viewportCrossSize * zoom;

        double offset = 0;
        int count = Math.Min(targetIndex, pageNativeSizes.Count);
        for (int i = 0; i < count; i++)
        {
            var native = pageNativeSizes[i];
            double nativeCross = axis == Axis.Vertical ? native.Width : native.Height;
            double nativeMain = axis == Axis.Vertical ? native.Height : native.Width;
            double scale = nativeCross > 0 ? crossAxisSize / nativeCross : 0;
            offset += (nativeMain * scale) + mainAxisGap;
        }

        return offset;
    }

    public static double ComputeOverscrollBump(double pullDistance, double maxBump)
    {
        if (maxBump <= 0 || pullDistance <= 0)
        {
            return 0;
        }

        return maxBump * pullDistance / (pullDistance + maxBump);
    }

    public static Rect ComputeStripBandRect(Rect stripRect, Size nativeSize, Axis axis, int bandIndex, int bandHeightSourcePixels)
    {
        double nativeMain = axis == Axis.Vertical ? nativeSize.Height : nativeSize.Width;
        double displayMain = axis == Axis.Vertical ? stripRect.Height : stripRect.Width;
        if (nativeMain <= 0 || bandHeightSourcePixels <= 0 || bandIndex < 0)
        {
            return default;
        }

        double scale = displayMain / nativeMain;
        double bandStartSource = bandIndex * (double)bandHeightSourcePixels;
        double bandEndSource = Math.Min(bandStartSource + bandHeightSourcePixels, nativeMain);
        if (bandEndSource <= bandStartSource)
        {
            return default;
        }

        double mainStart = (axis == Axis.Vertical ? stripRect.Top : stripRect.Left) + (bandStartSource * scale);
        double mainSize = (bandEndSource - bandStartSource) * scale;

        return axis == Axis.Vertical
            ? new Rect(stripRect.X, mainStart, stripRect.Width, mainSize)
            : new Rect(mainStart, stripRect.Y, mainSize, stripRect.Height);
    }

    public static (double ScrollOffset, double CrossAxisPanOffset) ComputeContinuousZoomAnchor(
        IReadOnlyList<Size> pageNativeSizes,
        double currentScrollOffset,
        double currentZoom,
        double currentCrossAxisPanOffset,
        Size viewportSize,
        Axis axis,
        Point anchorPoint,
        double targetZoom,
        double mainAxisGap = 0.0,
        bool reverseMainAxis = false)
    {
        var identity = FindContinuousZoomAnchorIdentity(pageNativeSizes, currentScrollOffset, currentZoom,
            currentCrossAxisPanOffset, viewportSize, axis, anchorPoint, mainAxisGap, reverseMainAxis);
        return ResolveContinuousZoomAnchor(identity, pageNativeSizes, viewportSize, axis, anchorPoint, targetZoom, mainAxisGap, reverseMainAxis);
    }

    public readonly record struct ContinuousZoomAnchorIdentity(int PageIndex, bool OnPage, double MainOffset, double CrossFraction);

    public static ContinuousZoomAnchorIdentity FindContinuousZoomAnchorIdentity(
        IReadOnlyList<Size> pageNativeSizes,
        double currentScrollOffset,
        double currentZoom,
        double currentCrossAxisPanOffset,
        Size viewportSize,
        Axis axis,
        Point anchorPoint,
        double mainAxisGap = 0.0,
        bool reverseMainAxis = false)
    {
        double viewportMainSize = axis == Axis.Vertical ? viewportSize.Height : viewportSize.Width;
        double anchorMain = axis == Axis.Vertical ? anchorPoint.Y : anchorPoint.X;

        double ToStackSpace(double viewportMainCoord) => reverseMainAxis
            ? viewportMainSize + currentScrollOffset - viewportMainCoord
            : viewportMainCoord + currentScrollOffset;

        var currentLayout = ComputeContinuousLayout(pageNativeSizes, currentScrollOffset, viewportSize, axis,
            virtualizationRadius: pageNativeSizes.Count, zoom: currentZoom, crossAxisPanOffset: currentCrossAxisPanOffset,
            mainAxisGap: mainAxisGap, reverseMainAxis: reverseMainAxis);

        double s = ToStackSpace(anchorMain);

        int onPageIndex = -1;
        double onPageFraction = 0;
        int referencePageIndex = -1;
        double referenceStackEnd = 0;

        foreach (var page in currentLayout)
        {
            double top = axis == Axis.Vertical ? page.Rect.Top : page.Rect.Left;
            double bottom = axis == Axis.Vertical ? page.Rect.Bottom : page.Rect.Right;
            double stackA = ToStackSpace(top);
            double stackB = ToStackSpace(bottom);
            double stackStart = Math.Min(stackA, stackB);
            double stackEnd = Math.Max(stackA, stackB);

            if (stackEnd > stackStart && s >= stackStart && s <= stackEnd)
            {
                onPageIndex = page.Index;
                onPageFraction = Math.Clamp((s - stackStart) / (stackEnd - stackStart), 0, 1);
            }

            if (stackEnd <= s && (referencePageIndex < 0 || page.Index > referencePageIndex))
            {
                referencePageIndex = page.Index;
                referenceStackEnd = stackEnd;
            }
        }

        double crossFraction = ComputeCrossAxisFraction(viewportSize, axis, anchorPoint, currentZoom, currentCrossAxisPanOffset);

        if (onPageIndex >= 0)
        {
            return new ContinuousZoomAnchorIdentity(onPageIndex, OnPage: true, onPageFraction, crossFraction);
        }

        double pixelOffset = s - referenceStackEnd;
        return new ContinuousZoomAnchorIdentity(referencePageIndex, OnPage: false, pixelOffset, crossFraction);
    }

    public static (double ScrollOffset, double CrossAxisPanOffset) ResolveContinuousZoomAnchor(
        ContinuousZoomAnchorIdentity identity,
        IReadOnlyList<Size> pageNativeSizes,
        Size viewportSize,
        Axis axis,
        Point targetViewportPoint,
        double targetZoom,
        double mainAxisGap = 0.0,
        bool reverseMainAxis = false)
    {
        double viewportMainSize = axis == Axis.Vertical ? viewportSize.Height : viewportSize.Width;
        double targetMain = axis == Axis.Vertical ? targetViewportPoint.Y : targetViewportPoint.X;

        double newStackPos;
        if (identity.OnPage)
        {
            double newPageMainSize = PageMainSizeAtZoom(pageNativeSizes[identity.PageIndex], viewportSize, axis, targetZoom);
            newStackPos = ComputeStackOffsetOfPage(pageNativeSizes, identity.PageIndex, viewportSize, axis, targetZoom, mainAxisGap) + (identity.MainOffset * newPageMainSize);
        }
        else
        {
            double referenceStackPosNew = identity.PageIndex < 0
                ? 0
                : ComputeStackOffsetOfPage(pageNativeSizes, identity.PageIndex + 1, viewportSize, axis, targetZoom, mainAxisGap) - mainAxisGap;
            newStackPos = referenceStackPosNew + identity.MainOffset;
        }

        double newScrollOffset = reverseMainAxis
            ? targetMain - viewportMainSize + newStackPos
            : newStackPos - targetMain;

        double viewportCrossSize = axis == Axis.Vertical ? viewportSize.Width : viewportSize.Height;
        double targetCross = axis == Axis.Vertical ? targetViewportPoint.X : targetViewportPoint.Y;
        double crossAxisSize = viewportCrossSize * targetZoom;
        double newCrossAxisPanOffset = targetCross - (identity.CrossFraction * crossAxisSize) - ((viewportCrossSize - crossAxisSize) / 2);

        return (newScrollOffset, newCrossAxisPanOffset);
    }

    private static double ComputeCrossAxisFraction(Size viewportSize, Axis axis, Point anchorPoint, double zoom, double crossAxisPanOffset)
    {
        double viewportCrossSize = axis == Axis.Vertical ? viewportSize.Width : viewportSize.Height;
        double anchorCross = axis == Axis.Vertical ? anchorPoint.X : anchorPoint.Y;
        double crossAxisSize = viewportCrossSize * zoom;
        double crossAxisStart = ((viewportCrossSize - crossAxisSize) / 2) + crossAxisPanOffset;
        return crossAxisSize > 0 ? Math.Clamp((anchorCross - crossAxisStart) / crossAxisSize, 0, 1) : 0.5;
    }

    private static double PageMainSizeAtZoom(Size nativeSize, Size viewportSize, Axis axis, double zoom)
    {
        double viewportCrossSize = axis == Axis.Vertical ? viewportSize.Width : viewportSize.Height;
        double crossAxisSize = viewportCrossSize * zoom;
        double nativeCross = axis == Axis.Vertical ? nativeSize.Width : nativeSize.Height;
        double nativeMain = axis == Axis.Vertical ? nativeSize.Height : nativeSize.Width;
        double scale = nativeCross > 0 ? crossAxisSize / nativeCross : 0;
        return nativeMain * scale;
    }
}
