using System;
using System.Collections.Generic;

namespace Paperbunkr.Data.Metadata;

public static class TextTokenizer
{
    public static HashSet<string> Tokenize(string? value)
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
}
