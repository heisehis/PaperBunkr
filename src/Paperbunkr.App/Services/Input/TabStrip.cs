using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Services.Input;

public static class TabStrip
{
    public static bool Step(Control root, int delta)
    {
        var tabs = root.GetVisualDescendants().OfType<Button>().Where(IsTab).ToList();
        foreach (var strip in tabs.GroupBy(t => t.GetVisualParent()))
        {
            var buttons = strip.ToList();
            int current = buttons.FindIndex(IsCurrent);
            if (current < 0)
            {
                continue;
            }

            var target = buttons[((current + delta) % buttons.Count + buttons.Count) % buttons.Count];
            if (ReferenceEquals(target, buttons[current]))
            {
                return true;
            }

            if (target.Command is { } command && command.CanExecute(target.CommandParameter))
            {
                command.Execute(target.CommandParameter);
                return true;
            }

            return false;
        }

        return false;
    }

    private static bool IsTab(Button button) =>
        button.IsEffectivelyVisible && (button.Classes.Contains("tab") || button.Classes.Contains("segToggle") || button.Classes.Contains("ipTab") || button.Classes.Contains("prefNavItem"));

    private static bool IsCurrent(Button button) => button.Classes.Contains("active") || button.Classes.Contains("on");
}
