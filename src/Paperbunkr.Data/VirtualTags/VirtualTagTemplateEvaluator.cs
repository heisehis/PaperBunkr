using System.Collections.Generic;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.VirtualTags;

public static class VirtualTagTemplateEvaluator
{
    private static readonly Regex TokenPattern = new(@"\{(\w+)\}", RegexOptions.Compiled);

    private static readonly HashSet<string> KnownFields = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "series", "number", "volume", "year", "title", "publisher", "writer", "penciller",
    };

    public static string Evaluate(string template, Issue issue, Series? series)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        return TokenPattern.Replace(template, match =>
        {
            string field = match.Groups[1].Value;
            return KnownFields.Contains(field) ? GetFieldValue(field, issue, series) ?? string.Empty : match.Value;
        });
    }

    private static string? GetFieldValue(string field, Issue issue, Series? series) => field.ToLowerInvariant() switch
    {
        "series" => series?.Name,
        "number" => issue.EffectiveNumber(),
        "volume" => issue.EffectiveVolume(),
        "year" => issue.EffectiveYear()?.ToString(),
        "title" => issue.Title,
        "publisher" => issue.Publisher,
        "writer" => issue.Writer,
        "penciller" => issue.Penciller,
        _ => null,
    };
}
