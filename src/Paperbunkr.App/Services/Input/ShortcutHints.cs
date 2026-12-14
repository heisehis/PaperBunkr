using System.Linq;

namespace Paperbunkr.App.Services.Input;

public static class ShortcutHints
{
    public static string? Text(string actionId) => Text(InputServiceLocator.Current, actionId);

    public static string? Text(IInputService service, string actionId)
    {
        if (string.IsNullOrEmpty(actionId))
        {
            return null;
        }

        var bindings = service.GetBindings(new InputAction(actionId));
        InputBinding? first = null;
        foreach (var binding in bindings.Where(b => b.IsDefined))
        {
            if (binding.Kind == InputBindingKind.Key)
            {
                first = binding;
                break;
            }

            first ??= binding;
        }

        if (first is not { } chosen)
        {
            return null;
        }

        string text = InputBindingDisplay.Format(chosen);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    public static string? ActionForHeader(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        string text = header.Trim().TrimEnd('…', '.').Trim();
        return text.ToLowerInvariant() switch
        {
            "open" or "open series" or "open issue" or "open book" => InputActionIds.Activate,
            "rename" => InputActionIds.RenameItem,
            "delete" or "remove" or "remove from library" or "delete from library" => InputActionIds.DeleteItem,
            "refresh" => InputActionIds.Refresh,
            _ => null,
        };
    }
}
