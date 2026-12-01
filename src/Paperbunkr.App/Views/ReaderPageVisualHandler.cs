using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.Composition;
using Avalonia.Skia;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using SkiaSharp;

namespace Paperbunkr.App.Views;

internal sealed record ReaderPageVisualData(
    Rect Bounds,
    Bitmap? Bitmap,
    bool HighQuality,
    double Zoom,
    double PanOffsetX,
    double PanOffsetY,
    ImageFitMode FitMode,
    bool FitOnlyIfOversized,
    int RotationDegrees,
    Bitmap? SecondaryBitmap = null,
    bool IsRightToLeft = false,
    bool ShowShadow = false,
    ReaderPageFrameStyle FrameStyle = ReaderPageFrameStyle.None,
    Color FrameColor = default,
    bool BookLook = false,
    double BookProgress = 0);

internal readonly record struct ContinuousPageEntry(Rect Rect, Bitmap? Bitmap, IReadOnlyList<StripBandSlot>? Bands = null);

internal readonly record struct StripBandSlot(Rect Rect, Bitmap? Bitmap);

internal sealed record ReaderContinuousVisualData(Size Bounds, IReadOnlyList<ContinuousPageEntry> Pages, bool HighQuality,
    ReaderPageFrameStyle FrameStyle = ReaderPageFrameStyle.None, Color FrameColor = default);

internal enum PageTransitionDirection
{
    Left,
    Right,
    Up,
    Down
}

internal sealed record ReaderPageTransitionData(
    Rect Bounds,
    Bitmap? OldBitmap,
    Bitmap? NewBitmap,
    bool HighQuality,
    double Zoom,
    double PanOffsetX,
    double PanOffsetY,
    ImageFitMode FitMode,
    bool FitOnlyIfOversized,
    int RotationDegrees,
    Data.Entities.PageTransitionStyle Style,
    TimeSpan Duration,
    PageTransitionDirection Direction,
    Bitmap? OldSecondaryBitmap = null,
    Bitmap? NewSecondaryBitmap = null,
    bool IsRightToLeft = false,
    bool OldIsRightToLeft = false,
    bool BookLook = false,
    double BookProgress = 0);

internal sealed record AdjustmentVisualData(double Brightness, double Contrast, double Saturation, double Gamma, double Warmth = 0, int Sharpen = 0)
{
    public static readonly AdjustmentVisualData None = new(0, 0, 0, 0, 0, 0);
}

public sealed class ReaderPageVisualHandler : CompositionCustomVisualHandler
{
    private ReaderPageVisualData? _pagedData;
    private ReaderContinuousVisualData? _continuousData;
    private AdjustmentVisualData _adjustmentData = AdjustmentVisualData.None;

    private ReaderPageTransitionData? _transitionData;

    private TimeSpan? _transitionStart;

    private SKImage? _transitionOldImage;
    private SKImage? _transitionNewImage;

    private SKImage? _transitionOldSecondaryImage;
    private SKImage? _transitionNewSecondaryImage;

    private void DisposeTransitionImages()
    {
        _transitionOldImage?.Dispose();
        _transitionNewImage?.Dispose();
        _transitionOldSecondaryImage?.Dispose();
        _transitionNewSecondaryImage?.Dispose();
        _transitionOldImage = null;
        _transitionNewImage = null;
        _transitionOldSecondaryImage = null;
        _transitionNewSecondaryImage = null;
    }

    private SKColorFilter? _cachedColorFilter;
    private AdjustmentVisualData? _cachedFor;

    private SKImageFilter? _sharpenFilter;
    private int _sharpenFilterLevel;

    private void RefreshSharpenFilter()
    {
        int level = Math.Clamp(_adjustmentData.Sharpen, 0, ImageAdjustmentMath.MaxSharpen);
        if (level == _sharpenFilterLevel)
        {
            return;
        }

        _sharpenFilterLevel = level;
        _sharpenFilter = level == 0
            ? null
            : SKImageFilter.CreateMatrixConvolution(new SKSizeI(3, 3), ImageAdjustmentMath.CreateSharpenKernel(level), 1f, 0f, new SKPointI(1, 1), SKShaderTileMode.Clamp, convolveAlpha: false);
    }

    private bool NeedsPaint(SKColorFilter? colorFilter) => colorFilter is not null || _sharpenFilter is not null;

    internal static SKSamplingOptions SamplingFor(bool highQuality, double drawWidth, double sourceWidth)
    {
        if (!highQuality)
        {
            return new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);
        }

        return drawWidth < sourceWidth
            ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
            : new SKSamplingOptions(SKCubicResampler.Mitchell);
    }

    private readonly Dictionary<Bitmap, (PixelSize Size, Bitmap Scaled)> _continuousScaledCache = new();

    private readonly Dictionary<Bitmap, SKImage> _skImageCache = new();

    private SKImage GetOrCreateSkImage(Bitmap source)
    {
        if (_skImageCache.TryGetValue(source, out var cached))
        {
            return cached;
        }

        var image = SkiaBitmapConverter.ShareSkImage(source);
        _skImageCache[source] = image;
        return image;
    }

    private static SKImage? SafeToSkImage(Bitmap bitmap)
    {
        try
        {
            return SkiaBitmapConverter.ShareSkImage(bitmap);
        }
        catch
        {
            return null;
        }
    }

    private void DisposeContinuousScaledCache(ReaderPageVisualData? keepFor = null)
    {
        foreach (var cached in _continuousScaledCache.Values)
        {
            cached.Scaled.Dispose();
        }

        _continuousScaledCache.Clear();

        foreach (var (bmp, image) in _skImageCache)
        {
            if (keepFor is { } k && (ReferenceEquals(bmp, k.Bitmap) || ReferenceEquals(bmp, k.SecondaryBitmap)))
            {
                continue;
            }
            image.Dispose();
            _skImageCacheEvicted.Add(bmp);
        }

        foreach (var bmp in _skImageCacheEvicted)
        {
            _skImageCache.Remove(bmp);
        }
        _skImageCacheEvicted.Clear();
    }

    private readonly List<Bitmap> _skImageCacheEvicted = new();

    public override void OnMessage(object message)
    {
        switch (message)
        {
            case ReaderPageVisualData paged:
            {
                bool sameBitmaps = _pagedData is { } prev
                    && ReferenceEquals(prev.Bitmap, paged.Bitmap)
                    && ReferenceEquals(prev.SecondaryBitmap, paged.SecondaryBitmap);
                _pagedData = paged;
                _continuousData = null;
                _transitionData = null;
                _transitionStart = null;
                DisposeTransitionImages();
                DisposeContinuousScaledCache(sameBitmaps ? paged : null);
                Invalidate();
                break;
            }
            case ReaderContinuousVisualData continuous:
                _continuousData = continuous;
                _pagedData = null;
                _transitionData = null;
                _transitionStart = null;
                DisposeTransitionImages();
                Invalidate();
                break;
            case ReaderPageTransitionData transition:
                DisposeTransitionImages();
                DisposeContinuousScaledCache();
                _transitionData = transition;
                _continuousData = null;
                _transitionStart = CompositionNow;

                _transitionOldImage = transition.OldBitmap is { } oldBitmap ? SafeToSkImage(oldBitmap) : null;
                _transitionNewImage = transition.NewBitmap is { } newBitmap ? SafeToSkImage(newBitmap) : null;
                _transitionOldSecondaryImage = transition.OldSecondaryBitmap is { } oldSecondary ? SafeToSkImage(oldSecondary) : null;
                _transitionNewSecondaryImage = transition.NewSecondaryBitmap is { } newSecondary ? SafeToSkImage(newSecondary) : null;

                RegisterForNextAnimationFrameUpdate();
                Invalidate();
                break;
            case AdjustmentVisualData adjustment:
                _adjustmentData = adjustment;
                Invalidate();
                break;
        }
    }

    public override void OnAnimationFrameUpdate()
    {
        if (_transitionData is null && _continuousReveals.Count > 0)
        {
            Invalidate();
            return;
        }

        if (_transitionData is not { } data || _transitionStart is null)
        {
            return;
        }

        if (ComputeTransitionProgress() < 1)
        {
            Invalidate();
            RegisterForNextAnimationFrameUpdate();
            return;
        }

        _pagedData = new ReaderPageVisualData(data.Bounds, data.NewBitmap, data.HighQuality, data.Zoom,
            data.PanOffsetX, data.PanOffsetY, data.FitMode, data.FitOnlyIfOversized, data.RotationDegrees,
            data.NewSecondaryBitmap, data.IsRightToLeft);
        _transitionData = null;
        _transitionStart = null;
        DisposeTransitionImages();
        Invalidate();
    }

    private double ComputeTransitionProgress()
    {
        if (_transitionData is not { } data || _transitionStart is null || data.Duration <= TimeSpan.Zero)
        {
            return 1;
        }

        double elapsedMs = (CompositionNow - _transitionStart.Value).TotalMilliseconds;
        return Math.Clamp(elapsedMs / data.Duration.TotalMilliseconds, 0, 1);
    }

    public override Rect GetRenderBounds() => _transitionData?.Bounds ?? _pagedData?.Bounds ?? (_continuousData is { } c ? new Rect(c.Bounds) : new Rect(0, 0, EffectiveSize.X, EffectiveSize.Y));

    public override void OnRender(ImmediateDrawingContext context)
    {
        var frameSw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            RenderCore(context);
        }
        finally
        {
            frameSw.Stop();
            Services.Reader.ReaderPerfStats.Current.RecordComposeFrameMs(frameSw.Elapsed.TotalMilliseconds);
        }
    }

    private void RenderCore(ImmediateDrawingContext context)
    {
        var colorFilter = GetColorFilter();
        RefreshSharpenFilter();

        if (_pagedData is { ShowShadow: true } shadowSource)
        {
            DrawPagedShadowsOnly(context, shadowSource);
        }
        if (_pagedData is { FrameStyle: ReaderPageFrameStyle.PaperEdge } framedPage)
        {
            DrawPagedFramesOnly(context, framedPage);
        }
        if (_continuousData is { FrameStyle: ReaderPageFrameStyle.PaperEdge } framedContinuous)
        {
            DrawContinuousFramesOnly(context, framedContinuous);
        }
        if (_continuousData is { FrameStyle: ReaderPageFrameStyle.SoftShadow } shadowedContinuous)
        {
            foreach (var page in shadowedContinuous.Pages) DrawPageShadow(context, page.Rect);
        }

        bool needsLease = NeedsPaint(colorFilter) || _transitionData is not null || _continuousGaps.Count > 0 || _continuousReveals.Count > 0
            || _pagedData is { BookLook: true, SecondaryBitmap: not null };
        using ISkiaSharpApiLease? lease = needsLease && context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is { } leaseFeature
            ? leaseFeature.Lease()
            : null;

        if (_transitionData is { } transition)
        {
            RenderTransition(context, transition, ComputeTransitionProgress(), _transitionOldImage, _transitionNewImage,
                _transitionOldSecondaryImage, _transitionNewSecondaryImage, lease, colorFilter);
        }
        else if (_continuousData is { } continuous)
        {
            RenderContinuous(context, continuous, lease, colorFilter);
        }
        else if (_pagedData is { } paged)
        {
            RenderPaged(context, paged, lease, colorFilter);
        }
    }

    private SKColorFilter? GetColorFilter()
    {
        if (ImageAdjustmentMath.IsIdentity(_adjustmentData.Brightness, _adjustmentData.Contrast, _adjustmentData.Saturation, _adjustmentData.Gamma, _adjustmentData.Warmth))
        {
            _cachedColorFilter = null;
            _cachedFor = _adjustmentData;
            return null;
        }

        if (_cachedColorFilter is not null && _cachedFor == _adjustmentData)
        {
            return _cachedColorFilter;
        }

        var matrix = ImageAdjustmentMath.CreateColorMatrix(_adjustmentData.Brightness, _adjustmentData.Contrast, _adjustmentData.Saturation, _adjustmentData.Warmth);
        SKColorFilter colorFilter = SKColorFilter.CreateColorMatrix(matrix);

        if (_adjustmentData.Gamma != 0)
        {
            var gammaTable = ImageAdjustmentMath.CreateGammaTable(_adjustmentData.Gamma);
            var identityTable = ImageAdjustmentMath.CreateIdentityTable();
            SKColorFilter gammaFilter = SKColorFilter.CreateTable(identityTable, gammaTable, gammaTable, gammaTable);
            colorFilter = SKColorFilter.CreateCompose(gammaFilter, colorFilter);
        }

        _cachedColorFilter = colorFilter;
        _cachedFor = _adjustmentData;
        return colorFilter;
    }

    private readonly record struct PageDrawPlan(Rect DestRect, double CenterX, double CenterY);

    private static PageDrawPlan ComputeDrawPlan(Rect bounds, PixelSize pixelSize, double zoom, double panOffsetX, double panOffsetY, ImageFitMode fitMode, bool fitOnlyIfOversized, int rotationDegrees)
    {
        bool swapped = rotationDegrees is 90 or 270;
        var effectivePixelSize = swapped ? new PixelSize(pixelSize.Height, pixelSize.Width) : pixelSize;

        double scale = ZoomPanMath.ComputeBaseScale(bounds.Size, effectivePixelSize, fitMode, fitOnlyIfOversized) * zoom;
        var (panX, panY) = ZoomPanMath.ClampPan(bounds.Size, effectivePixelSize, zoom, panOffsetX, panOffsetY, fitMode, fitOnlyIfOversized);

        double centerX = bounds.X + (bounds.Width / 2) + panX;
        double centerY = bounds.Y + (bounds.Height / 2) + panY;

        double nativeWidth = pixelSize.Width * scale;
        double nativeHeight = pixelSize.Height * scale;
        var destRect = new Rect(centerX - (nativeWidth / 2), centerY - (nativeHeight / 2), nativeWidth, nativeHeight);

        return new PageDrawPlan(destRect, centerX, centerY);
    }

    private void DrawBitmap(ImmediateDrawingContext context, Bitmap bitmap, PixelSize pixelSize, PageDrawPlan plan, int rotationDegrees, bool highQuality, ISkiaSharpApiLease? lease, SKColorFilter? colorFilter, double alpha, SKImage? cachedImage = null, Func<Bitmap, SKImage>? skImageResolver = null)
    {
        if (lease is not null && (NeedsPaint(colorFilter) || alpha < 1.0 || cachedImage is not null || skImageResolver is not null))
        {
            bool ownsImage = cachedImage is null && skImageResolver is null;
            SKImage skImage = cachedImage ?? skImageResolver?.Invoke(bitmap) ?? SkiaBitmapConverter.ShareSkImage(bitmap);
            try
            {
                using var paint = new SKPaint { ColorFilter = colorFilter, ImageFilter = _sharpenFilter, IsAntialias = true, Color = new SKColor(255, 255, 255, (byte)(Math.Clamp(alpha, 0, 1) * 255)) };
                var sourceRect = new SKRect(0, 0, pixelSize.Width, pixelSize.Height);
                var destRectSk = new SKRect((float)plan.DestRect.X, (float)plan.DestRect.Y, (float)(plan.DestRect.X + plan.DestRect.Width), (float)(plan.DestRect.Y + plan.DestRect.Height));
                var sampling = SamplingFor(highQuality, plan.DestRect.Width, pixelSize.Width);

                if (rotationDegrees == 0)
                {
                    lease.SkCanvas.DrawImage(skImage, sourceRect, destRectSk, sampling, paint);
                    return;
                }

                int saveCount = lease.SkCanvas.Save();
                lease.SkCanvas.RotateDegrees(rotationDegrees, (float)plan.CenterX, (float)plan.CenterY);
                lease.SkCanvas.DrawImage(skImage, sourceRect, destRectSk, sampling, paint);
                lease.SkCanvas.RestoreToCount(saveCount);
                return;
            }
            finally
            {
                if (ownsImage)
                {
                    skImage.Dispose();
                }
            }
        }

        var targetSize = new PixelSize(Math.Max(1, (int)Math.Round(plan.DestRect.Width)), Math.Max(1, (int)Math.Round(plan.DestRect.Height)));
        var mode = highQuality ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.LowQuality;
        using var scaled = bitmap.CreateScaledBitmap(targetSize, mode);

        if (rotationDegrees == 0)
        {
            context.DrawBitmap(scaled, new Rect(0, 0, targetSize.Width, targetSize.Height), plan.DestRect);
            return;
        }

        double radians = rotationDegrees * Math.PI / 180;
        var rotateAroundCenter = Matrix.CreateTranslation(-plan.CenterX, -plan.CenterY) * Matrix.CreateRotation(radians) * Matrix.CreateTranslation(plan.CenterX, plan.CenterY);
        using (context.PushPostTransform(rotateAroundCenter))
        {
            context.DrawBitmap(scaled, new Rect(0, 0, targetSize.Width, targetSize.Height), plan.DestRect);
        }
    }

    private void RenderPaged(ImmediateDrawingContext context, ReaderPageVisualData data, ISkiaSharpApiLease? lease, SKColorFilter? colorFilter)
    {
        if (data.Bitmap is null || data.Bounds.Width <= 0 || data.Bounds.Height <= 0)
        {
            return;
        }

        if (data.SecondaryBitmap is null)
        {
            var pixelSize = data.Bitmap.PixelSize;
            var plan = ComputeDrawPlan(data.Bounds, pixelSize, data.Zoom, data.PanOffsetX, data.PanOffsetY, data.FitMode, data.FitOnlyIfOversized, data.RotationDegrees);

            DrawBitmap(context, data.Bitmap, pixelSize, plan, data.RotationDegrees, data.HighQuality, lease, colorFilter, alpha: 1.0,
                skImageResolver: NeedsPaint(colorFilter) ? GetOrCreateSkImage : null);
            return;
        }

        RenderSpread(context, data.Bounds, data.Bitmap, data.SecondaryBitmap, data.Zoom, data.PanOffsetX, data.PanOffsetY,
            data.FitMode, data.FitOnlyIfOversized, data.HighQuality, data.IsRightToLeft, lease, colorFilter, offset: default, alpha: 1.0,
            skImageResolver: NeedsPaint(colorFilter) ? GetOrCreateSkImage : null, bookLook: data.BookLook, bookProgress: data.BookProgress);
    }

    private static void DrawPagedShadowsOnly(ImmediateDrawingContext context, ReaderPageVisualData data)
    {
        if (data.Bitmap is null || data.Bounds.Width <= 0 || data.Bounds.Height <= 0)
        {
            return;
        }

        if (data.SecondaryBitmap is null)
        {
            var pixelSize = data.Bitmap.PixelSize;
            var plan = ComputeDrawPlan(data.Bounds, pixelSize, data.Zoom, data.PanOffsetX, data.PanOffsetY, data.FitMode, data.FitOnlyIfOversized, data.RotationDegrees);
            DrawPageShadow(context, plan.DestRect);
            return;
        }

        var primaryPixelSize = data.Bitmap.PixelSize;
        var secondaryPixelSize = data.SecondaryBitmap.PixelSize;
        var spreadSize = SpreadLayoutMath.ComputeCombinedSize(primaryPixelSize, secondaryPixelSize);
        var combinedPlan = ComputeDrawPlan(data.Bounds, spreadSize.Combined, data.Zoom, data.PanOffsetX, data.PanOffsetY, data.FitMode, data.FitOnlyIfOversized, rotationDegrees: 0);
        double primaryLeftFraction = data.IsRightToLeft ? 1 - spreadSize.LeftWidthFraction : spreadSize.LeftWidthFraction;
        var (left, right) = SpreadLayoutMath.SplitSpread(combinedPlan.DestRect, primaryLeftFraction);
        DrawPageShadow(context, left);
        DrawPageShadow(context, right);
    }

    private static void DrawPageFrame(ImmediateDrawingContext context, Rect rect, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0) return;
        context.DrawRectangle(null, new ImmutablePen(new ImmutableSolidColorBrush(color), 1.25), rect);
    }

    private static void DrawPagedFramesOnly(ImmediateDrawingContext context, ReaderPageVisualData data)
    {
        if (data.Bitmap is null || data.Bounds.Width <= 0 || data.Bounds.Height <= 0) return;
        if (data.SecondaryBitmap is null)
        {
            var plan = ComputeDrawPlan(data.Bounds, data.Bitmap.PixelSize, data.Zoom, data.PanOffsetX, data.PanOffsetY,
                data.FitMode, data.FitOnlyIfOversized, data.RotationDegrees);
            DrawPageFrame(context, plan.DestRect, data.FrameColor);
            return;
        }

        var spread = SpreadLayoutMath.ComputeCombinedSize(data.Bitmap.PixelSize, data.SecondaryBitmap.PixelSize);
        var combined = ComputeDrawPlan(data.Bounds, spread.Combined, data.Zoom, data.PanOffsetX, data.PanOffsetY,
            data.FitMode, data.FitOnlyIfOversized, rotationDegrees: 0).DestRect;
        double primaryLeftFraction = data.IsRightToLeft ? 1 - spread.LeftWidthFraction : spread.LeftWidthFraction;
        var (left, right) = SpreadLayoutMath.SplitSpread(combined, primaryLeftFraction);
        DrawPageFrame(context, left, data.FrameColor);
        DrawPageFrame(context, right, data.FrameColor);
    }

    private static void DrawContinuousFramesOnly(ImmediateDrawingContext context, ReaderContinuousVisualData data)
    {
        foreach (var page in data.Pages)
            DrawPageFrame(context, page.Rect, data.FrameColor);
    }

    private static void DrawPageShadow(ImmediateDrawingContext context, Rect rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        var shadow = new BoxShadow { OffsetX = 0, OffsetY = 6, Blur = 20, Color = Color.FromArgb(140, 0, 0, 0) };
        context.DrawRectangle(TransparentFillBrush, null, rect, 0, 0, new BoxShadows(shadow));
    }

    private static readonly ImmutableSolidColorBrush TransparentFillBrush = new(Colors.Transparent);

    private void RenderSpread(ImmediateDrawingContext context, Rect bounds, Bitmap primary, Bitmap secondary,
        double zoom, double panOffsetX, double panOffsetY, ImageFitMode fitMode, bool fitOnlyIfOversized, bool highQuality,
        bool isRightToLeft, ISkiaSharpApiLease? lease, SKColorFilter? colorFilter, Vector offset, double alpha,
        SKImage? primaryCachedImage = null, SKImage? secondaryCachedImage = null, Func<Bitmap, SKImage>? skImageResolver = null,
        bool bookLook = false, double bookProgress = 0)
    {
        if (alpha <= 0)
        {
            return;
        }

        var primaryPixelSize = primary.PixelSize;
        var secondaryPixelSize = secondary.PixelSize;
        var spreadSize = SpreadLayoutMath.ComputeCombinedSize(primaryPixelSize, secondaryPixelSize);

        var combinedPlan = ComputeDrawPlan(bounds, spreadSize.Combined, zoom, panOffsetX, panOffsetY, fitMode, fitOnlyIfOversized, rotationDegrees: 0);
        var shiftedDestRect = combinedPlan.DestRect.Translate(offset);

        double primaryLeftFraction = isRightToLeft ? 1 - spreadSize.LeftWidthFraction : spreadSize.LeftWidthFraction;
        var (left, right) = SpreadLayoutMath.SplitSpread(shiftedDestRect, primaryLeftFraction);
        var (primaryRect, secondaryRect) = isRightToLeft ? (right, left) : (left, right);
        var primaryPlan = new PageDrawPlan(primaryRect, primaryRect.Center.X, primaryRect.Center.Y);
        var secondaryPlan = new PageDrawPlan(secondaryRect, secondaryRect.Center.X, secondaryRect.Center.Y);

        DrawBitmap(context, primary, primaryPixelSize, primaryPlan, rotationDegrees: 0, highQuality, lease, colorFilter, alpha, primaryCachedImage, skImageResolver);
        DrawBitmap(context, secondary, secondaryPixelSize, secondaryPlan, rotationDegrees: 0, highQuality, lease, colorFilter, alpha, secondaryCachedImage, skImageResolver);

        if (bookLook && lease is not null)
        {
            DrawBookLook(lease.SkCanvas, left, right, bookProgress, isRightToLeft, alpha);
        }
    }

    internal static void DrawBookLook(SKCanvas canvas, Rect left, Rect right, double progress, bool isRightToLeft, double alpha = 1)
    {
        if (left.Width <= 0 || right.Width <= 0 || alpha <= 0)
        {
            return;
        }

        byte A(double a) => (byte)Math.Clamp(a * alpha * 255, 0, 255);

        void Bow(float edgeX, float innerX, Rect page, double strength)
        {
            using var shader = SKShader.CreateLinearGradient(new SKPoint(edgeX, 0), new SKPoint(innerX, 0),
                [new SKColor(0, 0, 0, A(strength)), new SKColor(0, 0, 0, A(strength * 0.35)), SKColors.Transparent], [0f, 0.35f, 1f], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true };
            canvas.DrawRect(new SKRect((float)Math.Min(edgeX, innerX), (float)page.Top, (float)Math.Max(edgeX, innerX), (float)page.Bottom), paint);
        }

        Bow((float)left.Right, (float)(left.Right - (left.Width * 0.09)), left, 0.42);
        Bow((float)right.Left, (float)(right.Left + (right.Width * 0.09)), right, 0.42);
        Bow((float)left.Left, (float)(left.Left + (left.Width * 0.035)), left, 0.16);
        Bow((float)right.Right, (float)(right.Right - (right.Width * 0.035)), right, 0.16);

        using (var outline = new SKPaint { Color = new SKColor(0, 0, 0, A(0.30)), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true })
        {
            canvas.DrawRect(new SKRect((float)left.Left + 0.5f, (float)left.Top + 0.5f, (float)left.Right - 0.5f, (float)left.Bottom - 0.5f), outline);
            canvas.DrawRect(new SKRect((float)right.Left + 0.5f, (float)right.Top + 0.5f, (float)right.Right - 0.5f, (float)right.Bottom - 0.5f), outline);
        }

        var (leftSheets, rightSheets) = PageStackSheets(progress, isRightToLeft);
        DrawStack(canvas, left, leftSheets, towardLeft: true, alpha);
        DrawStack(canvas, right, rightSheets, towardLeft: false, alpha);
    }

    internal static (int Left, int Right) PageStackSheets(double progress, bool isRightToLeft)
    {
        int read = 1 + (int)Math.Round(Math.Clamp(progress, 0, 1) * 5, MidpointRounding.AwayFromZero);
        int unread = 7 - read;
        return isRightToLeft ? (unread, read) : (read, unread);
    }

    private static void DrawStack(SKCanvas canvas, Rect page, int sheets, bool towardLeft, double alpha)
    {
        using var paper = new SKPaint { Color = new SKColor(232, 228, 218, (byte)(alpha * 255)), IsAntialias = true };
        using var line = new SKPaint { Color = new SKColor(150, 144, 132, (byte)(alpha * 200)), IsAntialias = true };
        for (int i = sheets; i >= 1; i--)
        {
            float x = towardLeft ? (float)(page.Left - (i * 1.6)) : (float)(page.Right + ((i - 1) * 1.6));
            float inset = (float)(i * 0.9);
            var rect = new SKRect(x, (float)page.Top + inset, x + 1.6f, (float)page.Bottom - inset);
            canvas.DrawRect(rect, paper);
            canvas.DrawRect(towardLeft ? new SKRect(rect.Left, rect.Top, rect.Left + 0.6f, rect.Bottom) : new SKRect(rect.Right - 0.6f, rect.Top, rect.Right, rect.Bottom), line);
        }
    }

    private void RenderTransition(ImmediateDrawingContext context, ReaderPageTransitionData data, double progress,
        SKImage? oldImage, SKImage? newImage, SKImage? oldSecondaryImage, SKImage? newSecondaryImage,
        ISkiaSharpApiLease? lease, SKColorFilter? colorFilter)
    {
        if (data.Bounds.Width <= 0 || data.Bounds.Height <= 0)
        {
            return;
        }

        if (RenderPhysicalTransition(context, data, progress, oldImage, newImage, oldSecondaryImage, newSecondaryImage, lease, colorFilter))
        {
            return;
        }

        if (data.Style == Data.Entities.PageTransitionStyle.Slide)
        {
            bool vertical = data.Direction is PageTransitionDirection.Up or PageTransitionDirection.Down;
            double extent = vertical ? data.Bounds.Height : data.Bounds.Width;
            var (outgoingOffset, incomingOffset) = PageTransitionMath.SlideOffset(data.Direction, progress, extent);
            Vector Slide(double o) => vertical ? new Vector(0, o) : new Vector(o, 0);
            DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, Slide(outgoingOffset), alpha: 1.0, lease, colorFilter);
            DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, Slide(incomingOffset), alpha: 1.0, lease, colorFilter);
            return;
        }

        var (outgoingAlpha, incomingAlpha) = PageTransitionMath.CrossfadeAlpha(progress);
        DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, offset: default, outgoingAlpha, lease, colorFilter);
        DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, offset: default, incomingAlpha, lease, colorFilter);
    }

    private bool RenderPhysicalTransition(ImmediateDrawingContext context, ReaderPageTransitionData data, double progress,
        SKImage? oldImage, SKImage? newImage, SKImage? oldSecondaryImage, SKImage? newSecondaryImage,
        ISkiaSharpApiLease? lease, SKColorFilter? colorFilter)
    {
        switch (data.Style)
        {
            case Data.Entities.PageTransitionStyle.Vertical:
            {
                var direction = PageTransitionMath.IsForwardReading(data.Direction, data.IsRightToLeft) ? PageTransitionDirection.Down : PageTransitionDirection.Up;
                var (outgoing, incoming) = PageTransitionMath.SlideOffset(direction, progress, data.Bounds.Height);
                DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, new Vector(0, outgoing), 1.0, lease, colorFilter);
                DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, new Vector(0, incoming), 1.0, lease, colorFilter);
                return true;
            }

            case Data.Entities.PageTransitionStyle.Book:
                RenderBook(context, data, progress, oldImage, newImage, oldSecondaryImage, newSecondaryImage, lease, colorFilter);
                return true;

            case Data.Entities.PageTransitionStyle.Curl when lease is not null && data.OldBitmap is not null && data.NewBitmap is not null
                                                             && data.OldSecondaryBitmap is not null && data.NewSecondaryBitmap is not null:
                RenderSpreadCurl(context, data, progress, oldImage, newImage, oldSecondaryImage, newSecondaryImage, lease, colorFilter);
                return true;

            case Data.Entities.PageTransitionStyle.Curl when lease is not null:
                RenderCurl(context, data, progress, oldImage, newImage, oldSecondaryImage, newSecondaryImage, lease, colorFilter);
                return true;

            default:
                return false;
        }
    }

    private void RenderBook(ImmediateDrawingContext context, ReaderPageTransitionData data, double progress,
        SKImage? oldImage, SKImage? newImage, SKImage? oldSecondaryImage, SKImage? newSecondaryImage,
        ISkiaSharpApiLease? lease, SKColorFilter? colorFilter)
    {
        bool vertical = data.Direction is PageTransitionDirection.Up or PageTransitionDirection.Down;
        double extent = vertical ? data.Bounds.Height : data.Bounds.Width;
        bool forward = PageTransitionMath.IsForwardReading(data.Direction, data.IsRightToLeft);
        var (newMoves, offset) = PageTransitionMath.BookOffset(data.Direction, forward, progress, extent);
        var shift = vertical ? new Vector(0, offset) : new Vector(offset, 0);

        if (newMoves)
        {
            DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, default, 1.0, lease, colorFilter);
        }
        else
        {
            DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, default, 1.0, lease, colorFilter);
        }

        var movingRect = (newMoves ? SideRect(data, data.NewBitmap, data.NewSecondaryBitmap) : SideRect(data, data.OldBitmap, data.OldSecondaryBitmap)).Translate(shift);

        if (lease is not null && movingRect.Width > 0)
        {
            double strength = Math.Sin(Math.PI * PageTransitionMath.Smooth(progress)) * 0.45;
            const float shadowSize = 28f;
            SKPoint from, to;
            SKRect band;
            if (vertical)
            {
                bool below = offset >= 0;
                float edge = (float)(below ? movingRect.Top : movingRect.Bottom);
                from = new SKPoint(0, edge);
                to = new SKPoint(0, below ? edge - shadowSize : edge + shadowSize);
                band = below ? new SKRect((float)movingRect.Left, edge - shadowSize, (float)movingRect.Right, edge) : new SKRect((float)movingRect.Left, edge, (float)movingRect.Right, edge + shadowSize);
            }
            else
            {
                bool right = offset >= 0;
                float edge = (float)(right ? movingRect.Left : movingRect.Right);
                from = new SKPoint(edge, 0);
                to = new SKPoint(right ? edge - shadowSize : edge + shadowSize, 0);
                band = right ? new SKRect(edge - shadowSize, (float)movingRect.Top, edge, (float)movingRect.Bottom) : new SKRect(edge, (float)movingRect.Top, edge + shadowSize, (float)movingRect.Bottom);
            }

            using var shader = SKShader.CreateLinearGradient(from, to,
                [new SKColor(0, 0, 0, (byte)(strength * 255)), SKColors.Transparent], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true };
            lease.SkCanvas.DrawRect(band, paint);
        }

        if (newMoves)
        {
            DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, shift, 1.0, lease, colorFilter);
        }
        else
        {
            DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, shift, 1.0, lease, colorFilter);
        }
    }

    private void RenderCurl(ImmediateDrawingContext context, ReaderPageTransitionData data, double progress,
        SKImage? oldImage, SKImage? newImage, SKImage? oldSecondaryImage, SKImage? newSecondaryImage,
        ISkiaSharpApiLease lease, SKColorFilter? colorFilter)
    {
        bool forward = PageTransitionMath.IsForwardReading(data.Direction, data.IsRightToLeft);
        double t = forward ? progress : 1 - progress;
        var canvas = lease.SkCanvas;

        void DrawTurning() => (forward ? (Action)(() => DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, default, 1.0, lease, colorFilter))
            : () => DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, default, 1.0, lease, colorFilter))();
        void DrawUnder() => (forward ? (Action)(() => DrawTransitionSide(context, data.NewBitmap, data.NewSecondaryBitmap, newImage, newSecondaryImage, data, data.IsRightToLeft, default, 1.0, lease, colorFilter))
            : () => DrawTransitionSide(context, data.OldBitmap, data.OldSecondaryBitmap, oldImage, oldSecondaryImage, data, data.OldIsRightToLeft, default, 1.0, lease, colorFilter))();

        var page = forward ? SideRect(data, data.OldBitmap, data.OldSecondaryBitmap) : SideRect(data, data.NewBitmap, data.NewSecondaryBitmap);
        var (on, normal, active) = PageTransitionMath.CurlFold(page, t, mirrored: data.IsRightToLeft);

        DrawUnder();
        if (!active || page.Width <= 0)
        {
            if (t < 0.5)
            {
                DrawTurning();
            }

            return;
        }

        var corners = PageTransitionMath.Corners(page);
        var unturned = PageTransitionMath.ClipToSide(corners, on, normal, normalSide: false);
        var turned = PageTransitionMath.ClipToSide(corners, on, normal, normalSide: true);
        var flap = turned.ConvertAll(p => PageTransitionMath.Reflect(p, on, normal));

        if (unturned.Count >= 3)
        {
            using var clip = ToPath(unturned);
            int save = canvas.Save();
            canvas.ClipPath(clip, antialias: true);
            DrawTurning();
            canvas.RestoreToCount(save);
        }

        double lift = Math.Sin(Math.PI * PageTransitionMath.Smooth(t));
        DrawCastShadow(canvas, turned, on, normal, lift, page);

        if (flap.Count >= 3)
        {
            using var flapPath = ToPath(flap);
            using (var shadow = new SKPaint { Color = new SKColor(0, 0, 0, (byte)(50 + (40 * lift))), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, (float)(4 + (6 * lift))) })
            {
                int save = canvas.Save();
                canvas.Translate((float)(-normal.X * 3), (float)(-normal.Y * 3 + 2));
                canvas.DrawPath(flapPath, shadow);
                canvas.RestoreToCount(save);
            }

            using (var paper = new SKPaint { Color = new SKColor(240, 236, 228), IsAntialias = true })
            {
                canvas.DrawPath(flapPath, paper);
            }

            DrawFlapCurvature(canvas, flapPath, on, normal, page.Width);
        }
    }


    private void RenderSpreadCurl(ImmediateDrawingContext context, ReaderPageTransitionData data, double progress,
        SKImage? oldImage, SKImage? newImage, SKImage? oldSecondaryImage, SKImage? newSecondaryImage,
        ISkiaSharpApiLease lease, SKColorFilter? colorFilter)
    {
        bool forward = PageTransitionMath.IsForwardReading(data.Direction, data.IsRightToLeft);
        double t = forward ? progress : 1 - progress;
        var canvas = lease.SkCanvas;

        var (aPrimary, aSecondary, aPrimaryImage, aSecondaryImage, aRtl) = forward
            ? (data.OldBitmap!, data.OldSecondaryBitmap!, oldImage, oldSecondaryImage, data.OldIsRightToLeft)
            : (data.NewBitmap!, data.NewSecondaryBitmap!, newImage, newSecondaryImage, data.IsRightToLeft);
        var (bPrimary, bSecondary, bPrimaryImage, bSecondaryImage, bRtl) = forward
            ? (data.NewBitmap!, data.NewSecondaryBitmap!, newImage, newSecondaryImage, data.IsRightToLeft)
            : (data.OldBitmap!, data.OldSecondaryBitmap!, oldImage, oldSecondaryImage, data.OldIsRightToLeft);

        var (aPrimaryRect, aSecondaryRect) = SpreadHalves(data, aPrimary, aSecondary, aRtl);
        var (bPrimaryRect, bSecondaryRect) = SpreadHalves(data, bPrimary, bSecondary, bRtl);

        void Draw(Bitmap bitmap, SKImage? image, Rect rect) =>
            DrawBitmap(context, bitmap, bitmap.PixelSize, new PageDrawPlan(rect, rect.Center.X, rect.Center.Y), rotationDegrees: 0,
                data.HighQuality, lease, colorFilter, 1.0, image);

        Draw(aPrimary, aPrimaryImage, aPrimaryRect);
        Draw(bSecondary, bSecondaryImage, bSecondaryRect);
        if (data.BookLook)
        {
            var (leftPage, rightPage) = aRtl ? (bSecondaryRect, aPrimaryRect) : (aPrimaryRect, bSecondaryRect);
            DrawBookLook(canvas, leftPage, rightPage, data.BookProgress, aRtl);
        }

        var leaf = aSecondaryRect;
        var (on, normal, active) = PageTransitionMath.CurlFold(leaf, t, mirrored: aRtl);
        if (!active || leaf.Width <= 0)
        {
            if (t < 0.5)
            {
                Draw(aSecondary, aSecondaryImage, leaf);
            }
            else
            {
                Draw(bPrimary, bPrimaryImage, bPrimaryRect);
            }

            return;
        }

        var corners = PageTransitionMath.Corners(leaf);
        var flat = PageTransitionMath.ClipToSide(corners, on, normal, normalSide: false);
        var turned = PageTransitionMath.ClipToSide(corners, on, normal, normalSide: true);
        var flap = turned.ConvertAll(p => PageTransitionMath.Reflect(p, on, normal));

        if (flat.Count >= 3)
        {
            using var clip = ToPath(flat);
            int save = canvas.Save();
            canvas.ClipPath(clip, antialias: true);
            Draw(aSecondary, aSecondaryImage, leaf);
            canvas.RestoreToCount(save);
        }

        double lift = Math.Sin(Math.PI * PageTransitionMath.Smooth(t));
        double spine = aRtl ? aPrimaryRect.Left : aPrimaryRect.Right;
        DrawSpineShadow(canvas, spine, aPrimaryRect.Union(bSecondaryRect), lift);
        DrawCastShadow(canvas, turned, on, normal, lift, leaf);

        if (flap.Count >= 3)
        {
            using var flapPath = ToPath(flap);
            using (var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 70), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6) })
            {
                int save = canvas.Save();
                canvas.Translate((float)(-normal.X * 3), (float)(-normal.Y * 3 + 2));
                canvas.DrawPath(flapPath, shadow);
                canvas.RestoreToCount(save);
            }

            int flapSave = canvas.Save();
            canvas.ClipPath(flapPath, antialias: true);
            using (var paper = new SKPaint { Color = new SKColor(236, 232, 223), IsAntialias = true })
            {
                canvas.DrawPath(flapPath, paper);
            }

            Draw(bPrimary, bPrimaryImage, bPrimaryRect);
            canvas.RestoreToCount(flapSave);
            DrawFlapCurvature(canvas, flapPath, on, normal, leaf.Width);
        }
    }

    private static (Rect Primary, Rect Secondary) SpreadHalves(ReaderPageTransitionData data, Bitmap primary, Bitmap secondary, bool isRightToLeft)
    {
        var spreadSize = SpreadLayoutMath.ComputeCombinedSize(primary.PixelSize, secondary.PixelSize);
        var combined = ComputeDrawPlan(data.Bounds, spreadSize.Combined, data.Zoom, data.PanOffsetX, data.PanOffsetY, data.FitMode,
            data.FitOnlyIfOversized, rotationDegrees: 0).DestRect;
        double primaryLeftFraction = isRightToLeft ? 1 - spreadSize.LeftWidthFraction : spreadSize.LeftWidthFraction;
        var (left, right) = SpreadLayoutMath.SplitSpread(combined, primaryLeftFraction);
        return isRightToLeft ? (right, left) : (left, right);
    }

    private static void DrawCastShadow(SKCanvas canvas, IReadOnlyList<Point> turned, Point on, Vector normal, double lift, Rect clipRect)
    {
        if (turned.Count < 3)
        {
            return;
        }

        using var clip = ToPath(turned);
        int save = canvas.Save();
        canvas.ClipPath(clip, antialias: true);
        double reach = 24 + (70 * lift);
        var from = new SKPoint((float)on.X, (float)on.Y);
        var to = new SKPoint((float)(on.X + (normal.X * reach)), (float)(on.Y + (normal.Y * reach)));
        using var shader = SKShader.CreateLinearGradient(from, to,
            [new SKColor(0, 0, 0, (byte)(70 + (90 * lift))), new SKColor(0, 0, 0, (byte)(25 + (30 * lift))), SKColors.Transparent], [0f, 0.4f, 1f], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(ToSk(clipRect), paint);
        canvas.RestoreToCount(save);
    }

    private static void DrawFlapCurvature(SKCanvas canvas, SKPath flapPath, Point on, Vector normal, double leafWidth)
    {
        int save = canvas.Save();
        canvas.ClipPath(flapPath, antialias: true);
        var from = new SKPoint((float)on.X, (float)on.Y);
        var to = new SKPoint((float)(on.X - (normal.X * leafWidth * 0.5)), (float)(on.Y - (normal.Y * leafWidth * 0.5)));
        using var shader = SKShader.CreateLinearGradient(from, to,
            [new SKColor(0, 0, 0, 95), new SKColor(255, 255, 255, 70), new SKColor(255, 255, 255, 0), new SKColor(0, 0, 0, 22)],
            [0f, 0.12f, 0.45f, 1f], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawPath(flapPath, paint);
        canvas.RestoreToCount(save);

        using var edge = new SKPaint { Color = new SKColor(255, 255, 255, 120), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true };
        canvas.DrawPath(flapPath, edge);
    }

    private static void DrawSpineShadow(SKCanvas canvas, double spineX, Rect span, double lift)
    {
        if (lift <= 0.01)
        {
            return;
        }

        float half = (float)(10 + (34 * lift));
        using var shader = SKShader.CreateLinearGradient(new SKPoint((float)spineX - half, 0), new SKPoint((float)spineX + half, 0),
            [SKColors.Transparent, new SKColor(0, 0, 0, (byte)(110 * lift)), SKColors.Transparent], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(new SKRect((float)spineX - half, (float)span.Top, (float)spineX + half, (float)span.Bottom), paint);
    }

    private static Rect SideRect(ReaderPageTransitionData data, Bitmap? primary, Bitmap? secondary)
    {
        if (primary is null)
        {
            return default;
        }

        var size = secondary is null ? primary.PixelSize : SpreadLayoutMath.ComputeCombinedSize(primary.PixelSize, secondary.PixelSize).Combined;
        return ComputeDrawPlan(data.Bounds, size, data.Zoom, data.PanOffsetX, data.PanOffsetY, data.FitMode, data.FitOnlyIfOversized,
            secondary is null ? data.RotationDegrees : 0).DestRect;
    }

    private static SKPath ToPath(IReadOnlyList<Point> polygon)
    {
        var path = new SKPath();
        path.MoveTo((float)polygon[0].X, (float)polygon[0].Y);
        for (int i = 1; i < polygon.Count; i++)
        {
            path.LineTo((float)polygon[i].X, (float)polygon[i].Y);
        }

        path.Close();
        return path;
    }

    private static SKRect ToSk(Rect r) => new((float)r.Left, (float)r.Top, (float)r.Right, (float)r.Bottom);

    private void DrawTransitionSide(ImmediateDrawingContext context, Bitmap? bitmap, Bitmap? secondaryBitmap,
        SKImage? cachedImage, SKImage? secondaryCachedImage, ReaderPageTransitionData data, bool isRightToLeft, Vector offset, double alpha,
        ISkiaSharpApiLease? lease, SKColorFilter? colorFilter)
    {
        if (bitmap is null || alpha <= 0)
        {
            return;
        }

        if (secondaryBitmap is null)
        {
            var pixelSize = bitmap.PixelSize;
            var plan = ComputeDrawPlan(data.Bounds, pixelSize, data.Zoom, data.PanOffsetX, data.PanOffsetY, data.FitMode, data.FitOnlyIfOversized, data.RotationDegrees);
            var offsetPlan = plan with { DestRect = plan.DestRect.Translate(offset), CenterX = plan.CenterX + offset.X, CenterY = plan.CenterY + offset.Y };
            DrawBitmap(context, bitmap, pixelSize, offsetPlan, data.RotationDegrees, data.HighQuality, lease, colorFilter, alpha, cachedImage);
            return;
        }

        RenderSpread(context, data.Bounds, bitmap, secondaryBitmap, data.Zoom, data.PanOffsetX, data.PanOffsetY,
            data.FitMode, data.FitOnlyIfOversized, data.HighQuality, isRightToLeft, lease, colorFilter, offset, alpha,
            primaryCachedImage: cachedImage, secondaryCachedImage: secondaryCachedImage,
            bookLook: data.BookLook, bookProgress: data.BookProgress);
    }

    private readonly HashSet<int> _continuousGaps = new();
    private readonly Dictionary<int, TimeSpan> _continuousReveals = new();
    private int _continuousPageCount = -1;

    private void RenderContinuous(ImmediateDrawingContext context, ReaderContinuousVisualData data, ISkiaSharpApiLease? lease, SKColorFilter? colorFilter)
    {
        var mode = data.HighQuality ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.LowQuality;
        var viewport = new Rect(data.Bounds);

        if (data.Pages.Count != _continuousPageCount)
        {
            _continuousPageCount = data.Pages.Count;
            _continuousGaps.Clear();
            _continuousReveals.Clear();
        }

        var revealFade = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Replace).Fade;
        for (int index = 0; index < data.Pages.Count; index++)
        {
            var entry = data.Pages[index];
            if (entry.Rect.Width <= 0 || entry.Rect.Height <= 0)
            {
                continue;
            }

            if (!entry.Rect.Intersects(viewport))
            {
                continue;
            }

            if (entry.Bands is { } bands)
            {
                foreach (var band in bands)
                {
                    if (band.Bitmap is null || band.Rect.Width <= 0 || band.Rect.Height <= 0 || !band.Rect.Intersects(viewport))
                    {
                        continue;
                    }
                    DrawOneContinuousBitmap(context, band.Bitmap, band.Rect, mode, lease, colorFilter);
                }
                continue;
            }

            if (entry.Bitmap is null)
            {
                if (revealFade > TimeSpan.Zero)
                {
                    _continuousGaps.Add(index);
                }

                continue;
            }

            double alpha = 1;
            if (_continuousGaps.Remove(index))
            {
                _continuousReveals[index] = CompositionNow;
            }

            if (_continuousReveals.TryGetValue(index, out var revealStart))
            {
                double t = revealFade > TimeSpan.Zero ? (CompositionNow - revealStart).TotalMilliseconds / revealFade.TotalMilliseconds : 1;
                if (t >= 1)
                {
                    _continuousReveals.Remove(index);
                }
                else
                {
                    alpha = 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
                }
            }

            DrawOneContinuousBitmap(context, entry.Bitmap, entry.Rect, mode, lease, colorFilter, alpha);
        }

        if (_continuousReveals.Count > 0)
        {
            RegisterForNextAnimationFrameUpdate();
        }

        EvictStaleContinuousScales(data.Pages);
    }

    private void DrawOneContinuousBitmap(ImmediateDrawingContext context, Bitmap bitmap, Rect rect, BitmapInterpolationMode mode, ISkiaSharpApiLease? lease, SKColorFilter? colorFilter, double alpha = 1)
    {
        if (lease is not null && (NeedsPaint(colorFilter) || alpha < 1))
        {
            var pixelSize = bitmap.PixelSize;
            var skImage = GetOrCreateSkImage(bitmap);
            using var paint = new SKPaint { ColorFilter = colorFilter, ImageFilter = _sharpenFilter, IsAntialias = true, Color = new SKColor(255, 255, 255, (byte)(Math.Clamp(alpha, 0, 1) * 255)) };
            var sourceRect = new SKRect(0, 0, pixelSize.Width, pixelSize.Height);
            var destRectSk = new SKRect((float)rect.X, (float)rect.Y, (float)(rect.X + rect.Width), (float)(rect.Y + rect.Height));
            lease.SkCanvas.DrawImage(skImage, sourceRect, destRectSk, SamplingFor(mode == BitmapInterpolationMode.HighQuality, rect.Width, pixelSize.Width), paint);
            return;
        }

        var drawBitmap = ResolveContinuousDrawBitmap(bitmap, rect, mode);
        context.DrawBitmap(drawBitmap, new Rect(drawBitmap.Size), rect);
    }

    private Bitmap ResolveContinuousDrawBitmap(Bitmap source, Rect destRect, BitmapInterpolationMode mode)
    {
        var native = source.PixelSize;
        int targetWidth = Math.Max(1, (int)Math.Round(destRect.Width));
        int targetHeight = Math.Max(1, (int)Math.Round(destRect.Height));

        if (targetWidth >= native.Width - 1 || targetHeight >= native.Height - 1)
        {
            if (_continuousScaledCache.Count != 0 && _continuousScaledCache.Remove(source, out var obsolete))
            {
                obsolete.Scaled.Dispose();
            }

            return source;
        }

        var target = new PixelSize(targetWidth, targetHeight);
        if (_continuousScaledCache.TryGetValue(source, out var cached))
        {
            if (cached.Size == target)
            {
                return cached.Scaled;
            }

            cached.Scaled.Dispose();
        }

        var scaled = source.CreateScaledBitmap(target, mode);
        _continuousScaledCache[source] = (target, scaled);
        return scaled;
    }

    private static bool IsBitmapLive(Bitmap bitmap, IReadOnlyList<ContinuousPageEntry> pages)
    {
        foreach (var entry in pages)
        {
            if (ReferenceEquals(entry.Bitmap, bitmap))
            {
                return true;
            }
            if (entry.Bands is { } bands)
            {
                foreach (var band in bands)
                {
                    if (ReferenceEquals(band.Bitmap, bitmap))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private void EvictStaleContinuousScales(IReadOnlyList<ContinuousPageEntry> pages)
    {
        if (_continuousScaledCache.Count == 0 && _skImageCache.Count == 0)
        {
            return;
        }

        List<Bitmap>? stale = null;
        foreach (var key in _continuousScaledCache.Keys)
        {
            if (!IsBitmapLive(key, pages))
            {
                (stale ??= new List<Bitmap>()).Add(key);
            }
        }

        if (_skImageCache.Count != 0)
        {
            foreach (var key in _skImageCache.Keys)
            {
                if (!IsBitmapLive(key, pages))
                {
                    (stale ??= new List<Bitmap>()).Add(key);
                }
            }
        }

        if (stale is null)
        {
            return;
        }

        foreach (var key in stale)
        {
            if (_continuousScaledCache.Remove(key, out var removed))
            {
                removed.Scaled.Dispose();
            }
            if (_skImageCache.Remove(key, out var removedImage))
            {
                removedImage.Dispose();
            }
        }
    }
}
