using System.Collections.Generic;
using System.Windows.Input;
using FluentIcons.Common;

namespace Paperbunkr.App.ContextMenus;

public sealed record ContextMenuEntry
{
    public string? Header { get; init; }

    public Symbol? Icon { get; init; }

    public ICommand? Command { get; init; }
    public object? CommandParameter { get; init; }

    public bool IsEnabled { get; init; } = true;

    public bool IsChecked { get; init; }

    public string? InputGesture { get; init; }

    public string? ActionId { get; init; }

    public bool IsDanger { get; init; }

    public IReadOnlyList<ContextMenuEntry>? Children { get; init; }

    public bool IsSeparator { get; init; }

    public string? QuickLabel { get; init; }

    public static readonly ContextMenuEntry Separator = new() { IsSeparator = true };

    public static ContextMenuEntry Item(
        string header,
        ICommand? command,
        object? parameter = null,
        Symbol? icon = null,
        bool isEnabled = true,
        bool isChecked = false,
        string? inputGesture = null,
        bool isDanger = false,
        string? quickLabel = null) => new()
        {
            QuickLabel = quickLabel,
            Header = header,
            Command = command,
            CommandParameter = parameter,
            Icon = icon,
            IsEnabled = isEnabled,
            IsChecked = isChecked,
            InputGesture = inputGesture,
            IsDanger = isDanger,
        };

    public static ContextMenuEntry? SubMenu(
        string header,
        IEnumerable<ContextMenuEntry?> children,
        Symbol? icon = null,
        bool isVisible = true,
        bool isDanger = false)
    {
        if (!isVisible)
        {
            return null;
        }

        var kept = new List<ContextMenuEntry>();
        foreach (var child in children)
        {
            if (child is not null)
            {
                kept.Add(child);
            }
        }

        return kept.Count == 0
            ? null
            : new ContextMenuEntry { Header = header, Icon = icon, IsDanger = isDanger, Children = kept };
    }

    public static IReadOnlyList<ContextMenuEntry> Compact(IEnumerable<ContextMenuEntry?> entries)
    {
        var kept = new List<ContextMenuEntry>();
        foreach (var entry in entries)
        {
            if (entry is not null)
            {
                kept.Add(entry);
            }
        }

        var result = new List<ContextMenuEntry>(kept.Count);
        foreach (var entry in kept)
        {
            if (entry.IsSeparator && (result.Count == 0 || result[^1].IsSeparator))
            {
                continue;
            }

            result.Add(entry);
        }

        while (result.Count > 0 && result[^1].IsSeparator)
        {
            result.RemoveAt(result.Count - 1);
        }

        return result;
    }
}
