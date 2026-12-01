using System;
using System.Collections.Generic;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record ThemeKeyMigrationResult(bool Changed, string? Notice);

public static class ThemeKeyMigration
{
    private sealed record Retired(string OldName, string NewKey, string NewName, string Accent);

    private static readonly Dictionary<string, Retired> RetiredThemes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cool_technical"] = new("Cool & Technical", "graphite:dark", "Graphite", "#5EA7F0"),
        ["vibrant_pop"] = new("Vibrant & Pop", "default", "Default", "#E85D4E"),
        ["vintage_paperback"] = new("Vintage Paperback", "reading_room:lamplight", "Reading Room · Lamplight", "#8C3B2E"),
        ["overcast"] = new("Overcast", "nordic_frost:light", "Nordic Frost · Light", "#3469A6"),
        ["graphite:light"] = new("Graphite · Light", "windows_11", "Windows 11", "#1A5FC4"),
    };

    private static readonly Dictionary<string, (string DarkKey, string Name)> OledVariants = new(StringComparer.OrdinalIgnoreCase)
    {
        ["abyss:oled"] = ("abyss:dark", "Abyss"),
        ["tokyo_midnight:oled"] = ("tokyo_midnight:dark", "Tokyo Midnight"),
        ["graphite:oled"] = ("graphite:dark", "Graphite"),
    };

    public static ThemeKeyMigrationResult Apply(AppSettings settings, Func<string, string?> fullKeyOf)
    {
        bool changed = false;
        string? notice = null;

        string active = settings.ActiveThemeKey;
        if (RetiredThemes.TryGetValue(active, out var retired))
        {
            active = retired.NewKey;
            if (string.IsNullOrEmpty(settings.AccentOverrideHex))
            {
                settings.AccentOverrideHex = retired.Accent;
            }

            notice = $"{retired.OldName} was retired. You're now on {retired.NewName}, with {retired.OldName}'s accent kept.";
        }
        else if (OledVariants.TryGetValue(active, out var oled))
        {
            active = oled.DarkKey;
            settings.TrueBlackDark = true;
            notice = $"{oled.Name} · OLED now comes from True black. You're on {oled.Name} with True black on, which looks the same.";
        }

        changed |= Set(settings.ActiveThemeKey, Normalize(active, fullKeyOf), v => settings.ActiveThemeKey = v);
        changed |= Set(settings.LastLightThemeKey, Remembered(settings.LastLightThemeKey, fullKeyOf), v => settings.LastLightThemeKey = v);
        changed |= Set(settings.LastDarkThemeKey, Remembered(settings.LastDarkThemeKey, fullKeyOf), v => settings.LastDarkThemeKey = v);

        return new ThemeKeyMigrationResult(changed, changed ? notice : null);
    }

    private static string? Remembered(string? key, Func<string, string?> fullKeyOf)
    {
        if (string.IsNullOrEmpty(key))
        {
            return key;
        }

        if (RetiredThemes.TryGetValue(key, out var retired))
        {
            key = retired.NewKey;
        }
        else if (OledVariants.TryGetValue(key, out var oled))
        {
            key = oled.DarkKey;
        }

        return Normalize(key, fullKeyOf);
    }

    private static string Normalize(string key, Func<string, string?> fullKeyOf) =>
        key.Contains(':', StringComparison.Ordinal) ? key : fullKeyOf(key) ?? key;

    private static bool Set(string? current, string? value, Action<string> assign)
    {
        if (string.Equals(current, value, StringComparison.Ordinal) || value is null)
        {
            return false;
        }

        assign(value);
        return true;
    }
}
