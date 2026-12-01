using Avalonia;

namespace Paperbunkr.Mobile.Controls;

/// <summary>Which side of the screen a tap or swipe asks for. The reader maps it to next/previous by reading direction.</summary>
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

/// <summary>
/// The pure geometry behind <see cref="PageView"/>: fit-to-screen, zoom (1x = fit) around a point, pan clamping, and the decisions
/// for taps and swipes. No Avalonia controls, so every rule is unit-tested directly.
/// </summary>
public sealed class PageGestureModel
{
    public const double MaxZoom = 5;
    public const double DoubleTapZoom = 2;

    /// <summary>A horizontal drag at least this far (in DIPs) that is mostly horizontal is a swipe.</summary>
    public const double SwipeDistance = 48;

    public Size Viewport { get; private set; }

    /// <summary>The page's aspect source (any unit; only the ratio matters).</summary>
    public Size PageSize { get; private set; }

    /// <summary>1 = fit to screen.</summary>
    public double Zoom { get; private set; } = 1;

    /// <summary>Top-left of the displayed page relative to the viewport.</summary>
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

    /// <summary>New viewport or page: back to fit, centred.</summary>
    public void Reset(Size viewport, Size pageSize)
    {
        Viewport = viewport;
        PageSize = pageSize;
        Zoom = 1;
        Offset = Clamp(default);
    }

    /// <summary>The viewport changed (rotation) but the page didn't: keep the zoom, re-clamp.</summary>
    public void Resize(Size viewport)
    {
        Viewport = viewport;
        Offset = Clamp(Offset);
    }

    /// <summary>Zooms to <paramref name="zoom"/> keeping the page point under <paramref name="origin"/> (viewport coordinates) still.</summary>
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

    /// <summary>Double tap: zoomed → back to fit; at fit → 2x around the tap.</summary>
    public void ToggleZoom(Point at)
    {
        if (IsZoomed)
            ZoomAround(1, at);
        else
            ZoomAround(DoubleTapZoom, at);
    }

    /// <summary>Moves the page by a finger delta (positive X = finger moved right). Returns the part that couldn't be applied
    /// because an edge was reached.</summary>
    public Vector Pan(Vector delta)
    {
        var wanted = Offset + delta;
        var clamped = Clamp(wanted);
        Offset = clamped;
        return wanted - clamped;
    }

    /// <summary>Is the page's left (or right) edge already showing, so a further drag that way can turn the page?</summary>
    public bool AtEdge(PhysicalSide side) => side == PhysicalSide.Left
        ? Offset.X >= -0.5
        : Offset.X + DisplaySize.Width <= Viewport.Width + 0.5;

    public TapZone ClassifyTap(Point at)
    {
        double third = Viewport.Width / 3;
        return at.X < third ? TapZone.Left : at.X > Viewport.Width - third ? TapZone.Right : TapZone.Centre;
    }

    /// <summary>
    /// What a finished one-finger drag asks for. A swipe whose finger moved left asks for the page on the right (like turning a
    /// paper page), and vice versa. While zoomed, a swipe only turns the page if that edge of the page was already showing when
    /// the drag started; otherwise the drag was a pan.
    /// </summary>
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
