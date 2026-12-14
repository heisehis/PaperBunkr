using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

internal static class DetailScreenSupport
{
    public static void AttachStuckBar(ScrollViewer scroller, Control bar, Func<Control?> marker)
    {
        scroller.ScrollChanged += (_, _) =>
        {
            var point = marker()?.TranslatePoint(default, scroller);
            bar.IsVisible = point is { } at && at.Y < 0;
        };
    }

    public static T? FocusedContext<T>(Visual screen)
        where T : class =>
        (TopLevel.GetTopLevel(screen)?.FocusManager?.GetFocusedElement() as StyledElement)?.DataContext as T;

    public static IEnumerable<Button> Tabs(Visual screen) =>
        screen.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("tab") && b.IsEffectivelyVisible);

    public static bool SelectTab(Control? strip, int index)
    {
        var tabs = strip?.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("tab") && b.IsVisible).ToList();
        if (tabs is null || index < 0 || index >= tabs.Count || tabs[index].Command is not { } command)
        {
            return false;
        }

        return ScreenInput.Deferred(() => command.Execute(tabs[index].CommandParameter));
    }

    public static Dictionary<string, Func<bool>> TabKeys(Func<Control?> strip)
    {
        var ids = new[]
        {
            InputActionIds.DetailTab1, InputActionIds.DetailTab2, InputActionIds.DetailTab3, InputActionIds.DetailTab4,
            InputActionIds.DetailTab5, InputActionIds.DetailTab6, InputActionIds.DetailTab7,
        };
        return ids.Select((id, index) => (id, index)).ToDictionary(p => p.id, p => new Func<bool>(() => SelectTab(strip(), p.index)));
    }
}
