using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Input;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Services.Input;

public static class PluginInputActions
{
    public const string Prefix = "Plugin.";

    public const string Group = "Plugins";

    public static string IdFor(Command command) => $"{Prefix}{command.PluginKey}.{command.Key}";

    public static bool IsPluginAction(string actionId) => actionId.StartsWith(Prefix, StringComparison.Ordinal);

    public static void Sync(IInputActionCatalog catalog, IEnumerable<Command> commands)
    {
        var wanted = Build(commands);
        var wantedIds = wanted.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var existing in catalog.All.Where(i => IsPluginAction(i.Id) && !wantedIds.Contains(i.Id)).ToList())
        {
            catalog.Unregister(existing.Id);
        }

        foreach (var info in wanted)
        {
            if (catalog.Find(info.Action) is null)
            {
                catalog.Register(info);
            }
        }
    }

    public static IReadOnlyList<InputActionInfo> Build(IEnumerable<Command> commands)
    {
        var list = commands.Where(c => c.Enabled && !c.IsBroken).ToList();
        var used = new HashSet<InputBinding>();
        var infos = new List<InputActionInfo>(list.Count);

        var declared = new Dictionary<Command, InputBinding>();
        foreach (var command in list)
        {
            if (!string.IsNullOrWhiteSpace(command.Shortcut) && InputBinding.TryParse(command.Shortcut, out var binding) && binding.Kind == InputBindingKind.Key && used.Add(binding))
            {
                declared[command] = binding;
            }
        }

        int nextFunctionKey = 0;
        foreach (var command in list)
        {
            IReadOnlyList<InputBinding> defaults = [];
            if (declared.TryGetValue(command, out var own))
            {
                defaults = [own];
            }
            else
            {
                while (nextFunctionKey < 12)
                {
                    var candidate = InputBinding.ForKey(Key.F1 + nextFunctionKey++, KeyModifiers.Control | KeyModifiers.Shift);
                    if (used.Add(candidate))
                    {
                        defaults = [candidate];
                        break;
                    }
                }
            }

            infos.Add(new InputActionInfo(IdFor(command), Group, command.Name, InputScope.Library, InputContext.Always, defaults));
        }

        return infos;
    }
}
