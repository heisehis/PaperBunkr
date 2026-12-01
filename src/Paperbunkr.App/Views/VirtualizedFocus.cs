using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Views;

internal static class VirtualizedFocus
{
    public static int FocusedIndex(ItemsControl list)
    {
        var focused = TopLevel.GetTopLevel(list)?.FocusManager?.GetFocusedElement() as Visual;
        for (var v = focused; v is not null && !ReferenceEquals(v, list); v = v.GetVisualParent())
        {
            if (v is Control c && list.IndexFromContainer(c) is var index and >= 0)
            {
                return index;
            }
        }

        return -1;
    }

    public static void FocusIndex(ItemsControl list, int target, int direction)
    {
        int count = list.ItemCount;
        if (count == 0)
        {
            return;
        }

        target = Math.Clamp(target, 0, count - 1);
        list.ScrollIntoView(target);
        Dispatcher.UIThread.Post(() => TryFocus(list, target, direction, count, outerTries: 0, innerTries: 0), DispatcherPriority.Loaded);
    }

    private const int MaxOuterTries = 50;
    private const int MaxInnerTries = 5;

    private static void TryFocus(ItemsControl list, int index, int direction, int count, int outerTries, int innerTries)
    {
        if (index < 0 || index >= count || outerTries >= MaxOuterTries)
        {
            return;
        }

        list.ScrollIntoView(index);
        if (list.ContainerFromIndex(index) is { } container)
        {
            if (FirstFocusable(container) is { } control)
            {
                control.Focus(Avalonia.Input.NavigationMethod.Directional);
                control.BringIntoView();
                return;
            }

            if (innerTries < MaxInnerTries)
            {
                Dispatcher.UIThread.Post(() => TryFocus(list, index, direction, count, outerTries, innerTries + 1), DispatcherPriority.Loaded);
                return;
            }
        }

        int next = index + (direction == 0 ? 1 : direction);
        Dispatcher.UIThread.Post(() => TryFocus(list, next, direction, count, outerTries + 1, innerTries: 0), DispatcherPriority.Loaded);
    }

    private static Control? FirstFocusable(Control container) =>
        container.GetSelfAndVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => c is Button && c.Focusable && c.IsEffectivelyEnabled && c.IsEffectivelyVisible);
}
