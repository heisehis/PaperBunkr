using System;
using System.Collections.Generic;
using Avalonia.Controls;
using cYo.Common.Text;

namespace Paperbunkr.App.Views;

public static class TypeAheadSearch
{
    private const int SearchDelayMs = 2500;

    public sealed class Buffer
    {
        internal string CurrentText = string.Empty;
        internal long LastTicks;
    }

    public static T? TryMatch<T>(Buffer buffer, char typedChar, IReadOnlyList<T> items, Func<T, string> textSelector, long nowTicks)
        where T : class
    {
        if (nowTicks > buffer.LastTicks + SearchDelayMs)
        {
            buffer.CurrentText = string.Empty;
        }

        string candidate = typedChar != '\b'
            ? buffer.CurrentText + typedChar
            : (buffer.CurrentText.Length > 0 ? buffer.CurrentText[..^1] : string.Empty);

        T? match = null;
        foreach (var item in items)
        {
            if (StringUtility.StartsWith(textSelector(item), candidate, StringComparison.OrdinalIgnoreCase, ignoreArticles: true))
            {
                match = item;
                break;
            }
        }

        if (match is not null)
        {
            buffer.CurrentText = candidate;
        }

        buffer.LastTicks = nowTicks;
        return match;
    }

    public static bool TryHandleTextInput<T>(Buffer buffer, char typedChar, ItemsControl itemsControl, Func<T, string> textSelector, Action clearSelection)
        where T : class
    {
        var items = new List<T>(itemsControl.Items.Count);
        foreach (var raw in itemsControl.Items)
        {
            if (raw is T typed)
            {
                items.Add(typed);
            }
        }

        var match = TryMatch(buffer, typedChar, items, textSelector, Environment.TickCount64);
        if (match is null)
        {
            return false;
        }

        clearSelection();
        return GridFocusHelper.FocusItem(itemsControl, match);
    }
}
