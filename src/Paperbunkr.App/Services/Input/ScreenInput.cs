using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Services.Input;

public static class ScreenInput
{
    public static AttachedInputRegistration Attach(Control owner, InputScope scope, IReadOnlyDictionary<string, Func<bool>> handlers, Func<InputContext>? context = null) =>
        new(owner, scope, e =>
        {
            if (handlers.TryGetValue(e.Action.Id, out var run) && run())
            {
                e.Handled = true;
            }
        }, context, InputServiceLocator.Current, focusRoot: () => owner);

    public static bool FocusTextBox(Control root, string automationId)
    {
        var box = root.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.IsEffectivelyVisible && AutomationProperties.GetAutomationId(t) == automationId);
        if (box is null)
        {
            return false;
        }

        box.Focus();
        box.SelectAll();
        return true;
    }

    public static bool Deferred(Action action)
    {
        Dispatcher.UIThread.Post(action);
        return true;
    }
}
