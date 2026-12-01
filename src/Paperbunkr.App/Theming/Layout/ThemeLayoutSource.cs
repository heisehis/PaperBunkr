using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Theming.Layout;

public interface IThemeComponentProvider
{
    string Id { get; }

    IReadOnlyCollection<string> Components { get; }

    Control? Create(string component, ThemeLayoutNode node);
}

public static class ThemeExtensionRegistry
{
    private static readonly Dictionary<string, IThemeComponentProvider> Providers = new(StringComparer.Ordinal);

    public static event Action? Changed;

    public static IReadOnlyCollection<string> ProviderIds => Providers.Keys;

    public static void Register(IThemeComponentProvider provider)
    {
        Providers[provider.Id] = provider;
        Changed?.Invoke();
    }

    public static void Unregister(string providerId)
    {
        if (Providers.Remove(providerId))
        {
            Changed?.Invoke();
        }
    }

    public static Control? Create(string providerId, string component, ThemeLayoutNode node)
    {
        if (!Providers.TryGetValue(providerId, out var provider))
        {
            return null;
        }

        try
        {
            return provider.Create(component, node);
        }
        catch (Exception)
        {
            return null;
        }
    }
}

public static class ThemeLayoutSource
{
    private static IReadOnlyDictionary<string, JsonObject> s_layouts = new Dictionary<string, JsonObject>();
    private static IReadOnlyDictionary<string, Dictionary<string, JsonObject>> s_patches = new Dictionary<string, Dictionary<string, JsonObject>>();
    private static Func<string, Stream?> s_openAsset = _ => null;
    private static Func<string, IBrush?> s_material = _ => null;
    private static readonly Dictionary<string, IReadOnlyList<ThemeDiagnostic>> ScreenDiagnostics = new(StringComparer.OrdinalIgnoreCase);

    private static string s_signature = string.Empty;

    private static string Signature(bool enabled, IReadOnlyDictionary<string, JsonObject> layouts, IReadOnlyDictionary<string, Dictionary<string, JsonObject>> patches)
    {
        var builder = new System.Text.StringBuilder(enabled ? "on" : "off");
        foreach (var (screen, layout) in layouts.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            builder.Append('|').Append(screen).Append('=').Append(layout.ToJsonString());
        }

        foreach (var (screen, screenPatches) in patches.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            foreach (var (nodeId, patch) in screenPatches.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                builder.Append('|').Append(screen).Append('#').Append(nodeId).Append('=').Append(patch.ToJsonString());
            }
        }

        return builder.ToString();
    }

    public static event Action? Changed;

    public static bool Enabled { get; private set; }

    public static string ThemeName { get; private set; } = string.Empty;

    public static void Set(
        bool enabled,
        string themeName,
        IReadOnlyDictionary<string, JsonObject> layouts,
        IReadOnlyDictionary<string, Dictionary<string, JsonObject>> patches,
        Func<string, Stream?> openAsset,
        Func<string, IBrush?> material)
    {
        string signature = Signature(enabled, layouts, patches);
        bool changed = signature != s_signature;

        Enabled = enabled;
        ThemeName = themeName;
        s_layouts = layouts;
        s_patches = patches;
        s_openAsset = openAsset;
        s_material = material;
        s_signature = signature;

        if (changed)
        {
            ScreenDiagnostics.Clear();
            Changed?.Invoke();
        }
    }

    public static void Clear() => Set(false, string.Empty, new Dictionary<string, JsonObject>(), new Dictionary<string, Dictionary<string, JsonObject>>(), _ => null, _ => null);

    public static JsonObject? LayoutFor(string screen) =>
        Enabled && s_layouts.FirstOrDefault(p => string.Equals(p.Key, screen, StringComparison.OrdinalIgnoreCase)).Value is { } layout ? layout : null;

    public static bool HasLayoutFor(string screen) => s_layouts.Keys.Any(k => string.Equals(k, screen, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyCollection<string> ScreensWithLayouts => s_layouts.Keys.ToList();

    public static IReadOnlyDictionary<string, JsonObject>? PatchesFor(string screen) =>
        s_patches.FirstOrDefault(p => string.Equals(p.Key, screen, StringComparison.OrdinalIgnoreCase)).Value;

    public static Stream? OpenAsset(string path) => s_openAsset(path);

    public static IBrush? Material(string name) => s_material(name);

    public static void Report(string screen, IReadOnlyList<ThemeDiagnostic> diagnostics) => ScreenDiagnostics[screen] = diagnostics;

    public static IReadOnlyList<ThemeDiagnostic> Diagnostics => ScreenDiagnostics.Values.SelectMany(d => d).ToList();
}
