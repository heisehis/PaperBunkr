using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    private readonly Dictionary<string, Bitmap> _materialImages = new(StringComparer.OrdinalIgnoreCase);

    private List<ThemeDiagnostic> _applyDiagnostics = new();

    public IReadOnlyList<ThemeDiagnostic> ApplyDiagnostics => _applyDiagnostics;

    partial void ContributeToPlan(ResolvedTheme theme, ThemeApplyPlan plan)
    {
        var diagnostics = new List<ThemeDiagnostic>();
        var quality = _overrideStore.Load().EffectQuality;
        var materials = new ThemeMaterialBuilder(theme, quality, path => _catalog.OpenAsset(theme.FamilyKey, path), _materialImages);

        ThemeSkinProjector.Project(theme, plan, materials, diagnostics);
        ProjectPersonalization(plan);
        ProjectScrollbar(theme, plan);

        _applyDiagnostics = diagnostics;
        _pendingStateSkins = plan.StateSkins;
        _pendingVariant = plan.Variant;
        _pendingNormals = ThemeComponentRegistry.Roles
            .SelectMany(role => role.Properties.Select(property => (role, property)))
            .Where(pair => plan.Resources.TryGetValue(ThemeComponentRegistry.ResourceKey(pair.role, pair.property), out var value) && value is Avalonia.Media.IBrush)
            .ToDictionary(pair => (pair.role.Role, pair.property.Name), pair => (Avalonia.Media.IBrush)plan.Resources[ThemeComponentRegistry.ResourceKey(pair.role, pair.property)]!);
    }

    private Avalonia.Styling.ThemeVariant _pendingVariant = Avalonia.Styling.ThemeVariant.Dark;
    private Dictionary<(string Role, string Property), Avalonia.Media.IBrush> _pendingNormals = new();

    private IReadOnlyList<ThemeStateSkin> _pendingStateSkins = Array.Empty<ThemeStateSkin>();

    partial void AfterCommit(ResolvedTheme theme)
    {
        string familyKey = theme.FamilyKey;
        ThemeIconSource.Set(
            name => ThemeIconOverride.Parse(theme.Text("icons." + name)),
            path => _catalog.OpenAsset(familyKey, path));
        ThemeStateStyleHost.Apply(_pendingStateSkins, _pendingVariant, (role, property) => _pendingNormals.TryGetValue((role, property), out var brush) ? brush : null);
        AfterCommitExtensions(theme);
    }

    partial void AfterCommitExtensions(ResolvedTheme theme);

    private static void ProjectScrollbar(ResolvedTheme theme, ThemeApplyPlan plan)
    {
        if (theme.Number("metrics.scrollbarWidth") is { } width && width is >= 2 and <= 40)
        {
            plan.Resources["ScrollBarSize"] = width;
        }
        else
        {
            plan.Removals.Add("ScrollBarSize");
        }

        if (theme.Number("metrics.scrollbarThumbOpacity") is { } opacity)
        {
            plan.Resources["PbScrollbarThumbOpacity"] = Math.Clamp(opacity, 0.05, 1);
        }
    }

    public static IReadOnlyCollection<string> ThemeableIconNames => ThemeIconRegistry.Names;
}
