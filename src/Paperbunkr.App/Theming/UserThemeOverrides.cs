using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace Paperbunkr.App.Theming;

public enum ThemeEffectQuality
{
    High,

    Balanced,

    Performance,
}

public enum ThemeOverrideScope
{
    Global,
    Family,
    Variant,
}

public sealed class ThemeOverrideLayer
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    public bool IsEmpty => Values.Count == 0;

    public ThemeOverrideLayer Clone()
    {
        var copy = new ThemeOverrideLayer();
        foreach (var (path, value) in Values)
        {
            copy.Values[path] = value;
        }

        return copy;
    }
}

public sealed class ThemeFamilyOverrides
{
    public ThemeOverrideLayer Family { get; init; } = new();

    public Dictionary<string, ThemeOverrideLayer> Variants { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, Dictionary<string, JsonObject>> LayoutPatches { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmpty => Family.IsEmpty && Variants.Values.All(v => v.IsEmpty) && LayoutPatches.Count == 0;
}

public sealed class UserThemeOverrides
{
    public ThemeOverrideLayer Global { get; init; } = new();

    public Dictionary<string, ThemeFamilyOverrides> Families { get; } = new(StringComparer.Ordinal);

    public bool BoostContrast { get; set; }

    public ThemeEffectQuality EffectQuality { get; set; } = ThemeEffectQuality.High;

    public bool AllowThemeLayouts { get; set; }

    public ThemeFamilyOverrides? FindFamily(string familyId) => Families.TryGetValue(familyId, out var family) ? family : null;

    public ThemeFamilyOverrides GetOrAddFamily(string familyId)
    {
        if (!Families.TryGetValue(familyId, out var family))
        {
            family = new ThemeFamilyOverrides();
            Families[familyId] = family;
        }

        return family;
    }

    public ThemeOverrideLayer? Find(ThemeOverrideScope scope, string familyId, string variantId) => scope switch
    {
        ThemeOverrideScope.Global => Global,
        ThemeOverrideScope.Family => FindFamily(familyId)?.Family,
        _ => FindFamily(familyId) is { } family && family.Variants.TryGetValue(variantId, out var variant) ? variant : null,
    };

    public ThemeOverrideLayer GetOrAdd(ThemeOverrideScope scope, string familyId, string variantId)
    {
        if (scope == ThemeOverrideScope.Global)
        {
            return Global;
        }

        var family = GetOrAddFamily(familyId);
        if (scope == ThemeOverrideScope.Family)
        {
            return family.Family;
        }

        if (!family.Variants.TryGetValue(variantId, out var variant))
        {
            variant = new ThemeOverrideLayer();
            family.Variants[variantId] = variant;
        }

        return variant;
    }

    public void Compact()
    {
        foreach (var (id, family) in Families.ToList())
        {
            foreach (var (variantId, layer) in family.Variants.ToList())
            {
                if (layer.IsEmpty)
                {
                    family.Variants.Remove(variantId);
                }
            }

            if (family.IsEmpty)
            {
                Families.Remove(id);
            }
        }
    }

    public static UserThemeOverrides Empty => new();
}

public sealed record ThemeEnvironment
{
    public bool TrueBlack { get; init; }

    public string? AccentOverrideHex { get; init; }

    public static ThemeEnvironment Default { get; } = new();
}
