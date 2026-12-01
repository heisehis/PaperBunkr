using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Models;

public static class CsvFieldAggregator
{
    public static List<string> Distinct(IEnumerable<string?> rawValues)
    {
        var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        foreach (string? raw in rawValues)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            foreach (string part in raw.Split(','))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0 && seen.Add(trimmed))
                {
                    result.Add(trimmed);
                }
            }
        }

        return result;
    }

    public static string Join(IEnumerable<string?> rawValues, string fallback = "Unknown")
    {
        var distinct = Distinct(rawValues);
        return distinct.Count > 0 ? string.Join(", ", distinct) : fallback;
    }
}
