using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Avalonia.Media;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Layout;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.Theming.Runtime;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    partial void AfterCommitExtensions(ResolvedTheme theme)
    {
        var overrides = _overrideStore.Load();
        var settingsMotion = ReadMotionPreference();
        MotionPolicy.RefreshSystemPreference();
        ApplyMotionResources(settingsMotion);

        var patches = new Dictionary<string, Dictionary<string, JsonObject>>(StringComparer.OrdinalIgnoreCase);
        if (overrides.FindFamily(theme.FamilyId) is { } family)
        {
            foreach (var (screen, screenPatches) in family.LayoutPatches)
            {
                patches[screen] = screenPatches;
            }
        }

        string familyKey = theme.FamilyKey;
        var quality = overrides.EffectQuality;
        var materials = new ThemeMaterialBuilder(theme, quality, path => _catalog.OpenAsset(familyKey, path), _materialImages);

        ThemeMotionRuntime.Configure(theme.Motion, quality, settingsMotion);
        ThemeLayoutSource.Set(
            overrides.AllowThemeLayouts,
            theme.Document.Name,
            theme.Layouts,
            patches,
            path => _catalog.OpenAsset(familyKey, path),
            name => materials.Build(name));
    }

    private MotionPreferenceMode ReadMotionPreference()
    {
        if (_suppliedSettings is { } supplied)
        {
            return supplied.MotionPreference;
        }

        try
        {
            using var context = _contextFactory();
            return context.GetOrCreateAppSettings().MotionPreference;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return MotionPreferenceMode.System;
        }
    }

    public bool GetAllowThemeLayouts() => _overrideStore.Load().AllowThemeLayouts;

    public void SetAllowThemeLayouts(bool allow)
    {
        var overrides = _overrideStore.Load();
        if (overrides.AllowThemeLayouts == allow)
        {
            return;
        }

        overrides.AllowThemeLayouts = allow;
        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
    }

    public IReadOnlyCollection<string> ActiveThemeLayoutScreens => Current?.Layouts.Keys.ToList() ?? (IReadOnlyCollection<string>)Array.Empty<string>();

    public void SetLayoutPatch(string screen, string nodeId, JsonObject? patch)
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return;
        }

        var overrides = _overrideStore.Load();
        var family = overrides.GetOrAddFamily(target.FamilyId);
        if (patch is null || patch.Count == 0)
        {
            if (family.LayoutPatches.TryGetValue(screen, out var existing))
            {
                existing.Remove(nodeId);
                if (existing.Count == 0)
                {
                    family.LayoutPatches.Remove(screen);
                }
            }
        }
        else
        {
            if (!family.LayoutPatches.TryGetValue(screen, out var screenPatches))
            {
                screenPatches = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
                family.LayoutPatches[screen] = screenPatches;
            }

            screenPatches[nodeId] = (JsonObject)patch.DeepClone();
        }

        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
    }

    public void ResetLayoutPatches()
    {
        if (ActiveOverrideTarget is not { } target)
        {
            return;
        }

        var overrides = _overrideStore.Load();
        if (overrides.FindFamily(target.FamilyId) is not { LayoutPatches.Count: > 0 } family)
        {
            return;
        }

        family.LayoutPatches.Clear();
        _overrideStore.Save(overrides);
        RefreshAfterOverrideChange();
    }

    public int CountLayoutPatches() =>
        ActiveOverrideTarget is { } target ? _overrideStore.Load().FindFamily(target.FamilyId)?.LayoutPatches.Values.Sum(p => p.Count) ?? 0 : 0;
}
