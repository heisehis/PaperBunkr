using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Services.Input;

public static class UiNavigation
{
    public const double ScrollSpeed = 1100;

    [ThreadStatic]
    private static int _sending;

    public static bool IsSending => _sending > 0;

    public static bool TryHandle(TopLevel top, InputActionEventArgs e)
    {
        if (IsSending)
        {
            return false;
        }

        return e.Action.Id switch
        {
            InputActionIds.FocusUp => Move(top, NavigationDirection.Up),
            InputActionIds.FocusDown => Move(top, NavigationDirection.Down),
            InputActionIds.FocusLeft => Move(top, NavigationDirection.Left),
            InputActionIds.FocusRight => Move(top, NavigationDirection.Right),
            InputActionIds.Activate => SendKey(top, Key.Enter),
            InputActionIds.ToggleSelect => SendKey(top, Key.Space),
            InputActionIds.RenameItem => SendKey(top, Key.F2),
            InputActionIds.DeleteItem => SendKey(top, Key.Delete),
            InputActionIds.ContextMenu => SendKey(top, Key.Apps),
            InputActionIds.FocusFirst => SendKey(top, Key.Home),
            InputActionIds.FocusLast => SendKey(top, Key.End),
            InputActionIds.ItemPageUp => SendKey(top, Key.PageUp),
            InputActionIds.ItemPageDown => SendKey(top, Key.PageDown),
            InputActionIds.ScrollVertical => Scroll(top, 0, e.Value, e.Elapsed),
            InputActionIds.ScrollHorizontal => Scroll(top, e.Value, 0, e.Elapsed),
            _ => false,
        };
    }

    public static bool SendKey(TopLevel top, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        if (top.FocusManager?.GetFocusedElement() is not InputElement target)
        {
            return false;
        }

        _sending++;
        try
        {
            var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, Source = target, KeyDeviceType = KeyDeviceType.Keyboard };
            target.RaiseEvent(down);
            var up = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, KeyModifiers = modifiers, Source = target, KeyDeviceType = KeyDeviceType.Keyboard };
            target.RaiseEvent(up);
            return down.Handled;
        }
        finally
        {
            _sending--;
        }
    }

    public static bool Move(TopLevel top, NavigationDirection direction)
    {
        var manager = top.FocusManager;
        if (manager is null)
        {
            return false;
        }

        var focused = manager.GetFocusedElement();
        if (focused is null)
        {
            return FocusFirst(top);
        }

        if (Controls.OverlayShell.TopmostOpen(top) is { } dialog && !Controls.OverlayShell.IsInsideAnyOpen(top, focused))
        {
            return dialog.FocusInitial(NavigationMethod.Directional);
        }

        if (focused is not TextBox)
        {
            var key = direction switch
            {
                NavigationDirection.Left => Key.Left,
                NavigationDirection.Right => Key.Right,
                NavigationDirection.Up => Key.Up,
                _ => Key.Down,
            };
            if (SendKey(top, key))
            {
                return true;
            }
        }

        if (manager.FindNextElement(direction, new FindNextElementOptions { IgnoreOcclusivity = true }) is Control next)
        {
            next.Focus(NavigationMethod.Directional);
            FocusReclaimer.BringIntoViewWithRing(next);
            return true;
        }

        return false;
    }

    public static bool FocusFirst(TopLevel top)
    {
        if (Controls.OverlayShell.TopmostOpen(top) is { } dialog)
        {
            return dialog.FocusInitial(NavigationMethod.Directional);
        }

        if (top.FocusManager?.FindNextElement(NavigationDirection.Next) is Control first)
        {
            first.Focus(NavigationMethod.Directional);
            return true;
        }

        return false;
    }

    public static bool Scroll(TopLevel top, double dx, double dy, TimeSpan elapsed)
    {
        var viewer = FindScrollViewer(top, dx != 0, dy != 0);
        if (viewer is null)
        {
            return false;
        }

        double seconds = Math.Clamp(elapsed.TotalSeconds, 0.001, 0.1);
        var before = viewer.Offset;
        viewer.Offset = new Vector(before.X + dx * ScrollSpeed * seconds, before.Y + dy * ScrollSpeed * seconds);
        return viewer.Offset != before;
    }

    private static ScrollViewer? FindScrollViewer(TopLevel top, bool horizontal, bool vertical)
    {
        bool CanScroll(ScrollViewer v) =>
            v.IsEffectivelyVisible
            && ((vertical && v.Extent.Height > v.Viewport.Height + 0.5) || (horizontal && v.Extent.Width > v.Viewport.Width + 0.5));

        if (top.FocusManager?.GetFocusedElement() is Visual focused)
        {
            return focused.GetSelfAndVisualAncestors().OfType<ScrollViewer>().FirstOrDefault(CanScroll);
        }

        return top.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(CanScroll);
    }
}
