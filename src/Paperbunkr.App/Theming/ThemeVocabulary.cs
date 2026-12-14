using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;

namespace Paperbunkr.App.Theming;

public enum ThemeResourceForm
{
    None,

    ColorAndBrush,

    ColorOnly,

    Number,

    CornerRadius,
}

public interface IThemeDerivationContext
{
    bool IsLight { get; }

    Color? Color(string path);

    Color? Palette(params string[] names);
}

public sealed record ThemeRole(
    string Path,
    ThemeValueKind Kind,
    ThemeResourceForm Form = ThemeResourceForm.None,
    string? ResourceKey = null,
    Func<IThemeDerivationContext, ThemeValue?>? Derive = null,
    string? Description = null);

public static class ThemeVocabulary
{
    private static readonly Color InkDark = Color.Parse("#241505");
    private static readonly Color InkLight = Color.Parse("#FFF8EC");

    private static readonly Dictionary<string, (string Dark, string Light)> ModeDefaults = new(StringComparer.Ordinal)
    {
        ["surface.canvas"] = ("#0A0B0D", "#F7F3EC"),
        ["text.primary"] = ("#ECE7DB", "#2A2620"),
        ["action.primary"] = ("#C9803F", "#985A27"),
        ["status.success"] = ("#5FA889", "#3E7A56"),
        ["status.danger"] = ("#D96C6C", "#D96C6C"),
        ["chart.series.1"] = ("#5B8DBE", "#5B8DBE"),
        ["chart.series.2"] = ("#9B7EBD", "#9B7EBD"),
        ["era.platinum"] = ("#9AA5B1", "#5F6B78"),
        ["era.golden"] = ("#D4A437", "#9A7310"),
        ["era.silver"] = ("#B8C0CC", "#6E7886"),
        ["era.bronze"] = ("#C07A45", "#96542A"),
    };

    private static ThemeValue? Default(IThemeDerivationContext c, string path) =>
        ModeDefaults.TryGetValue(path, out var pair) ? ThemeValue.Of(Color.Parse(c.IsLight ? pair.Light : pair.Dark)) : null;

    private static ThemeValue? Of(Color? color) => color is { } value ? ThemeValue.Of(value) : null;

    private static ThemeRole Legacy(string path, string resourceKey, Func<IThemeDerivationContext, ThemeValue?> derive, string description, ThemeResourceForm form = ThemeResourceForm.ColorAndBrush) =>
        new(path, ThemeValueKind.Color, form, resourceKey, derive, description);

    public static IReadOnlyList<ThemeRole> Roles { get; } = BuildRoles();

    private static readonly Dictionary<string, ThemeRole> ByPath = Roles.ToDictionary(r => r.Path, StringComparer.Ordinal);

    public static ThemeRole? Find(string path) => ByPath.TryGetValue(path, out var role) ? role : null;

    public static IReadOnlyList<string> AccentDependents { get; } = new[] { "text.accent", "action.soft", "glow.color" };

    public static IReadOnlyList<string> TrueBlackSurfaces { get; } = new[]
    {
        "surface.canvas", "surface.navigation", "surface.recessed", "surface.default", "surface.raised", "surface.overlay",
    };

    public static IReadOnlyList<(string Foreground, string Background, double Target, string Label)> ContrastPairs { get; } = new[]
    {
        ("text.primary", "surface.canvas", 4.5, "Text"),
        ("text.secondary", "surface.canvas", 4.5, "Secondary text"),
        ("text.muted", "surface.canvas", 3.0, "Muted text"),
        ("action.primary", "surface.canvas", 4.5, "Accent"),
        ("text.accent", "surface.canvas", 4.5, "Accent text"),
        ("text.primary", "surface.raised", 4.5, "Text on cards"),
        ("badge.text", "badge.background", 4.5, "Badge text"),
        ("status.success", "surface.canvas", 3.0, "Success"),
        ("status.danger", "surface.canvas", 3.0, "Danger"),
        ("border.default", "surface.canvas", 1.2, "Borders"),
    };

    private static List<ThemeRole> BuildRoles()
    {
        var roles = new List<ThemeRole>
        {
            Legacy("surface.canvas", "Bg", c => Of(c.Palette("canvas", "background", "bg")) ?? Default(c, "surface.canvas"), "The app background."),
            Legacy("surface.navigation", "Chrome", c => Of(Blend(c, "surface.canvas", "text.primary", 0.045)), "Navigation rail, title bar and other chrome."),
            Legacy("border.default", "Border", c => Of(Blend(c, "surface.canvas", "text.primary", 0.16)), "Hairlines and control outlines."),
            Legacy("text.primary", "Text", c => Of(c.Palette("ink", "text", "foreground")) ?? Default(c, "text.primary"), "Body text."),
            Legacy("text.secondary", "TextMuted", c => Of(Blend(c, "text.primary", "surface.canvas", 0.28)), "Secondary text."),
            Legacy("text.muted", "TextFaint", DeriveMutedText, "Captions and hints."),
            Legacy("action.primary", "Accent", c => Of(c.Palette("accent", "primary")) ?? Default(c, "action.primary"), "The accent: primary buttons, selection, links."),
            Legacy("text.accent", "AccentText", c => Adjust(c, "action.primary", "surface.canvas", 4.5), "The accent as a text colour, held to 4.5:1 on the background."),
            Legacy("action.soft", "AccentSoft", c => Alpha(c, "action.primary", 0x29), "A translucent accent wash."),
            Legacy("badge.background", "Badge", c => Of(c.Palette("badge", "highlight")) ?? Of(c.Color("action.primary")), "Badge fill."),
            Legacy("badge.text", "BadgeText", c => OnFill(c, "badge.background"), "Text on a badge."),
            Legacy("status.success", "Success", c => Of(c.Palette("success", "positive")) ?? Default(c, "status.success"), "Success, connected, done."),
            Legacy("chart.series.1", "ChartBlue", c => Of(c.Palette("chart1", "chartBlue")) ?? Default(c, "chart.series.1"), "First categorical chart colour."),
            Legacy("chart.series.2", "ChartViolet", c => Of(c.Palette("chart2", "chartViolet")) ?? Default(c, "chart.series.2"), "Second categorical chart colour."),
            Legacy("surface.recessed", "Surface0", DeriveRecessed, "The deepest surface (wells, the hero vignette)."),
            Legacy("surface.default", "Surface1", c => Of(c.Color("surface.canvas")), "Panels and toolbars."),
            Legacy("surface.raised", "Surface2", c => Of(c.Color("surface.navigation")), "Cards on a panel."),
            Legacy("surface.overlay", "Surface3", c => Of(Blend(c, "surface.canvas", "text.primary", 0.09)), "Popovers, dialogs, floating panels."),
            Legacy("glow.color", "Glow", c => Alpha(c, "text.accent", 0x66), "Hover and focus glow."),
            Legacy("hero.gradient.start", "HeroGradientStart", DeriveHeroStart, "Hero vignette, transparent stop.", ThemeResourceForm.ColorOnly),
            Legacy("hero.gradient.end", "HeroGradientEnd", DeriveHeroEnd, "Hero vignette, opaque stop.", ThemeResourceForm.ColorOnly),
            Legacy("hero.scrim", "HeroScrim", c => Of(Color.Parse(c.IsLight ? "#1F000000" : "#59000000")), "The Home hero's muting scrim.", ThemeResourceForm.ColorOnly),

            Legacy("era.platinum", "EraPlatinum", c => Default(c, "era.platinum"), "Continuity timeline: Platinum Age."),
            Legacy("era.golden", "EraGolden", c => Default(c, "era.golden"), "Continuity timeline: Golden Age."),
            Legacy("era.silver", "EraSilver", c => Default(c, "era.silver"), "Continuity timeline: Silver Age."),
            Legacy("era.bronze", "EraBronze", c => Default(c, "era.bronze"), "Continuity timeline: Bronze Age."),
            Legacy("era.modern", "EraModern", c => Of(c.Color("action.primary")), "Continuity timeline: Modern Age (follows the accent)."),

            new("era.platinum.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "EraPlatinumSoft", c => Alpha(c, "era.platinum", 0x2E)),
            new("era.golden.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "EraGoldenSoft", c => Alpha(c, "era.golden", 0x2E)),
            new("era.silver.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "EraSilverSoft", c => Alpha(c, "era.silver", 0x2E)),
            new("era.bronze.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "EraBronzeSoft", c => Alpha(c, "era.bronze", 0x2E)),
            new("era.modern.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "EraModernSoft", c => Alpha(c, "era.modern", 0x2E)),

            new("status.danger", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "Danger", DeriveDanger, "Errors and destructive actions."),
            new("status.warning", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "Warning", c => Of(c.Palette("warning", "caution")) ?? Of(c.Color("badge.background")), "Warnings and things needing attention."),
            new("status.info", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "Info", c => Of(c.Palette("info")) ?? Of(c.Color("chart.series.1")), "Neutral information."),
            new("status.success.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "SuccessSoft", c => Alpha(c, "status.success", 0x2E)),
            new("status.danger.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "DangerSoft", c => Alpha(c, "status.danger", 0x2E)),
            new("status.warning.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "WarningSoft", c => Alpha(c, "status.warning", 0x2E)),
            new("status.info.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "InfoSoft", c => Alpha(c, "status.info", 0x2E)),
            new("badge.soft", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "BadgeSoft", c => Alpha(c, "badge.background", 0x2E)),
            new("progress.fill", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "Progress", c => Of(c.Color("badge.background")), "Progress bars, rings and arcs (the badge gold unless a theme retunes it)."),
            new("progress.track", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ProgressTrack", c => Of(c.Color("border.default")), "The empty part of a progress bar or ring."),

            new("text.inverse", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "TextInverse", c => Of(c.Color("surface.canvas")), "Text on a surface filled with the text colour."),
            new("border.strong", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "BorderStrong", c => Of(Blend(c, "border.default", "text.primary", 0.35))),
            new("border.focus", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "Focus", c => Of(c.Color("text.accent"))),
            new("action.primaryText", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "OnAccent", c => OnFill(c, "action.primary"), "Text on an accent-filled control."),
            new("action.hover", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "AccentHover", c => Shift(c, "action.primary", 0.10)),
            new("action.pressed", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "AccentPressed", c => Shift(c, "action.primary", -0.12)),
            new("action.disabled", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "AccentDisabled", c => Alpha(c, "action.primary", 0x66)),
            new("selection.background", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "Selection", c => Of(c.Color("action.soft"))),
            new("selection.foreground", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "SelectionText", c => Of(c.Color("text.primary"))),
            new("focus.ring", ThemeValueKind.Color, ThemeResourceForm.None, null, c => Alpha(c, "glow.color", 0x99)),

            new("chart.series.3", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ChartSeries3", c => Of(c.Color("status.success"))),
            new("chart.series.4", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ChartSeries4", c => Of(c.Color("badge.background"))),
            new("chart.series.5", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ChartSeries5", c => Of(c.Color("action.primary"))),
            new("chart.series.6", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ChartSeries6", c => Of(c.Color("status.danger"))),

            new("reader.chrome.background", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ReaderChrome", c => Of(c.Color("surface.raised"))),
            new("reader.chrome.border", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ReaderBorder", c => Of(c.Color("border.default"))),
            new("reader.chrome.text", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ReaderText", c => Of(c.Color("text.primary"))),
            new("reader.chrome.textMuted", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ReaderTextMuted", c => Of(c.Color("text.secondary"))),
            new("reader.background.page", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ReaderPage", c => Of(c.Color("surface.default")), "What 'Match app' gives a book page as its background."),
            new("reader.background.text", ThemeValueKind.Color, ThemeResourceForm.ColorAndBrush, "ReaderPageText", c => Of(c.Color("text.primary")), "What 'Match app' gives a book page as its text colour."),

            new("metrics.spacingUnit", ThemeValueKind.Number, ThemeResourceForm.Number, "SpacingUnit", _ => ThemeValue.Of(4)),
            new("metrics.radius", ThemeValueKind.Number, ThemeResourceForm.CornerRadius, "Radius", _ => ThemeValue.Of(7)),
            new("metrics.radiusSm", ThemeValueKind.Number, ThemeResourceForm.CornerRadius, "RadiusSm", _ => ThemeValue.Of(5)),
            new("metrics.radiusLg", ThemeValueKind.Number, ThemeResourceForm.CornerRadius, "RadiusLg", _ => ThemeValue.Of(14)),

            new("metrics.scrollbarWidth", ThemeValueKind.Number, ThemeResourceForm.Number, "ScrollbarWidth"),
            new("metrics.scrollbarThumbOpacity", ThemeValueKind.Number, ThemeResourceForm.Number, "ScrollbarThumbOpacity"),

            new("settings.windowBackdrop", ThemeValueKind.Text, Derive: _ => ThemeValue.Of("None")),
            new("settings.matrixGlyphs", ThemeValueKind.Json),
        };

        roles.AddRange(ThemePersonality.Roles);

        return roles;
    }

    private static Color? Blend(IThemeDerivationContext c, string from, string to, double amount) =>
        c.Color(from) is { } a && c.Color(to) is { } b ? ThemeColorMath.Opaque(ThemeColorMath.Mix(a, b, amount)) : null;

    private static ThemeValue? Alpha(IThemeDerivationContext c, string path, byte alpha) =>
        c.Color(path) is { } color ? ThemeValue.Of(ThemeColorMath.WithAlpha(color, alpha)) : null;

    private static ThemeValue? Adjust(IThemeDerivationContext c, string foreground, string background, double target) =>
        c.Color(foreground) is { } fg && c.Color(background) is { } bg ? ThemeValue.Of(ThemeColorMath.AdjustForContrast(fg, bg, target)) : null;

    private static ThemeValue? OnFill(IThemeDerivationContext c, string fill) =>
        c.Color(fill) is { } background ? ThemeValue.Of(ThemeColorMath.ReadableOn(background, InkDark, InkLight)) : null;

    private static ThemeValue? Shift(IThemeDerivationContext c, string path, double amount)
    {
        if (c.Color(path) is not { } color)
        {
            return null;
        }

        bool lighten = c.IsLight ? amount < 0 : amount > 0;
        double magnitude = Math.Abs(amount);
        return ThemeValue.Of(lighten ? ThemeColorMath.Lighten(color, magnitude) : ThemeColorMath.Darken(color, magnitude));
    }

    private static ThemeValue? DeriveMutedText(IThemeDerivationContext c)
    {
        if (Blend(c, "text.primary", "surface.canvas", 0.52) is not { } muted || c.Color("surface.canvas") is not { } canvas)
        {
            return null;
        }

        return ThemeValue.Of(ThemeColorMath.AdjustForContrast(muted, canvas, 3.0));
    }

    private static ThemeValue? DeriveRecessed(IThemeDerivationContext c)
    {
        if (c.Color("surface.canvas") is not { } canvas)
        {
            return null;
        }

        return c.IsLight
            ? Of(Blend(c, "surface.canvas", "text.primary", 0.07))
            : ThemeValue.Of(ThemeColorMath.Opaque(ThemeColorMath.Darken(canvas, 0.6)));
    }

    private static ThemeValue? DeriveHeroStart(IThemeDerivationContext c) =>
        c.IsLight ? Alpha(c, "surface.canvas", 0x00) : ThemeValue.Of(Color.Parse("#00000000"));

    private static ThemeValue? DeriveHeroEnd(IThemeDerivationContext c) =>
        c.IsLight ? Of(c.Color("surface.canvas")) : Of(c.Color("surface.recessed"));

    private static ThemeValue? DeriveDanger(IThemeDerivationContext c)
    {
        if (c.Palette("danger", "error", "negative") is { } authored)
        {
            return ThemeValue.Of(authored);
        }

        var red = Color.Parse("#D96C6C");
        return c.Color("surface.canvas") is { } canvas && c.IsLight ? ThemeValue.Of(ThemeColorMath.AdjustForContrast(red, canvas, 4.5)) : ThemeValue.Of(red);
    }
}
