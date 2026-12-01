using System;
using Avalonia;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public static class ZoomPanMath
{
    public const double MinZoom = 0.25;

    public const double FitZoom = 1.0;

    public const double MaxZoom = 4.0;
    public const double DoubleClickZoom = 2.0;

    public const double SliderMin = -2.0;

    public const double SliderMax = 2.0;

    public static double ZoomToSlider(double zoom) => Math.Clamp(Math.Log2(Math.Max(zoom, MinZoom)), SliderMin, SliderMax);

    public static double SliderToZoom(double slider) => Math.Pow(2, Math.Clamp(slider, SliderMin, SliderMax));

    public const double KeyZoomFactor = 1.1;

    public static double WheelZoomFactor(double delta, double exponentPerNotch = 0.2) => Math.Exp(delta * exponentPerNotch);

    public static double ComputeBaseScale(Size canvasSize, PixelSize imagePixelSize, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        if (canvasSize.Width <= 0 || canvasSize.Height <= 0 || imagePixelSize.Width <= 0 || imagePixelSize.Height <= 0)
        {
            return 0;
        }

        double widthRatio = canvasSize.Width / imagePixelSize.Width;
        double heightRatio = canvasSize.Height / imagePixelSize.Height;
        bool widthFits = canvasSize.Width > imagePixelSize.Width;
        bool heightFits = canvasSize.Height > imagePixelSize.Height;

        return fitMode switch
        {
            ImageFitMode.Original => 1.0,
            ImageFitMode.FitWidth => fitOnlyIfOversized && widthFits ? 1.0 : widthRatio,
            ImageFitMode.FitHeight => fitOnlyIfOversized && heightFits ? 1.0 : heightRatio,
            ImageFitMode.BestFit => fitOnlyIfOversized && (widthFits || heightFits) ? 1.0 : Math.Max(widthRatio, heightRatio),
            ImageFitMode.Fit or _ => fitOnlyIfOversized && widthFits && heightFits ? 1.0 : Math.Min(widthRatio, heightRatio),
        };
    }

    public static double ClampZoom(double zoom, double maxZoom = MaxZoom, double minZoom = MinZoom) => Math.Clamp(zoom, minZoom, maxZoom);

    public static bool IsFit(double zoom) => Math.Abs(zoom - FitZoom) < 0.001;

    public static bool HasOverflow(Size canvasSize, PixelSize imagePixelSize, double zoom, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        double baseScale = ComputeBaseScale(canvasSize, imagePixelSize, fitMode, fitOnlyIfOversized);
        double displayedW = imagePixelSize.Width * baseScale * zoom;
        double displayedH = imagePixelSize.Height * baseScale * zoom;

        const double epsilon = 0.5;
        return displayedW > canvasSize.Width + epsilon || displayedH > canvasSize.Height + epsilon;
    }

    public static int ComposeRotationDegrees(int manualDegrees, bool autoRotate, PixelSize nativePixelSize)
    {
        int autoContribution = autoRotate && nativePixelSize.Width > nativePixelSize.Height ? -90 : 0;
        return ((manualDegrees + autoContribution) % 360 + 360) % 360;
    }

    public static (double X, double Y) ClampPan(Size canvasSize, PixelSize imagePixelSize, double zoom, double proposedX, double proposedY, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        double baseScale = ComputeBaseScale(canvasSize, imagePixelSize, fitMode, fitOnlyIfOversized);
        double displayedW = imagePixelSize.Width * baseScale * zoom;
        double displayedH = imagePixelSize.Height * baseScale * zoom;
        double maxPanX = Math.Max(0, (displayedW - canvasSize.Width) / 2);
        double maxPanY = Math.Max(0, (displayedH - canvasSize.Height) / 2);

        return (Math.Clamp(proposedX, -maxPanX, maxPanX), Math.Clamp(proposedY, -maxPanY, maxPanY));
    }

    public static (double X, double Y) PanToCenterOn(Size canvasSize, PixelSize imagePixelSize, double targetZoom, Point clickPoint, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        double baseScale = ComputeBaseScale(canvasSize, imagePixelSize, fitMode, fitOnlyIfOversized);
        double baseW = imagePixelSize.Width * baseScale;
        double baseH = imagePixelSize.Height * baseScale;
        double imageLeft = (canvasSize.Width - baseW) / 2;
        double imageTop = (canvasSize.Height - baseH) / 2;

        double fx = baseW > 0 ? Math.Clamp((clickPoint.X - imageLeft) / baseW, 0, 1) : 0.5;
        double fy = baseH > 0 ? Math.Clamp((clickPoint.Y - imageTop) / baseH, 0, 1) : 0.5;

        double displayedW = baseW * targetZoom;
        double displayedH = baseH * targetZoom;
        double panX = displayedW * (0.5 - fx);
        double panY = displayedH * (0.5 - fy);

        return ClampPan(canvasSize, imagePixelSize, targetZoom, panX, panY, fitMode, fitOnlyIfOversized);
    }

    public static (double X, double Y) PanToKeepPointFixed(Size canvasSize, PixelSize imagePixelSize, double currentZoom, Point currentPan, Point cursorPoint, double targetZoom, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        double baseScale = ComputeBaseScale(canvasSize, imagePixelSize, fitMode, fitOnlyIfOversized);
        double displayedW0 = imagePixelSize.Width * baseScale * currentZoom;
        double displayedH0 = imagePixelSize.Height * baseScale * currentZoom;
        double imageLeft0 = ((canvasSize.Width - displayedW0) / 2) + currentPan.X;
        double imageTop0 = ((canvasSize.Height - displayedH0) / 2) + currentPan.Y;

        double u = displayedW0 > 0 ? Math.Clamp((cursorPoint.X - imageLeft0) / displayedW0, 0, 1) : 0.5;
        double v = displayedH0 > 0 ? Math.Clamp((cursorPoint.Y - imageTop0) / displayedH0, 0, 1) : 0.5;

        double displayedW1 = imagePixelSize.Width * baseScale * targetZoom;
        double displayedH1 = imagePixelSize.Height * baseScale * targetZoom;
        double panX1 = cursorPoint.X - (u * displayedW1) - ((canvasSize.Width - displayedW1) / 2);
        double panY1 = cursorPoint.Y - (v * displayedH1) - ((canvasSize.Height - displayedH1) / 2);

        return ClampPan(canvasSize, imagePixelSize, targetZoom, panX1, panY1, fitMode, fitOnlyIfOversized);
    }
}
