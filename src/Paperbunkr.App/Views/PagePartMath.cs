using System;
using Avalonia;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

internal static class PagePartMath
{
    public static (int Cols, int Rows) ComputePartGrid(Size viewport, PixelSize content, double zoom, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        if (!ZoomPanMath.HasOverflow(viewport, content, zoom, fitMode, fitOnlyIfOversized))
        {
            return (1, 1);
        }

        double scale = ZoomPanMath.ComputeBaseScale(viewport, content, fitMode, fitOnlyIfOversized) * zoom;
        double displayedW = content.Width * scale;
        double displayedH = content.Height * scale;

        int cols = Math.Max(1, (int)Math.Ceiling(displayedW / viewport.Width));
        int rows = Math.Max(1, (int)Math.Ceiling(displayedH / viewport.Height));
        return (cols, rows);
    }

    public static int PartCount((int Cols, int Rows) grid) => grid.Cols * grid.Rows;

    private static Rect GetPartRect(int partIndex, (int Cols, int Rows) grid, Size viewport, PixelSize content, double scale, bool rightToLeft)
    {
        int row = partIndex / grid.Cols;
        int colInRow = partIndex % grid.Cols;
        int col = rightToLeft ? grid.Cols - 1 - colInRow : colInRow;

        double tileW = viewport.Width / scale;
        double tileH = viewport.Height / scale;

        double x = Math.Min(col * tileW, Math.Max(0, content.Width - tileW));
        double y = Math.Min(row * tileH, Math.Max(0, content.Height - tileH));
        double w = Math.Min(tileW, content.Width - x);
        double h = Math.Min(tileH, content.Height - y);
        return new Rect(x, y, w, h);
    }

    public static int FindNearestPart((int Cols, int Rows) grid, Size viewport, PixelSize content, double scale, double panX, double panY, bool rightToLeft)
    {
        int count = PartCount(grid);
        if (count <= 1)
        {
            return 0;
        }

        double displayedW = content.Width * scale;
        double displayedH = content.Height * scale;
        double contentLeft = (displayedW - viewport.Width) / 2 - panX;
        double contentTop = (displayedH - viewport.Height) / 2 - panY;
        double centerX = (contentLeft + viewport.Width / 2) / scale;
        double centerY = (contentTop + viewport.Height / 2) / scale;

        int best = 0;
        double bestDistanceSq = double.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var rect = GetPartRect(i, grid, viewport, content, scale, rightToLeft);
            double cx = rect.X + rect.Width / 2;
            double cy = rect.Y + rect.Height / 2;
            double dx = cx - centerX;
            double dy = cy - centerY;
            double distanceSq = dx * dx + dy * dy;
            if (distanceSq < bestDistanceSq)
            {
                bestDistanceSq = distanceSq;
                best = i;
            }
        }

        return best;
    }

    public static (double X, double Y) PanForPart(int partIndex, (int Cols, int Rows) grid, Size viewport, PixelSize content, double scale, double zoom, bool rightToLeft, ImageFitMode fitMode = ImageFitMode.Fit, bool fitOnlyIfOversized = false)
    {
        var rect = GetPartRect(partIndex, grid, viewport, content, scale, rightToLeft);
        double cellCenterX = rect.X + rect.Width / 2;
        double cellCenterY = rect.Y + rect.Height / 2;
        double contentCenterX = content.Width / 2.0;
        double contentCenterY = content.Height / 2.0;

        double panX = (contentCenterX - cellCenterX) * scale;
        double panY = (contentCenterY - cellCenterY) * scale;
        return ZoomPanMath.ClampPan(viewport, content, zoom, panX, panY, fitMode, fitOnlyIfOversized);
    }
}
