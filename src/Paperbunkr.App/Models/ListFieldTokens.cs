using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Models;

public static class ListFieldTokens
{
    public static HashSet<string> Parse(string? value)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(value))
        {
            return tokens;
        }

        foreach (string token in value.Split(','))
        {
            string trimmed = token.Trim();
            if (trimmed.Length > 0)
            {
                tokens.Add(trimmed);
            }
        }

        return tokens;
    }

    public static string Join(IEnumerable<string> tokens) => string.Join(", ", tokens.OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
}
