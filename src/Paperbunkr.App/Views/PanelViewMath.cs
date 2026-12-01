using System;
using Avalonia;
using Paperbunkr.App.Services.Reader.Panels;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public static class PanelViewMath
{
    public const double Margin = 0.04;

    public static (double Zoom, double PanX, double PanY) ForPanel(PanelRect panel, PixelSize content, Size viewport, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        double baseScale = ZoomPanMath.ComputeBaseScale(viewport, content, fitMode, fitOnlyIfOversized);
        if (baseScale <= 0 || panel.Width <= 0 || panel.Height <= 0)
        {
            return (ZoomPanMath.FitZoom, 0, 0);
        }

        double panelW = panel.Width * content.Width * baseScale;
        double panelH = panel.Height * content.Height * baseScale;
        double room = 1 - (2 * Margin);
        double zoom = Math.Min(viewport.Width * room / panelW, viewport.Height * room / panelH);
        zoom = Math.Clamp(zoom, ZoomPanMath.FitZoom, ZoomPanMath.MaxZoom);

        double displayedW = content.Width * baseScale * zoom;
        double displayedH = content.Height * baseScale * zoom;
        double panX = displayedW * (0.5 - panel.CenterX);
        double panY = displayedH * (0.5 - panel.CenterY);
        var (x, y) = ZoomPanMath.ClampPan(viewport, content, zoom, panX, panY, fitMode, fitOnlyIfOversized);
        return (zoom, x, y);
    }

    private const double MinSliceViewport = 100;

    private const int MaxSlicesPerAxis = 200;

    public const double SliceOverlap = 0.1;

    public static System.Collections.Generic.IReadOnlyList<PanelRect> SplitOversized(System.Collections.Generic.IReadOnlyList<PanelRect> panels, PixelSize content, Size viewport, ImageFitMode fitMode, bool fitOnlyIfOversized, bool rightToLeft)
    {
        double baseScale = ZoomPanMath.ComputeBaseScale(viewport, content, fitMode, fitOnlyIfOversized);
        if (baseScale <= 0 || panels.Count == 0)
        {
            return panels;
        }

        var result = new System.Collections.Generic.List<PanelRect>(panels.Count);
        bool anySplit = false;
        foreach (var panel in panels)
        {
            int cols = SliceCount(panel.Width * content.Width * baseScale, viewport.Width);
            int rows = SliceCount(panel.Height * content.Height * baseScale, viewport.Height);
            if (cols == 1 && rows == 1)
            {
                result.Add(panel);
                continue;
            }

            anySplit = true;
            double sliceW = SliceSize(panel.Width, cols);
            double sliceH = SliceSize(panel.Height, rows);
            for (int row = 0; row < rows; row++)
            {
                double y = rows == 1 ? panel.Y : panel.Y + (row * (panel.Height - sliceH) / (rows - 1));
                for (int step = 0; step < cols; step++)
                {
                    int col = rightToLeft ? cols - 1 - step : step;
                    double x = cols == 1 ? panel.X : panel.X + (col * (panel.Width - sliceW) / (cols - 1));
                    result.Add(new PanelRect(x, y, sliceW, sliceH));
                }
            }
        }

        return anySplit ? result : panels;
    }

    private static int SliceCount(double size, double viewportSize)
    {
        if (size <= viewportSize * 1.03 || viewportSize < MinSliceViewport)
        {
            return 1;
        }

        double target = viewportSize * (1 - Margin);
        return Math.Clamp((int)Math.Ceiling(((size / target) - 1) / (1 - SliceOverlap)) + 1, 2, MaxSlicesPerAxis);
    }

    private static double SliceSize(double whole, int count) => count == 1 ? whole : whole / (1 + ((count - 1) * (1 - SliceOverlap)));

    public static PanelRect RotateRect(PanelRect r, int degrees) => (((degrees % 360) + 360) % 360) switch
    {
        90 => new PanelRect(1 - r.Y - r.Height, r.X, r.Height, r.Width),
        180 => new PanelRect(1 - r.X - r.Width, 1 - r.Y - r.Height, r.Width, r.Height),
        270 => new PanelRect(r.Y, 1 - r.X - r.Width, r.Height, r.Width),
        _ => r,
    };

    public static Point? PagePointAt(Point canvasPoint, Size viewport, PixelSize content, double zoom, double panX, double panY, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        double baseScale = ZoomPanMath.ComputeBaseScale(viewport, content, fitMode, fitOnlyIfOversized);
        double displayedW = content.Width * baseScale * zoom;
        double displayedH = content.Height * baseScale * zoom;
        if (displayedW <= 0 || displayedH <= 0)
        {
            return null;
        }

        double left = ((viewport.Width - displayedW) / 2) + panX;
        double top = ((viewport.Height - displayedH) / 2) + panY;
        double fx = (canvasPoint.X - left) / displayedW;
        double fy = (canvasPoint.Y - top) / displayedH;
        return fx is < 0 or > 1 || fy is < 0 or > 1 ? null : new Point(fx, fy);
    }

    public static int CurrentPanelIndex(System.Collections.Generic.IReadOnlyList<PanelRect> panels, Size viewport, PixelSize content, double zoom, double panX, double panY, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        if (panels.Count == 0)
        {
            return -1;
        }

        double baseScale = ZoomPanMath.ComputeBaseScale(viewport, content, fitMode, fitOnlyIfOversized);
        double displayedW = content.Width * baseScale * zoom;
        double displayedH = content.Height * baseScale * zoom;
        if (displayedW <= 0 || displayedH <= 0)
        {
            return 0;
        }

        double cx = 0.5 - (panX / displayedW);
        double cy = 0.5 - (panY / displayedH);
        return PanelStepper.IndexAt(panels, cx, cy);
    }
}
