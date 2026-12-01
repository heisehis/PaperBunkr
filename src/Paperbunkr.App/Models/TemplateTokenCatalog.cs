using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public static class TemplateTokenCatalog
{
    public static readonly string[] Names = { "Series", "Number", "Volume", "Year", "Title", "Publisher" };

    public static string Expand(string template, Issue issue)
    {
        if (!template.Contains('{'))
        {
            return template;
        }

        return template
            .Replace("{Series}", issue.Series?.Name ?? string.Empty)
            .Replace("{Number}", issue.EffectiveNumber() ?? string.Empty)
            .Replace("{Volume}", issue.EffectiveVolume() ?? string.Empty)
            .Replace("{Year}", issue.EffectiveYear()?.ToString() ?? string.Empty)
            .Replace("{Title}", issue.Title ?? string.Empty)
            .Replace("{Publisher}", issue.Publisher ?? string.Empty);
    }
}
