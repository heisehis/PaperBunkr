using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Theming;

public static class PersonalityAxes
{
    public static readonly IReadOnlyList<string> SplashEffects = new[]
    {
        "dots", "ticker", "arcade-grid", "blueprint-draft", "matrix-rain", "screentone-impact", "kraft-fiber",
        "golden-sunburst", "crimson-ink", "risograph-register", "dune-heat", "reading-lamplight", "abyss-current",
        "tokyo-neon", "sunset-marquee", "canopy-leaves", "nordic-snow", "graphite-hatch", "windows-ribbon",
        "daylight-paper", "colorblind-signal", "contrast-hardline",
    };

    public static readonly IReadOnlyList<string> Rail = new[] { "left", "top" };

    public static readonly IReadOnlyList<string> Header = new[] { "flat", "ruled", "masthead", "hud", "sheet", "terminal" };

    public static readonly IReadOnlyList<string> Stage = new[] { "flat", "front-page", "cabinet", "drawing", "terminal", "panel" };

    public static readonly IReadOnlyList<string> Dialog = new[] { "card", "sheet", "neon", "titleblock", "terminal", "speech", "frosted", "deco", "marquee" };

    public static readonly IReadOnlyList<string> CoverFrame = new[] { "bare", "mat", "neon", "dashed-marks", "outline-shadow", "frost", "gilt", "polaroid" };

    public static readonly IReadOnlyList<string> CoverArtFilter = new[] { "none", "grayscale", "tint" };

    public static readonly IReadOnlyList<string> TypeCaps = new[] { "none", "upper", "lower" };

    public static readonly IReadOnlyList<string> MotionCharacter = new[] { "spring", "linear", "stepped", "slam", "draw" };

    public static readonly IReadOnlyList<string> Ambient = new[] { "none", "grain", "halftone", "scanlines", "grid", "dots", "rain", "snow", "aurora", "dust", "rays", "drizzle" };

    public static readonly IReadOnlyList<string> Ring = new[] { "glow", "double", "pixel", "dashed", "outline", "hard" };

    public static readonly IReadOnlyList<string> Progress = new[] { "smooth", "segmented", "thick" };

    public const double DefaultIconWeight = 1.75;

    public const double BoldIconWeight = 2.3;

    public const double MinIconWeight = 1.0;

    public const double MaxIconWeight = 3.0;

    public const int MinGridColumns = 4;

    public const int MaxGridColumns = 12;
}

public sealed record ThemePersonality
{
    public string Rail { get; init; } = "left";

    public string Header { get; init; } = "flat";

    public string Stage { get; init; } = "flat";

    public string Dialog { get; init; } = "card";

    public string CoverFrame { get; init; } = "bare";

    public string CoverArtFilter { get; init; } = "none";

    public int GridColumns { get; init; }

    public double IconWeight { get; init; } = PersonalityAxes.DefaultIconWeight;

    public string TypeCaps { get; init; } = "none";

    public double TypeTracking { get; init; }

    public string MotionCharacter { get; init; } = "spring";

    public string Ambient { get; init; } = "none";

    public string Ring { get; init; } = "glow";

    public string Progress { get; init; } = "smooth";

    public string SplashEffect { get; init; } = "dots";

    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();

    public static ThemePersonality Default { get; } = new();

    public bool IsDefault =>
        Rail == "left" && Header == "flat" && Stage == "flat" && Dialog == "card" && CoverFrame == "bare" && CoverArtFilter == "none"
        && GridColumns == 0 && Math.Abs(IconWeight - PersonalityAxes.DefaultIconWeight) < 0.001 && TypeCaps == "none" && Math.Abs(TypeTracking) < 0.001
        && MotionCharacter == "spring" && Ambient == "none" && Ring == "glow" && Progress == "smooth" && SplashEffect == "dots";

    public IReadOnlyList<string> Classes
    {
        get
        {
            var classes = new List<string>();
            Add(classes, "pbRail", Rail, "left");
            Add(classes, "pbHeader", Header, "flat");
            Add(classes, "pbStage", Stage, "flat");
            Add(classes, "pbDialog", Dialog, "card");
            Add(classes, "pbCover", CoverFrame, "bare");
            Add(classes, "pbArt", CoverArtFilter, "none");
            Add(classes, "pbCaps", TypeCaps, "none");
            Add(classes, "pbMotion", MotionCharacter, "spring");
            Add(classes, "pbAmbient", Ambient, "none");
            Add(classes, "pbRing", Ring, "glow");
            Add(classes, "pbProgress", Progress, "smooth");
            if (IconWeight >= PersonalityAxes.BoldIconWeight)
            {
                classes.Add("pbIconBold");
            }

            return classes;
        }
    }

    public static IReadOnlyList<ThemeRole> Roles { get; } = BuildRoles();

    public static ThemePersonality FromResolved(ResolvedTheme theme)
    {
        var issues = new List<string>();

        string Pick(string path, IReadOnlyList<string> allowed, string fallback)
        {
            string? raw = theme.Text(path);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return fallback;
            }

            string value = raw.Trim().ToLowerInvariant();
            if (allowed.Contains(value))
            {
                return value;
            }

            issues.Add($"{path}: '{raw}' is not one of {string.Join(", ", allowed)}; using '{fallback}'.");
            return fallback;
        }

        double weight = theme.Number("personality.icon.weight") ?? PersonalityAxes.DefaultIconWeight;
        if (weight < PersonalityAxes.MinIconWeight || weight > PersonalityAxes.MaxIconWeight)
        {
            issues.Add($"personality.icon.weight: {weight} is outside {PersonalityAxes.MinIconWeight} to {PersonalityAxes.MaxIconWeight}; clamped.");
            weight = Math.Clamp(weight, PersonalityAxes.MinIconWeight, PersonalityAxes.MaxIconWeight);
        }

        int columns = (int)Math.Round(theme.Number("personality.grid.columns") ?? 0);
        if (columns != 0 && (columns < PersonalityAxes.MinGridColumns || columns > PersonalityAxes.MaxGridColumns))
        {
            issues.Add($"personality.grid.columns: {columns} is outside {PersonalityAxes.MinGridColumns} to {PersonalityAxes.MaxGridColumns}; using the default.");
            columns = 0;
        }

        return new ThemePersonality
        {
            Rail = Pick("personality.chrome.rail", PersonalityAxes.Rail, "left"),
            Header = Pick("personality.chrome.header", PersonalityAxes.Header, "flat"),
            Stage = Pick("personality.chrome.stage", PersonalityAxes.Stage, "flat"),
            Dialog = Pick("personality.chrome.dialog", PersonalityAxes.Dialog, "card"),
            CoverFrame = Pick("personality.cover.frame", PersonalityAxes.CoverFrame, "bare"),
            CoverArtFilter = Pick("personality.cover.artFilter", PersonalityAxes.CoverArtFilter, "none"),
            GridColumns = columns,
            IconWeight = weight,
            TypeCaps = Pick("personality.type.caps", PersonalityAxes.TypeCaps, "none"),
            TypeTracking = Math.Clamp(theme.Number("personality.type.tracking") ?? 0, -2, 8),
            MotionCharacter = Pick("personality.motion.character", PersonalityAxes.MotionCharacter, "spring"),
            Ambient = Pick("personality.ambient.kind", PersonalityAxes.Ambient, "none"),
            Ring = Pick("personality.ring.style", PersonalityAxes.Ring, "glow"),
            Progress = Pick("personality.progress.form", PersonalityAxes.Progress, "smooth"),
            SplashEffect = Pick("personality.splash.effect", PersonalityAxes.SplashEffects, "dots"),
            Issues = issues,
        };
    }

    private static void Add(List<string> classes, string prefix, string value, string defaultValue)
    {
        if (!string.Equals(value, defaultValue, StringComparison.Ordinal))
        {
            classes.Add(prefix + ToPascal(value));
        }
    }

    private static string ToPascal(string value) =>
        string.Concat(value.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static List<ThemeRole> BuildRoles()
    {
        static ThemeRole Text(string path, string defaultValue, string description) =>
            new(path, ThemeValueKind.Text, ThemeResourceForm.None, null, _ => ThemeValue.Of(defaultValue), description);

        static ThemeRole Number(string path, double defaultValue, string description) =>
            new(path, ThemeValueKind.Number, ThemeResourceForm.None, null, _ => ThemeValue.Of(defaultValue), description);

        return new List<ThemeRole>
        {
            Text("personality.chrome.rail", "left", "Navigation rail: left (icons, expands on hover) or top (labelled strip)."),
            Text("personality.chrome.header", "flat", "Screen header treatment: flat, ruled, masthead, hud, sheet or terminal."),
            Text("personality.chrome.stage", "flat", "Library stage treatment: flat, front-page, cabinet, drawing, terminal or panel."),
            Text("personality.chrome.dialog", "card", "Dialog frame: card, sheet, neon, titleblock, terminal or speech."),
            Text("personality.cover.frame", "bare", "Cover framing: bare, mat, neon, dashed-marks or outline-shadow."),
            Text("personality.cover.artFilter", "none", "Cover art filter: none, grayscale or tint."),
            Number("personality.grid.columns", 0, "Library grid columns (0 follows the window and density setting)."),
            Number("personality.icon.weight", PersonalityAxes.DefaultIconWeight, "Icon stroke weight, 1 to 3."),
            Text("personality.type.caps", "none", "Capitalisation of tabs, buttons and titles: none, upper or lower."),
            Number("personality.type.tracking", 0, "Extra letter spacing for tabs, buttons and titles, in tenths of an em."),
            Text("personality.motion.character", "spring", "Motion character: spring, linear, stepped, slam or draw."),
            Text("personality.ambient.kind", "none", "One static ambient layer: none, grain, halftone, scanlines, grid, dots or rain."),
            Text("personality.ring.style", "glow", "Focus, selection and progress ring style: glow, double, pixel, dashed, outline or hard."),
            Text("personality.progress.form", "smooth", "Progress bar form: smooth, segmented or thick."),
            Text("personality.splash.effect", "dots", "A distinct, restrained splash illustration: one visual signature per built-in theme."),
        };
    }
}

public static class PersonalityRuntime
{
    private static ThemePersonality _current = ThemePersonality.Default;

    public static event Action<ThemePersonality>? Changed;

    public static ThemePersonality Current => _current;

    public static void Set(ThemePersonality personality)
    {
        if (ReferenceEquals(personality, _current) || personality.Equals(_current))
        {
            return;
        }

        _current = personality;
        Changed?.Invoke(personality);
    }

    public static void Reset() => _current = ThemePersonality.Default;
}
