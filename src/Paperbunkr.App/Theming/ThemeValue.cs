using System;
using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Media;

namespace Paperbunkr.App.Theming;

public enum ThemeValueKind
{
    Color,
    Number,
    Text,
    Flag,

    Json,
}

public enum ThemeValueSource
{
    BuiltInFallback = 0,
    FamilyAuthored = 1,
    VariantAuthored = 2,
    UserGlobal = 3,
    UserFamily = 4,
    UserVariant = 5,
    UserComponent = 6,
    Accessibility = 7,

    Derived = 20,

    TrueBlack = 21,
}

public readonly record struct ThemeValue
{
    private ThemeValue(ThemeValueKind kind, Color color, double number, string? text, bool flag, JsonNode? json)
    {
        Kind = kind;
        Color = color;
        Number = number;
        Text = text;
        Flag = flag;
        Json = json;
    }

    public ThemeValueKind Kind { get; }

    public Color Color { get; }

    public double Number { get; }

    public string? Text { get; }

    public bool Flag { get; }

    public JsonNode? Json { get; }

    public static ThemeValue Of(Color color) => new(ThemeValueKind.Color, color, 0, null, false, null);

    public static ThemeValue Of(double number) => new(ThemeValueKind.Number, default, number, null, false, null);

    public static ThemeValue Of(string text) => new(ThemeValueKind.Text, default, 0, text, false, null);

    public static ThemeValue Of(bool flag) => new(ThemeValueKind.Flag, default, 0, null, flag, null);

    public static ThemeValue OfJson(JsonNode json) => new(ThemeValueKind.Json, default, 0, null, false, json);

    public static ThemeValue? FromLiteral(JsonNode? node, ThemeValueKind? expected = null)
    {
        if (node is not JsonValue value)
        {
            return node is null ? null : OfJson(node);
        }

        if (value.TryGetValue(out bool flag))
        {
            return Of(flag);
        }

        if (value.TryGetValue(out double number))
        {
            return Of(number);
        }

        if (value.TryGetValue(out string? text) && text is not null)
        {
            return FromText(text, expected);
        }

        return null;
    }

    public static ThemeValue FromText(string text, ThemeValueKind? expected = null)
    {
        string trimmed = text.Trim();
        if (expected is null or ThemeValueKind.Color)
        {
            bool looksLikeColor = trimmed.StartsWith('#') || expected == ThemeValueKind.Color;
            if (looksLikeColor && ThemeColorMath.TryParse(trimmed, out var color))
            {
                return Of(color);
            }
        }

        if (expected == ThemeValueKind.Number && double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
        {
            return Of(number);
        }

        if (expected == ThemeValueKind.Flag && bool.TryParse(trimmed, out bool flag))
        {
            return Of(flag);
        }

        return Of(text);
    }

    public override string ToString() => Kind switch
    {
        ThemeValueKind.Color => ThemeColorMath.ToHex(Color),
        ThemeValueKind.Number => Number.ToString("R", CultureInfo.InvariantCulture),
        ThemeValueKind.Flag => Flag ? "true" : "false",
        ThemeValueKind.Json => Json?.ToJsonString() ?? "null",
        _ => Text ?? string.Empty,
    };
}

public sealed record ResolvedToken(string Path, ThemeValue Value, ThemeValueSource Source, string? Note = null)
{
    public bool IsDerived => Source == ThemeValueSource.Derived;
}

public enum ThemeDiagnosticSeverity
{
    Information,
    Warning,
    Error,
}

public sealed record ThemeDiagnostic(
    ThemeDiagnosticSeverity Severity,
    string Code,
    string Message,
    string? PropertyPath = null,
    string? AuthoredValue = null,
    string? ResolvedValue = null,
    string? ThemeId = null,
    string? VariantId = null,
    string? ComponentId = null,
    ThemeValueSource? Source = null,
    bool FallbackUsed = false)
{
    public override string ToString() =>
        $"{Severity} {Code}{(PropertyPath is null ? string.Empty : $" [{PropertyPath}]")}: {Message}";
}

public static class ThemeDiagnosticCodes
{
    public const string InvalidJson = "TH001";
    public const string ReferenceCycle = "TH002";
    public const string UnknownReference = "TH003";
    public const string TypeMismatch = "TH004";
    public const string UnsupportedSchema = "TH005";
    public const string MissingVariant = "TH006";
    public const string InvalidValue = "TH007";
    public const string LimitExceeded = "TH008";
    public const string LowContrast = "TH020";
    public const string FallbackUsed = "TH030";
    public const string UnsafePackage = "TH040";
    public const string InvalidAsset = "TH041";
    public const string InvalidLayout = "TH050";
    public const string InvalidMotion = "TH060";
    public const string MissingProvider = "TH070";
}
