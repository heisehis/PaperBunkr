using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Theming;

public static class ThemeIconRegistry
{
    private static readonly Dictionary<string, string> Defaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["navigation.home"] = "Home",
        ["navigation.insights"] = "DataHistogram",
        ["navigation.library"] = "Library",
        ["navigation.books"] = "BookOpen",
        ["navigation.smart"] = "Filter",
        ["navigation.reading"] = "Bookmark",
        ["navigation.continuity"] = "Planet",
        ["navigation.wanted"] = "Search",
        ["navigation.cast"] = "People",
        ["navigation.preferences"] = "Settings",
        ["navigation.pin"] = "Pin",
        ["action.search"] = "Search",
        ["action.add"] = "Add",
        ["action.delete"] = "Delete",
        ["action.close"] = "Dismiss",
        ["action.edit"] = "Edit",
        ["action.refresh"] = "ArrowSync",
        ["action.more"] = "MoreVertical",
        ["reader.next"] = "ChevronRight",
        ["reader.previous"] = "ChevronLeft",
        ["reader.bookmark"] = "Bookmark",
        ["reader.settings"] = "Options",
        ["status.success"] = "Checkmark",
        ["status.warning"] = "Warning",
        ["status.info"] = "Info",
    };

    public static IReadOnlyCollection<string> Names => Defaults.Keys;

    public static bool IsKnown(string name) => Defaults.ContainsKey(name);

    public static string DefaultSymbol(string name) => Defaults.TryGetValue(name, out var symbol) ? symbol : "Circle";

    public const string SymbolPrefix = "symbol:";
    public const string PathPrefix = "path:";
}

public enum ThemeIconKind
{
    Default,

    Symbol,

    Path,

    Image,
}

public sealed record ThemeIconOverride(ThemeIconKind Kind, string Value)
{
    public static ThemeIconOverride? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string value = text.Trim();
        if (value.StartsWith(ThemeIconRegistry.SymbolPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string symbol = value[ThemeIconRegistry.SymbolPrefix.Length..].Trim();
            return symbol.Length > 0 && symbol.All(char.IsLetterOrDigit) ? new ThemeIconOverride(ThemeIconKind.Symbol, symbol) : null;
        }

        if (value.StartsWith(ThemeIconRegistry.PathPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string data = value[ThemeIconRegistry.PathPrefix.Length..].Trim();
            return data.Length is > 0 and <= 16384 ? new ThemeIconOverride(ThemeIconKind.Path, data) : null;
        }

        if (!ThemePackagePaths.TryNormalize(value, out string normalized))
        {
            return null;
        }

        string extension = System.IO.Path.GetExtension(normalized).ToLowerInvariant();
        return extension switch
        {
            ".svg" => new ThemeIconOverride(ThemeIconKind.Path, normalized),
            ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" => new ThemeIconOverride(ThemeIconKind.Image, normalized),
            _ => null,
        };
    }

    public bool IsFile => Kind == ThemeIconKind.Image || (Kind == ThemeIconKind.Path && Value.EndsWith(".svg", StringComparison.OrdinalIgnoreCase));
}
