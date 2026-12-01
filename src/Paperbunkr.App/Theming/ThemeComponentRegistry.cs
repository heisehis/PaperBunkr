using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Theming;

public enum ThemeComponentValueKind
{
    Brush,
    CornerRadius,
    Thickness,
    Number,

    Shadow,
}

public sealed record ThemeComponentProperty(
    string Name,
    ThemeComponentValueKind Kind,
    string? DefaultToken = null,
    string? DefaultLiteral = null,
    string? HoverDefaultToken = null,
    bool HasStates = false);

public sealed record ThemeComponentRole(string Role, string ResourcePrefix, string Description, IReadOnlyList<ThemeComponentProperty> Properties)
{
    public ThemeComponentProperty? Find(string property) => Properties.FirstOrDefault(p => string.Equals(p.Name, property, StringComparison.OrdinalIgnoreCase));
}

public static class ThemeComponentRegistry
{
    public static IReadOnlyList<string> States { get; } = new[] { "hover", "pressed", "disabled" };

    public static IReadOnlyList<ThemeComponentRole> Roles { get; } = new[]
    {
        new ThemeComponentRole("button.primary", "ButtonPrimary", "The main action button.", new ThemeComponentProperty[]
        {
            new("background", ThemeComponentValueKind.Brush, "action.primary", HoverDefaultToken: "text.accent", HasStates: true),
            new("foreground", ThemeComponentValueKind.Brush, "badge.text", HasStates: true),
            new("border", ThemeComponentValueKind.Brush, "action.primary", HasStates: true),
            new("radius", ThemeComponentValueKind.CornerRadius, "metrics.radiusSm"),
            new("borderThickness", ThemeComponentValueKind.Thickness, DefaultLiteral: "1"),
            new("shadow", ThemeComponentValueKind.Shadow),
        }),
        new ThemeComponentRole("button.secondary", "ButtonSecondary", "A neutral filled button.", new ThemeComponentProperty[]
        {
            new("background", ThemeComponentValueKind.Brush, "surface.raised", HoverDefaultToken: "surface.overlay", HasStates: true),
            new("foreground", ThemeComponentValueKind.Brush, "text.primary", HasStates: true),
            new("border", ThemeComponentValueKind.Brush, "text.muted", HasStates: true),
            new("radius", ThemeComponentValueKind.CornerRadius, "metrics.radiusSm"),
            new("borderThickness", ThemeComponentValueKind.Thickness, DefaultLiteral: "1"),
            new("shadow", ThemeComponentValueKind.Shadow),
        }),
        new ThemeComponentRole("button.ghost", "ButtonGhost", "An outlined, unfilled button.", new ThemeComponentProperty[]
        {
            new("background", ThemeComponentValueKind.Brush, DefaultLiteral: "#00FFFFFF", HasStates: true),
            new("foreground", ThemeComponentValueKind.Brush, "text.secondary", HasStates: true),
            new("border", ThemeComponentValueKind.Brush, "text.muted", HoverDefaultToken: "action.primary", HasStates: true),
            new("radius", ThemeComponentValueKind.CornerRadius, "metrics.radiusSm"),
            new("borderThickness", ThemeComponentValueKind.Thickness, DefaultLiteral: "1"),
            new("shadow", ThemeComponentValueKind.Shadow),
        }),
        new ThemeComponentRole("chip", "Chip", "Chips and tags. A squircle, never an oval pill.", new ThemeComponentProperty[]
        {
            new("background", ThemeComponentValueKind.Brush, "surface.raised"),
            new("border", ThemeComponentValueKind.Brush, "text.muted", HoverDefaultToken: "badge.background", HasStates: true),
            new("radius", ThemeComponentValueKind.CornerRadius, DefaultLiteral: "9"),
            new("borderThickness", ThemeComponentValueKind.Thickness, DefaultLiteral: "1"),
        }),
        new ThemeComponentRole("panel.floating", "PanelFloating", "Popovers and floating panels.", new ThemeComponentProperty[]
        {
            new("background", ThemeComponentValueKind.Brush, "surface.overlay"),
            new("border", ThemeComponentValueKind.Brush, "border.default"),
            new("radius", ThemeComponentValueKind.CornerRadius, "metrics.radiusLg"),
            new("borderThickness", ThemeComponentValueKind.Thickness, DefaultLiteral: "1"),
        }),
    };

    public const double MaxBorderThickness = 3;

    public static ThemeComponentRole? Find(string role) => Roles.FirstOrDefault(r => string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase));

    private static string Pascal(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    public static string ResourceKey(ThemeComponentRole role, ThemeComponentProperty property) => $"Pb{role.ResourcePrefix}{Pascal(property.Name)}";

    public static string HoverKey(ThemeComponentRole role, ThemeComponentProperty property) => ResourceKey(role, property) + "Hover";
}
