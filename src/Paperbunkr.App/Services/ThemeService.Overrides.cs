using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    public event Action? OverridesChanged;

    public UserThemeOverrides GetOverrides() => _overrideStore.Load();

    public (string FamilyId, string VariantId)? ActiveOverrideTarget
    {
        get
        {
            using var context = _contextFactory();
            string activeKey = context.GetOrCreateAppSettings().ActiveThemeKey;
            return _catalog.TryFind(activeKey, out var document, out var variant) ? (document.Id, variant.Id) : null;
        }
    }

    public string? GetOverride(ThemeOverrideScope scope, string path)
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return null;
        }

        var layer = _overrideStore.Load().Find(scope, target.FamilyId, target.VariantId);
        return layer is not null && layer.Values.TryGetValue(ThemeTokenPaths.Normalize(path), out var value) ? value : null;
    }

    public bool SetOverride(ThemeOverrideScope scope, string path, string? value)
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return false;
        }

        string normalized = ThemeTokenPaths.Normalize(path);
        var overrides = _overrideStore.Load();

        if (string.IsNullOrWhiteSpace(value))
        {
            var existing = overrides.Find(scope, target.FamilyId, target.VariantId);
            if (existing is null || !existing.Values.Remove(normalized))
            {
                return true;
            }
        }
        else
        {
            if (!IsValidOverride(normalized, value))
            {
                return false;
            }

            overrides.GetOrAdd(scope, target.FamilyId, target.VariantId).Values[normalized] = value.Trim();
        }

        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
        return true;
    }

    public static bool IsValidOverride(string path, string value)
    {
        var role = ThemeVocabulary.Find(ThemeTokenPaths.Normalize(path));
        var parsed = ThemeValue.FromText(value, role?.Kind);
        if (role is not null)
        {
            return parsed.Kind == role.Kind;
        }

        return parsed.Kind is ThemeValueKind.Color or ThemeValueKind.Number or ThemeValueKind.Flag
            || (parsed.Kind == ThemeValueKind.Text && !value.TrimStart().StartsWith('#'));
    }

    public void ResetOverrides(ThemeOverrideScope scope)
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return;
        }

        var overrides = _overrideStore.Load();
        var layer = overrides.Find(scope, target.FamilyId, target.VariantId);
        if (layer is null || layer.IsEmpty)
        {
            return;
        }

        layer.Values.Clear();
        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
    }

    public bool GetBoostContrast() => _overrideStore.Load().BoostContrast;

    public void SetBoostContrast(bool enabled)
    {
        var overrides = _overrideStore.Load();
        if (overrides.BoostContrast == enabled)
        {
            return;
        }

        overrides.BoostContrast = enabled;
        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
    }

    public ThemeEffectQuality GetEffectQuality()
    {
        var quality = _overrideStore.Load().EffectQuality;
        Theming.Motion.MotionPolicy.SetEffectQuality(quality);
        return quality;
    }

    public void SetEffectQuality(ThemeEffectQuality quality)
    {
        var overrides = _overrideStore.Load();
        if (overrides.EffectQuality == quality)
        {
            return;
        }

        overrides.EffectQuality = quality;
        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
    }

    public IReadOnlyList<ThemeDiagnostic> GetActiveDiagnostics() =>
        Current is null
            ? Array.Empty<ThemeDiagnostic>()
            : Current.Diagnostics.Concat(ApplyDiagnostics).Concat(Theming.Layout.ThemeLayoutSource.Diagnostics).Concat(Theming.Motion.ThemeMotionRuntime.Diagnostics).ToList();

    public ResolvedToken? ExplainToken(string path)
    {
        if (Current is not { } current)
        {
            return null;
        }

        string normalized = ThemeTokenPaths.Normalize(path);
        if (current.Token(normalized) is { } token)
        {
            return token;
        }

        if (!ThemeTokenPaths.TryParseComponent(normalized, out string role, out _, out string property)
            || ThemeComponentRegistry.Find(role)?.Find(property) is not { } definition)
        {
            return null;
        }

        if (definition.DefaultToken is not null && current.Token(definition.DefaultToken) is { } followed)
        {
            return new ResolvedToken(normalized, followed.Value, ThemeValueSource.Derived, $"follows {definition.DefaultToken}");
        }

        return definition.DefaultLiteral is null
            ? null
            : new ResolvedToken(normalized, ThemeValue.FromText(definition.DefaultLiteral, definition.Kind == ThemeComponentValueKind.Brush ? ThemeValueKind.Color : ThemeValueKind.Number), ThemeValueSource.BuiltInFallback);
    }

    public int CountOverrides(ThemeOverrideScope scope)
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return 0;
        }

        return _overrideStore.Load().Find(scope, target.FamilyId, target.VariantId)?.Values.Count ?? 0;
    }


    internal void SetGlobalOverridesWithoutRefresh(IReadOnlyDictionary<string, string?> values)
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return;
        }

        var overrides = _overrideStore.Load();
        var layer = overrides.GetOrAdd(ThemeOverrideScope.Global, target.FamilyId, target.VariantId);
        foreach (var (path, value) in values)
        {
            string normalized = ThemeTokenPaths.Normalize(path);
            if (string.IsNullOrWhiteSpace(value))
            {
                layer.Values.Remove(normalized);
            }
            else if (IsValidOverride(normalized, value))
            {
                layer.Values[normalized] = value.Trim();
            }
        }

        _overrideStore.Save(overrides);
    }

    internal void NotifyOverridesChanged() => OverridesChanged?.Invoke();

    private void RefreshAfterOverrideChange()
    {
        if (Avalonia.Application.Current is not null)
        {
            RefreshActiveTheme();
        }

        OverridesChanged?.Invoke();
    }
}
