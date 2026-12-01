using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services.Input;

public static class InputServiceExtensions
{
    public static IReadOnlyList<InputBinding> BindingsOrDefaults(this IInputService input, InputAction action) =>
        input.Actions.Find(action) is not null
            ? input.GetBindings(action)
            : InputActions.Core.FirstOrDefault(i => i.Action == action)?.Defaults ?? [];

    public static string? ShortcutText(this IInputService input, InputAction action)
    {
        var bindings = input.BindingsOrDefaults(action);
        var shown = bindings.FirstOrDefault(b => b.Kind == InputBindingKind.Key);
        if (shown.IsDefined)
        {
            return InputBindingDisplay.Format(shown);
        }

        return bindings.Count > 0 ? InputBindingDisplay.Format(bindings[0]) : null;
    }
}
