using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Views;

internal static class ReadingListKeyboard
{
    public static int FocusedIndex(ItemsControl list) => VirtualizedFocus.FocusedIndex(list);

    public static void FocusIndex(ItemsControl list, int target, int direction) => VirtualizedFocus.FocusIndex(list, target, direction);

    public static int Columns(ItemsControl list, double tileWidthWithSpacing)
    {
        var panel = list.ItemsPanelRoot;
        double width = panel?.Bounds.Width is > 0 and var w ? w : list.Bounds.Width;
        return Math.Max(1, (int)Math.Floor((width + 1) / tileWidthWithSpacing));
    }

    public static bool HandleNavigationKey(ItemsControl list, KeyEventArgs e, int columns, int startIndex)
    {
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return false;
        }

        int current = FocusedIndex(list);
        int step = e.Key switch
        {
            Key.Down => columns,
            Key.Up => -columns,
            Key.Right when columns > 1 => 1,
            Key.Left when columns > 1 => -1,
            Key.PageDown => 10 * columns,
            Key.PageUp => -10 * columns,
            _ => 0,
        };

        if (e.Key == Key.Home)
        {
            FocusIndex(list, 0, 1);
            return true;
        }

        if (e.Key == Key.End)
        {
            FocusIndex(list, list.ItemCount - 1, -1);
            return true;
        }

        if (step == 0)
        {
            return false;
        }

        FocusIndex(list, current < 0 ? startIndex : current + step, Math.Sign(step));
        return true;
    }
}
