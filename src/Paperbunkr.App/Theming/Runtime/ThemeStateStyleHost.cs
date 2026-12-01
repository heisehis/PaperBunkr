using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Styling;

namespace Paperbunkr.App.Theming.Runtime;

public sealed record ThemeStateSkin(string Role, string State, string Property, IBrush Brush);

public static class ThemeStateStyleHost
{
    private static readonly Dictionary<(string Role, string State, string Property), string> Holders = new();
    private static Styles? s_host;

    public static IReadOnlyList<ThemeStateSkin> Current { get; private set; } = Array.Empty<ThemeStateSkin>();

    public static void Apply(IReadOnlyList<ThemeStateSkin> skins, ThemeVariant variant, Func<string, string, IBrush?> normal)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        Current = skins.ToList();
        if (skins.Count == 0 && Holders.Count == 0)
        {
            return;
        }

        var byKey = skins.ToDictionary(s => (s.Role, s.State, s.Property), s => s.Brush);

        foreach (var key in byKey.Keys.Where(k => !Holders.ContainsKey(k)).ToList())
        {
            if (BuildStyle(key.Role, key.State, key.Property) is not { } built)
            {
                continue;
            }

            if (s_host is null)
            {
                s_host = new Styles();
                app.Styles.Add(s_host);
            }

            app.Resources[built.ResourceKey] = byKey[key];
            Holders[key] = built.ResourceKey;
            s_host.Add(built.Style);
        }

        foreach (var (key, resourceKey) in Holders)
        {
            var value = byKey.TryGetValue(key, out var brush)
                ? brush
                : FrameworkBrush(app, key.Property, key.State, variant) ?? normal(key.Role, key.Property);

            if (value is not null && !(app.Resources.TryGetValue(resourceKey, out var existing) && ReferenceEquals(existing, value)))
            {
                app.Resources[resourceKey] = value;
            }
        }
    }

    internal static IBrush? FrameworkBrush(Application app, string property, string state, ThemeVariant variant)
    {
        string? stem = property switch
        {
            "background" => "ButtonBackground",
            "foreground" => "ButtonForeground",
            "border" => "ButtonBorderBrush",
            _ => null,
        };
        string? suffix = state switch
        {
            "hover" => "PointerOver",
            "pressed" => "Pressed",
            "disabled" => "Disabled",
            _ => null,
        };

        return stem is not null && suffix is not null && app.TryGetResource(stem + suffix, variant, out var value) ? value as IBrush : null;
    }

    private static string? PseudoClass(string state) => state switch
    {
        "hover" => ":pointerover",
        "pressed" => ":pressed",
        "disabled" => ":disabled",
        _ => null,
    };

    private static string? ButtonClass(string role) => role switch
    {
        "button.primary" => "primary",
        "button.secondary" => "secondary",
        "button.ghost" => "ghost",
        "chip" => "filterChip",
        _ => null,
    };

    public static string ResourceKeyFor(string role, string state, string property) => $"PbStateSkin.{role}.{state}.{property}";

    private static (Style Style, string ResourceKey)? BuildStyle(string role, string state, string property)
    {
        AvaloniaProperty? target = property switch
        {
            "background" => ContentPresenter.BackgroundProperty,
            "foreground" => ContentPresenter.ForegroundProperty,
            "border" => ContentPresenter.BorderBrushProperty,
            _ => null,
        };

        if (ButtonClass(role) is not { } buttonClass || PseudoClass(state) is not { } pseudo || target is null)
        {
            return null;
        }

        string resourceKey = ResourceKeyFor(role, state, property);
        var style = new Style(x => x.OfType<Button>().Class(buttonClass).Class(pseudo).Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"));
        style.Setters.Add(new Setter(target, new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(resourceKey)));
        return (style, resourceKey);
    }
}
