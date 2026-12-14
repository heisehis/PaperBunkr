using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using SkiaSharp;

namespace Paperbunkr.App.Theming.Runtime;

public static class ThemeSkinProjector
{
    public const string DefaultDisplayFont = "avares://Paperbunkr.App/Assets/Fonts/#Anton";
    public const string DefaultMonoFont = "Cascadia Code, Consolas, Courier New, monospace";

    private static readonly string[] SurfaceNames = { "canvas", "navigation", "recessed", "default", "raised", "overlay" };

    private static readonly (string Role, string Key)[] SizeRoles =
    {
        ("body", "PbFontSizeBody"), ("caption", "PbFontSizeCaption"), ("control", "PbFontSizeControl"),
        ("meta", "PbFontSizeMeta"), ("overline", "PbFontSizeOverline"), ("micro", "PbFontSizeMicro"),
    };

    public static void Project(ResolvedTheme theme, ThemeApplyPlan plan, ThemeMaterialBuilder materials, List<ThemeDiagnostic> diagnostics)
    {
        ProjectSurfaceMaterials(theme, plan, materials);
        ProjectComponents(theme, plan, materials);
        ProjectTypography(theme, plan, diagnostics);
        diagnostics.AddRange(materials.Diagnostics);
    }

    private static void ProjectSurfaceMaterials(ResolvedTheme theme, ThemeApplyPlan plan, ThemeMaterialBuilder materials)
    {
        foreach (string surface in SurfaceNames)
        {
            if (theme.Text("surfaces." + surface) is not { } materialName
                || ThemeVocabulary.Find("surface." + surface)?.ResourceKey is not { } resourceKey
                || materials.Build(materialName) is not { } brush)
            {
                continue;
            }

            plan.Resources[$"Pb{resourceKey}Brush"] = brush;
        }

        if (theme.Text("surfaces.selection") is { } selectionMaterial && materials.Build(selectionMaterial) is { } selectionBrush)
        {
            plan.Resources["PbSelectionBrush"] = selectionBrush;
        }
    }

    private static void ProjectComponents(ResolvedTheme theme, ThemeApplyPlan plan, ThemeMaterialBuilder materials)
    {
        foreach (var role in ThemeComponentRegistry.Roles)
        {
            foreach (var property in role.Properties)
            {
                var authored = theme.Token(ThemeTokenPaths.Component(role.Role, "normal", property.Name));
                object? normal = Limit(property, Convert(property.Kind, authored?.Value, materials) ?? Default(theme, property));
                string key = ThemeComponentRegistry.ResourceKey(role, property);
                if (normal is not null)
                {
                    plan.Resources[key] = normal;
                }

                bool styled = authored is not null && Convert(property.Kind, authored.Value, materials) is not null;
                Color? normalColor = (normal as ISolidColorBrush)?.Color;

                if (property.HoverDefaultToken is not null)
                {
                    object? hover = Convert(property.Kind, theme.Token(ThemeTokenPaths.Component(role.Role, "hover", property.Name))?.Value, materials)
                        ?? (styled && normalColor is { } c ? new SolidColorBrush(DeriveState(theme, c, "hover")) : null)
                        ?? (theme.Color(property.HoverDefaultToken) is { } fallback ? new SolidColorBrush(fallback) : null);
                    if (hover is not null)
                    {
                        plan.Resources[ThemeComponentRegistry.HoverKey(role, property)] = hover;
                    }
                }

                if (!property.HasStates)
                {
                    continue;
                }

                foreach (string state in ThemeComponentRegistry.States)
                {
                    object? value = Convert(property.Kind, theme.Token(ThemeTokenPaths.Component(role.Role, state, property.Name))?.Value, materials);

                    if (value is null && styled && normalColor is { } color && property.Name == "background")
                    {
                        value = new SolidColorBrush(DeriveState(theme, color, state));
                    }

                    if (value is IBrush brush)
                    {
                        plan.StateSkins.Add(new ThemeStateSkin(role.Role, state, property.Name, brush));
                    }
                }
            }
        }
    }

    public static Color DeriveState(ResolvedTheme theme, Color normal, string state)
    {
        if (normal.A < 16)
        {
            var ink = theme.Color("text.primary") ?? Colors.White;
            return state switch
            {
                "hover" => ThemeColorMath.WithAlpha(ink, 0x14),
                "pressed" => ThemeColorMath.WithAlpha(ink, 0x24),
                _ => normal,
            };
        }

        return state switch
        {
            "hover" => theme.IsLight ? ThemeColorMath.Darken(normal, 0.08) : ThemeColorMath.Lighten(normal, 0.10),
            "pressed" => theme.IsLight ? ThemeColorMath.Lighten(normal, 0.10) : ThemeColorMath.Darken(normal, 0.12),
            "disabled" => ThemeColorMath.WithAlpha(normal, (byte)(normal.A * 0.4)),
            _ => normal,
        };
    }

    public static object? ComponentValue(ResolvedTheme theme, string role, string propertyName, ThemeMaterialBuilder? materials)
    {
        var componentRole = ThemeComponentRegistry.Roles.FirstOrDefault(r => string.Equals(r.Role, role, StringComparison.Ordinal));
        var property = componentRole?.Properties.FirstOrDefault(p => string.Equals(p.Name, propertyName, StringComparison.Ordinal));
        if (componentRole is null || property is null)
        {
            return null;
        }

        var authored = theme.Token(ThemeTokenPaths.Component(componentRole.Role, "normal", property.Name));
        return Limit(property, Convert(property.Kind, authored?.Value, materials) ?? Default(theme, property));
    }

    private static object? Limit(ThemeComponentProperty property, object? value)
    {
        if (value is Thickness t && string.Equals(property.Name, "borderThickness", StringComparison.Ordinal))
        {
            double max = ThemeComponentRegistry.MaxBorderThickness;
            return new Thickness(Math.Min(t.Left, max), Math.Min(t.Top, max), Math.Min(t.Right, max), Math.Min(t.Bottom, max));
        }

        return value;
    }

    private static object? Default(ResolvedTheme theme, ThemeComponentProperty property)
    {
        if (property.Kind == ThemeComponentValueKind.Shadow)
        {
            return new BoxShadows();
        }

        if (property.DefaultToken is not null && theme.Token(property.DefaultToken) is { } token)
        {
            return Convert(property.Kind, token.Value, null);
        }

        return property.DefaultLiteral is not null ? Convert(property.Kind, ThemeValue.FromText(property.DefaultLiteral, property.Kind == ThemeComponentValueKind.Brush ? ThemeValueKind.Color : ThemeValueKind.Number), null) : null;
    }

    private static object? Convert(ThemeComponentValueKind kind, ThemeValue? value, ThemeMaterialBuilder? materials)
    {
        if (value is not { } v)
        {
            return null;
        }

        switch (kind)
        {
            case ThemeComponentValueKind.Brush:
                if (v.Kind == ThemeValueKind.Color)
                {
                    return new SolidColorBrush(v.Color);
                }

                return v.Kind == ThemeValueKind.Text && ThemeMaterialBuilder.MaterialName(v.Text) is { } material ? materials?.Build(material) : null;

            case ThemeComponentValueKind.CornerRadius:
                return v.Kind == ThemeValueKind.Number ? new CornerRadius(Math.Clamp(v.Number, 0, 64)) : null;

            case ThemeComponentValueKind.Thickness:
                if (v.Kind == ThemeValueKind.Number)
                {
                    return new Thickness(Math.Clamp(v.Number, 0, 64));
                }

                return v.Kind == ThemeValueKind.Text && TryParseThickness(v.Text, out var thickness) ? thickness : null;

            case ThemeComponentValueKind.Number:
                return v.Kind == ThemeValueKind.Number ? v.Number : null;

            case ThemeComponentValueKind.Shadow:
                if (v.Kind != ThemeValueKind.Text || string.IsNullOrWhiteSpace(v.Text))
                {
                    return null;
                }

                try
                {
                    return BoxShadows.Parse(v.Text);
                }
                catch (FormatException)
                {
                    return null;
                }

            default:
                return null;
        }
    }

    private static bool TryParseThickness(string? text, out Thickness thickness)
    {
        thickness = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var numbers = new List<double>();
        foreach (string part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || number < 0 || number > 128)
            {
                return false;
            }

            numbers.Add(number);
        }

        switch (numbers.Count)
        {
            case 1: thickness = new Thickness(numbers[0]); return true;
            case 2: thickness = new Thickness(numbers[0], numbers[1]); return true;
            case 4: thickness = new Thickness(numbers[0], numbers[1], numbers[2], numbers[3]); return true;
            default: return false;
        }
    }

    private static void ProjectTypography(ResolvedTheme theme, ThemeApplyPlan plan, List<ThemeDiagnostic> diagnostics)
    {
        string display = Family(theme, "display", diagnostics) ?? DefaultDisplayFont;
        string heading = Family(theme, "heading", diagnostics) ?? display;

        plan.Resources["PbDisplayFontFamily"] = new FontFamily(display);
        plan.Resources["PbHeadingFontFamily"] = new FontFamily(heading);
        plan.Resources["PbMonoFontFamily"] = new FontFamily(Family(theme, "monospace", diagnostics) ?? DefaultMonoFont);

        plan.Resources["PbFontSizeHero"] = Size(theme, "display") ?? 42d;
        plan.Resources["PbFontSizeHeading"] = Size(theme, "heading") ?? 22d;
        plan.Resources["PbDisplayFontWeight"] = Weight(theme, "display");
        plan.Resources["PbHeadingFontWeight"] = Weight(theme, "heading");

        foreach (var (role, key) in SizeRoles)
        {
            if (Size(theme, role) is { } size)
            {
                plan.Resources[key] = size;
            }
            else
            {
                plan.Removals.Add(key);
            }
        }
    }

    private static double? Size(ResolvedTheme theme, string role) =>
        theme.Number($"typography.{role}.size") is { } size && size is >= 6 and <= 96 ? size : null;

    private static FontWeight Weight(ResolvedTheme theme, string role)
    {
        if (theme.Number($"typography.{role}.weight") is { } number && number is >= 100 and <= 950)
        {
            return (FontWeight)(int)number;
        }

        return theme.Text($"typography.{role}.weight") is { } text && Enum.TryParse<FontWeight>(text, ignoreCase: true, out var weight) ? weight : FontWeight.Normal;
    }

    private static string? Family(ResolvedTheme theme, string role, List<ThemeDiagnostic> diagnostics)
    {
        if (theme.Text($"typography.{role}.family") is not { } family || string.IsNullOrWhiteSpace(family))
        {
            return null;
        }

        if (string.Equals(family.Trim(), "Bebas Neue", StringComparison.OrdinalIgnoreCase))
        {
            return "avares://Paperbunkr.App/Assets/Fonts/#Bebas Neue";
        }

        if (string.Equals(family.Trim(), "Anton", StringComparison.OrdinalIgnoreCase))
        {
            return DefaultDisplayFont;
        }

        if (string.Equals(family.Trim(), "Instrument Sans", StringComparison.OrdinalIgnoreCase))
        {
            return "avares://Paperbunkr.App/Assets/Fonts/#Instrument Sans, Segoe UI, sans-serif";
        }

        if (string.Equals(family.Trim(), "Source Serif 4", StringComparison.OrdinalIgnoreCase))
        {
            return "avares://Paperbunkr.App/Assets/Fonts/#Source Serif 4, Georgia, serif";
        }

        bool single = !family.Contains(',') && !family.Contains("://", StringComparison.Ordinal) && !family.Contains('#');
        if (single && !IsInstalled(family))
        {
            diagnostics.Add(new ThemeDiagnostic(
                ThemeDiagnosticSeverity.Warning, ThemeDiagnosticCodes.FallbackUsed,
                $"The font '{family}' is not installed; the {role} text uses the built-in font.", $"typography.{role}.family", family, ThemeId: theme.FamilyId, VariantId: theme.VariantId, FallbackUsed: true));
            return null;
        }

        return family;
    }

    private static HashSet<string>? s_installedFonts;

    internal static bool IsInstalled(string family)
    {
        try
        {
            s_installedFonts ??= new HashSet<string>(SKFontManager.Default.FontFamilies, StringComparer.OrdinalIgnoreCase);
            return s_installedFonts.Contains(family.Trim()) || family.Trim() is "Source Serif 4" or "Bebas Neue" or "Anton" or "Instrument Sans";
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or TypeInitializationException)
        {
            return true;
        }
    }
}
