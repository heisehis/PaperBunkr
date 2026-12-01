using System;
using System.Globalization;
using System.Linq;

namespace Paperbunkr.App.Models;

public static class LanguageNormalizer
{
    private static readonly Lazy<CultureInfo[]> Cultures = new(() =>
        CultureInfo.GetCultures(CultureTypes.NeutralCultures)
            .Where(c => !string.IsNullOrEmpty(c.Name) && !string.IsNullOrEmpty(c.TwoLetterISOLanguageName))
            .ToArray());

    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string trimmed = text.Trim();

        int dash = trimmed.LastIndexOf('—');
        if (dash >= 0)
        {
            string tail = trimmed[(dash + 1)..].Trim();
            if (tail.Length is 2 or 3)
            {
                return tail.ToLowerInvariant();
            }
        }

        var match = Cultures.Value.FirstOrDefault(c =>
            string.Equals(c.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.EnglishName, trimmed, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.NativeName, trimmed, StringComparison.OrdinalIgnoreCase));

        return match?.TwoLetterISOLanguageName ?? trimmed;
    }
}
