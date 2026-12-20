using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public sealed class FocusRingAdorner : Border
{
    public FocusRingAdorner()
    {
        LayoutUpdated += (_, _) => UpdateClip();
    }

    private void UpdateClip()
    {
        if (AdornerLayer.GetAdornedElement(this) is not { } adorned)
        {
            return;
        }

        bool covered = IsCovered(adorned);
        if (covered == IsVisible)
        {
            IsVisible = !covered;
        }

        if (covered)
        {
            return;
        }

        Rect? visible = null;
        foreach (var ancestor in adorned.GetVisualAncestors())
        {
            if (ancestor is not ScrollViewer viewer || viewer.TranslatePoint(default, adorned) is not { } origin)
            {
                continue;
            }

            var viewport = new Rect(origin, viewer.Bounds.Size);
            visible = visible is { } so ? so.Intersect(viewport) : viewport;
        }

        var clip = visible is { } rect ? new RectangleGeometry(RoomForRing(rect, adorned.Bounds.Size).Translate(new Vector(-Margin.Left, -Margin.Top))) : null;
        if (!SameClip(Clip as RectangleGeometry, clip))
        {
            Clip = clip;
        }
    }

    private Rect RoomForRing(Rect visible, Size control)
    {
        const double slack = 0.5;
        double reach = -Margin.Left;
        double left = visible.Left <= slack ? visible.Left - reach : visible.Left;
        double top = visible.Top <= slack ? visible.Top - reach : visible.Top;
        double right = visible.Right >= control.Width - slack ? visible.Right + reach : visible.Right;
        double bottom = visible.Bottom >= control.Height - slack ? visible.Bottom + reach : visible.Bottom;
        return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    private bool IsCovered(Visual adorned)
    {
        if (TopLevel.GetTopLevel(adorned) is not { } root || adorned.Bounds.Width < 1 || adorned.Bounds.Height < 1)
        {
            return false;
        }

        var centre = new Point(adorned.Bounds.Width / 2, adorned.Bounds.Height / 2);
        if (adorned.TranslatePoint(centre, root) is not { } point)
        {
            return false;
        }

        var hit = root.GetVisualAt(point, visual => visual.IsVisible && (visual is not InputElement input || input.IsHitTestVisible) && !ReferenceEquals(visual, this) && !visual.GetVisualAncestors().Contains(this));
        if (hit is null)
        {
            return false;
        }

        return !ReferenceEquals(hit, adorned) && !hit.GetVisualAncestors().Contains(adorned) && !adorned.GetVisualAncestors().Contains(hit);
    }

    private static bool SameClip(RectangleGeometry? a, RectangleGeometry? b) =>
        (a is null && b is null) || (a is not null && b is not null && a.Rect == b.Rect);
}
