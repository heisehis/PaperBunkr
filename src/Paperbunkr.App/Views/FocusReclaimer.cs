using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Views;

internal sealed class FocusReclaimer
{
    private readonly Control _region;
    private readonly Func<bool> _isReady;
    private readonly Action _focusFallback;

    public FocusReclaimer(Control region, Func<bool> isReady, Action focusFallback)
    {
        _region = region;
        _isReady = isReady;
        _focusFallback = focusFallback;
        region.PropertyChanged += (_, e) =>
        {
            if (e.Property == Paperbunkr.App.Controls.RouteHost.IsScreenShowingProperty && e.NewValue is true && region.IsAttachedToVisualTree())
            {
                Reclaim();
            }
        };
    }

    public void Reclaim() => Post(condition: null, onlyIfFocusLost: false);

    public void ReclaimIfFocusWithinOrNowhere() => Post(IsInside(_region) || FocusedElement(_region) is null, onlyIfFocusLost: false);

    public void ReclaimIfFocusLost() => Post(condition: null, onlyIfFocusLost: true);

    private void Post(bool? condition, bool onlyIfFocusLost) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (condition == false || !_region.IsEffectivelyVisible || !_isReady())
            {
                return;
            }

            if (onlyIfFocusLost ? FocusedElement(_region) is Visual { IsEffectivelyVisible: true } live && TopLevel.GetTopLevel(live) is not null
                                : HoldsUsableFocus(_region))
            {
                return;
            }

            _focusFallback();
        }, DispatcherPriority.Loaded);

    private static bool HoldsUsableFocus(Visual region) =>
        IsInside(region) && FocusedElement(region) is Visual { IsEffectivelyVisible: true };

    private static object? FocusedElement(Visual anchor) => TopLevel.GetTopLevel(anchor)?.FocusManager?.GetFocusedElement();

    public static bool IsInside(Visual region) =>
        FocusedElement(region) is Visual focused
        && focused.GetSelfAndVisualAncestors().Any(a => ReferenceEquals(a, region));

    public static bool FocusFirstButton(Visual scope, Predicate<Button>? prefer = null)
    {
        var buttons = scope.GetSelfAndVisualDescendants().OfType<Button>()
            .Where(b => b.Focusable && b.IsEffectivelyEnabled && b.IsEffectivelyVisible)
            .ToList();
        var target = (prefer is null ? null : buttons.FirstOrDefault(b => prefer(b))) ?? buttons.FirstOrDefault();
        if (target is null)
        {
            return false;
        }

        target.Focus(NavigationMethod.Directional);
        return true;
    }

    public static bool TryStepVertically(Visual from, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Up or Key.Down)
            || TopLevel.GetTopLevel(from)?.FocusManager?.FindNextElement(e.Key == Key.Up ? NavigationDirection.Up : NavigationDirection.Down) is not { } next)
        {
            return false;
        }

        next.Focus(NavigationMethod.Directional);
        if (next is Control moved)
        {
            BringIntoViewWithRing(moved);
        }
        return true;
    }

    public static bool TryMoveDirectionally(Control region, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None
            || e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down)
            || e.Source is not Visual source
            || source.GetSelfAndVisualAncestors().TakeWhile(a => !ReferenceEquals(a, region))
                .Any(a => a is TextBox box ? e.Key is Key.Left or Key.Right || box.AcceptsReturn
                                           : a is Slider or ComboBox or ListBox or Avalonia.Controls.Primitives.ScrollBar or Controls.SuggestBox { IsDropDownOpen: true }))
        {
            return false;
        }

        var direction = e.Key switch
        {
            Key.Left => NavigationDirection.Left,
            Key.Right => NavigationDirection.Right,
            Key.Up => NavigationDirection.Up,
            _ => NavigationDirection.Down,
        };

        var manager = TopLevel.GetTopLevel(region)?.FocusManager;
        bool vertical = direction is NavigationDirection.Up or NavigationDirection.Down;
        Control? Find()
        {
            var spatial = manager?.FindNextElement(direction, InRegion(region)) is Control c && c.GetSelfAndVisualAncestors().Any(a => ReferenceEquals(a, region))
                && !(vertical && c is GridSplitter { ResizeDirection: GridResizeDirection.Columns }) ? c : null;
            if (!vertical)
            {
                return spatial;
            }

            var byRows = FindByRows(region, source, direction);
            return spatial is null || (byRows is not null && RowGap(region, source, byRows, direction) < RowGap(region, source, spatial, direction) - 8) ? byRows ?? spatial : spatial;
        }

        var next = Find();
        if (next is null && vertical && ScrollTowards(source, direction, region))
        {
            next = Find();
            if (next is null)
            {
                return true;
            }
        }

        if (next is null)
        {
            return false;
        }

        next.Focus(NavigationMethod.Directional);
        BringIntoViewWithRing(next);
        return true;
    }

    private static bool ScrollTowards(Visual from, NavigationDirection direction, Control region)
    {
        bool down = direction == NavigationDirection.Down;
        var viewer = from.GetSelfAndVisualAncestors().TakeWhile(a => !ReferenceEquals(a, region)).OfType<ScrollViewer>()
            .FirstOrDefault(v => down ? v.Offset.Y < v.Extent.Height - v.Viewport.Height - 0.5 : v.Offset.Y > 0.5);
        if (viewer is null)
        {
            return false;
        }

        double step = Math.Max(48, viewer.Viewport.Height * 0.5) * (down ? 1 : -1);
        var before = viewer.Offset;
        viewer.Offset = new Vector(before.X, Math.Clamp(before.Y + step, 0, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height)));
        if (viewer.Offset == before)
        {
            return false;
        }

        region.UpdateLayout();
        return true;
    }

    private static double RowGap(Control region, Visual from, Control target, NavigationDirection direction)
    {
        if (from is not Control source || source.TranslatePoint(default, region) is not { } a || target.TranslatePoint(default, region) is not { } b)
        {
            return double.MaxValue;
        }

        double sourceY = a.Y + (source.Bounds.Height / 2);
        double targetY = b.Y + (target.Bounds.Height / 2);
        return direction == NavigationDirection.Down ? targetY - sourceY : sourceY - targetY;
    }

    internal static Control? FindByRows(Control region, Visual from, NavigationDirection direction)
    {
        if (from is not Control source || source.TranslatePoint(default, region) is not { } origin)
        {
            return null;
        }

        var sourceRect = new Rect(origin, source.Bounds.Size);
        bool down = direction == NavigationDirection.Down;
        Control? best = null;
        double bestGap = double.MaxValue;
        double bestDx = double.MaxValue;
        foreach (var candidate in region.GetVisualDescendants().OfType<Control>())
        {
            if (!candidate.Focusable || !candidate.IsTabStop || !candidate.IsEffectivelyEnabled || !candidate.IsEffectivelyVisible || candidate.Bounds.Width <= 0
                || ReferenceEquals(candidate, source) || source.IsVisualAncestorOf(candidate) || candidate.IsVisualAncestorOf(source)
                || candidate is GridSplitter { ResizeDirection: GridResizeDirection.Columns }
                || candidate.TranslatePoint(default, region) is not { } position)
            {
                continue;
            }

            var rect = new Rect(position, candidate.Bounds.Size);
            double gap = down ? rect.Center.Y - sourceRect.Center.Y : sourceRect.Center.Y - rect.Center.Y;
            if (gap <= 4)
            {
                continue;
            }

            double dx = Math.Abs(rect.Center.X - sourceRect.Center.X);
            bool nearerRow = gap < bestGap - 8;
            bool sameRowCloserColumn = Math.Abs(gap - bestGap) <= 8 && dx < bestDx;
            if (best is null || nearerRow || sameRowCloserColumn)
            {
                best = candidate;
                bestGap = Math.Min(gap, bestGap);
                bestDx = dx;
            }
        }

        return best;
    }

    public static FindNextElementOptions InRegion(InputElement region) => new() { SearchRoot = region, IgnoreOcclusivity = true };

    public static void BringIntoViewWithRing(Control control) => control.BringIntoView(new Rect(control.Bounds.Size).Inflate(12));
}
