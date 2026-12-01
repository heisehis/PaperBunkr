using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Views;

public enum GridNavigationDirection { Left, Right, Up, Down, Home, End }

public static class GridKeyboardNavigation
{
    private const double RowEpsilon = 2.0;

    public readonly record struct GridItem<T>(T Item, Rect Bounds) where T : class;

    public static T Navigate<T>(IReadOnlyList<GridItem<T>> items, T current, GridNavigationDirection direction)
        where T : class
    {
        if (items.Count == 0)
        {
            return current;
        }

        int currentIndex = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (ReferenceEquals(items[i].Item, current))
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex < 0)
        {
            return current;
        }

        return direction switch
        {
            GridNavigationDirection.Home => items[0].Item,
            GridNavigationDirection.End => items[^1].Item,
            GridNavigationDirection.Left => currentIndex > 0 ? items[currentIndex - 1].Item : current,
            GridNavigationDirection.Right => currentIndex < items.Count - 1 ? items[currentIndex + 1].Item : current,
            GridNavigationDirection.Up => NavigateRow(items, items[currentIndex], searchUp: true),
            GridNavigationDirection.Down => NavigateRow(items, items[currentIndex], searchUp: false),
            _ => current,
        };
    }

    private static T NavigateRow<T>(IReadOnlyList<GridItem<T>> items, GridItem<T> current, bool searchUp)
        where T : class
    {
        double? targetRowY = null;
        foreach (var item in items)
        {
            bool isCandidateRow = searchUp
                ? item.Bounds.Y < current.Bounds.Y - RowEpsilon
                : item.Bounds.Y > current.Bounds.Y + RowEpsilon;
            if (!isCandidateRow)
            {
                continue;
            }

            if (targetRowY is null ||
                (searchUp && item.Bounds.Y > targetRowY.Value) ||
                (!searchUp && item.Bounds.Y < targetRowY.Value))
            {
                targetRowY = item.Bounds.Y;
            }
        }

        if (targetRowY is null)
        {
            return current.Item;
        }

        T? best = null;
        double bestDistance = double.MaxValue;
        foreach (var item in items)
        {
            if (Math.Abs(item.Bounds.Y - targetRowY.Value) > RowEpsilon)
            {
                continue;
            }

            double distance = Math.Abs(item.Bounds.X - current.Bounds.X);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = item.Item;
            }
        }

        return best ?? current.Item;
    }

    public static bool TryHandleArrowKey(ItemsControl itemsControl, Control fromControl, Key key, Action<object>? onNavigated = null)
    {
        if (itemsControl.ItemsPanelRoot is VirtualizingPanel and INavigableContainer navigable)
        {
            return TryHandleArrowKeyVirtualized(navigable, ContainerOf(fromControl, itemsControl.ItemsPanelRoot) ?? fromControl, key, onNavigated);
        }

        GridNavigationDirection? direction = key switch
        {
            Key.Left => GridNavigationDirection.Left,
            Key.Right => GridNavigationDirection.Right,
            Key.Up => GridNavigationDirection.Up,
            Key.Down => GridNavigationDirection.Down,
            Key.Home => GridNavigationDirection.Home,
            Key.End => GridNavigationDirection.End,
            _ => null,
        };

        if (direction is null || fromControl.DataContext is not { } currentItem)
        {
            return false;
        }

        int count = itemsControl.ItemCount;
        var items = new List<GridItem<object>>(count);
        for (int i = 0; i < count; i++)
        {
            if (itemsControl.ContainerFromIndex(i) is Control { DataContext: { } dataContext } container)
            {
                items.Add(new GridItem<object>(dataContext, container.Bounds));
            }
        }

        if (items.Count == 0)
        {
            return false;
        }

        object target = Navigate(items, currentItem, direction.Value);
        if (ReferenceEquals(target, currentItem))
        {
            return false;
        }

        onNavigated?.Invoke(target);
        if (itemsControl.ContainerFromItem(target) is Control targetContainer)
        {
            FocusInside(targetContainer);
        }

        return true;
    }

    private static bool TryHandleArrowKeyVirtualized(INavigableContainer navigable, Control fromControl, Key key, Action<object>? onNavigated)
    {
        NavigationDirection? direction = key switch
        {
            Key.Left => NavigationDirection.Left,
            Key.Right => NavigationDirection.Right,
            Key.Up => NavigationDirection.Up,
            Key.Down => NavigationDirection.Down,
            Key.Home => NavigationDirection.First,
            Key.End => NavigationDirection.Last,
            _ => null,
        };

        if (direction is null)
        {
            return false;
        }

        if (navigable.GetControl(direction.Value, fromControl, wrap: false) is Control target && !ReferenceEquals(target, fromControl))
        {
            var focusable = FocusableIn(target);
            if (onNavigated is not null && (focusable?.DataContext ?? target.DataContext) is { } dataContext)
            {
                onNavigated(dataContext);
            }

            FocusInside(target);
            return true;
        }

        return false;
    }

    private static Control? ContainerOf(Control control, Panel panel)
    {
        for (Visual? v = control; v is not null; v = v.GetVisualParent())
        {
            if (ReferenceEquals(v.GetVisualParent(), panel))
            {
                return v as Control;
            }
        }

        return null;
    }

    private static Control? FocusableIn(Control container) =>
        container.Focusable ? container : container.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Focusable && c.IsEffectivelyEnabled);

    private static void FocusInside(Control container)
    {
        if (FocusableIn(container) is { } focusable)
        {
            focusable.Focus(NavigationMethod.Directional);
            FocusReclaimer.BringIntoViewWithRing(focusable);
        }
    }
}
