using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Services;

public static class ReadingListGrouping
{
    public static IReadOnlyList<(string Label, IReadOnlyList<T> Items)> Runs<T>(IEnumerable<T> itemsInOrder, Func<T, string?> label)
    {
        var runs = new List<(string, IReadOnlyList<T>)>();
        List<T>? current = null;
        string? currentLabel = null;
        foreach (var item in itemsInOrder)
        {
            string key = label(item) ?? string.Empty;
            if (current is null || !string.Equals(key, currentLabel, StringComparison.Ordinal))
            {
                current = new List<T>();
                currentLabel = key;
                runs.Add((key, current));
            }

            current.Add(item);
        }

        return runs;
    }
}
