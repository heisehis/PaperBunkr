using Avalonia;

namespace Paperbunkr.Mobile.Controls;

public enum PhysicalSide
{
    Left,
    Right,
}

public enum TapZone
{
    Left,
    Centre,
    Right,
}

public sealed class PageGestureModel
{
    public const double MaxZoom = 5;
    public const double DoubleTapZoom = 2;

    public const double SwipeDistance = 48;

    public Size Viewport { get; private set; }

    public Size PageSize { get; private set; }

    public double Zoom { get; private set; } = 1;

    public Point Offset { get; private set; }

    public bool IsZoomed => Zoom > 1.001;

    public Size FitSize
    {
        get
        {
            if (PageSize.Width <= 0 || PageSize.Height <= 0 || Viewport.Width <= 0 || Viewport.Height <= 0)
                return default;
            double s = Math.Min(Viewport.Width / PageSize.Width, Viewport.Height / PageSize.Height);
            return new Size(PageSize.Width * s, PageSize.Height * s);
        }
    }

    public Size DisplaySize => FitSize * Zoom;

    public Rect DisplayRect => new(Offset, DisplaySize);

    public void Reset(Size viewport, Size pageSize)
    {
        Viewport = viewport;
        PageSize = pageSize;
        Zoom = 1;
        Offset = Clamp(default);
    }

    public void Resize(Size viewport)
    {
        Viewport = viewport;
        Offset = Clamp(Offset);
    }

    public void ZoomAround(double zoom, Point origin)
    {
        double newZoom = Math.Clamp(zoom, 1, MaxZoom);
        if (FitSize == default)
            return;
        double ratio = newZoom / Zoom;
        var offset = new Point(origin.X - (origin.X - Offset.X) * ratio, origin.Y - (origin.Y - Offset.Y) * ratio);
        Zoom = newZoom;
        Offset = Clamp(offset);
    }

    public void ToggleZoom(Point at)
    {
        if (IsZoomed)
            ZoomAround(1, at);
        else
            ZoomAround(DoubleTapZoom, at);
    }

    public Vector Pan(Vector delta)
    {
        var wanted = Offset + delta;
        var clamped = Clamp(wanted);
        Offset = clamped;
        return wanted - clamped;
    }

    public bool AtEdge(PhysicalSide side) => side == PhysicalSide.Left
        ? Offset.X >= -0.5
        : Offset.X + DisplaySize.Width <= Viewport.Width + 0.5;

    public TapZone ClassifyTap(Point at)
    {
        double third = Viewport.Width / 3;
        return at.X < third ? TapZone.Left : at.X > Viewport.Width - third ? TapZone.Right : TapZone.Centre;
    }

    public static PhysicalSide? SwipeTurn(Vector totalDrag, bool zoomed, bool leftEdgeShownAtStart, bool rightEdgeShownAtStart)
    {
        if (Math.Abs(totalDrag.X) < SwipeDistance || Math.Abs(totalDrag.X) < Math.Abs(totalDrag.Y) * 1.5)
            return null;
        var side = totalDrag.X < 0 ? PhysicalSide.Right : PhysicalSide.Left;
        if (zoomed && !(side == PhysicalSide.Right ? rightEdgeShownAtStart : leftEdgeShownAtStart))
            return null;
        return side;
    }

    private Point Clamp(Point offset)
    {
        var size = DisplaySize;
        double x = size.Width <= Viewport.Width
            ? (Viewport.Width - size.Width) / 2
            : Math.Clamp(offset.X, Viewport.Width - size.Width, 0);
        double y = size.Height <= Viewport.Height
            ? (Viewport.Height - size.Height) / 2
            : Math.Clamp(offset.Y, Viewport.Height - size.Height, 0);
        return new Point(x, y);
    }
}
