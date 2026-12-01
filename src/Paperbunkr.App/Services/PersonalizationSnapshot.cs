using System;
using System.Text.Json.Nodes;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record PersonalizationSnapshot(
    string? Accent,
    int FontScale,
    string? HeadingFont,
    int CardElevation,
    SidebarStyle SidebarStyle,
    int FocusRingThickness,
    string? BodyFont,
    int RingStrength)
{
    public const string BlockName = "personalization";

    public const int FormatVersion = 1;

    public static PersonalizationSnapshot From(AppSettings settings) => new(
        settings.AccentOverrideHex,
        settings.FontScale,
        settings.HeadingFontFamily,
        settings.CardElevation,
        settings.SidebarStyle,
        settings.FocusRingThickness,
        settings.SelectedFontFamily,
        settings.GlowTier);

    public JsonObject ToJson() => new()
    {
        ["formatVersion"] = FormatVersion,
        ["accent"] = Accent,
        ["fontScale"] = FontScale,
        ["headingFont"] = HeadingFont,
        ["cardElevation"] = CardElevation,
        ["sidebarStyle"] = SidebarStyle.ToString(),
        ["focusRingThickness"] = FocusRingThickness,
        ["bodyFont"] = BodyFont,
        ["ringStrength"] = RingStrength,
    };

    public enum ReadResult
    {
        Absent,

        Read,

        NewerFormat,
    }

    public static ReadResult TryRead(JsonObject root, out PersonalizationSnapshot? snapshot)
    {
        snapshot = null;
        if (root[BlockName] is not JsonObject block)
        {
            return ReadResult.Absent;
        }

        if (Int(block, "formatVersion", FormatVersion) > FormatVersion)
        {
            return ReadResult.NewerFormat;
        }

        string? accent = Text(block, "accent") is { } hex && AccentColorInput.TryParseHex(hex, out var color) ? AccentColorInput.ToHex(color) : null;
        var sidebar = Enum.TryParse<SidebarStyle>(Text(block, "sidebarStyle"), ignoreCase: true, out var style) && Enum.IsDefined(style) ? style : SidebarStyle.Standard;

        snapshot = new PersonalizationSnapshot(
            accent,
            PersonalizationMath.NormalizeFontScale(Int(block, "fontScale", 100)),
            Text(block, "headingFont"),
            PersonalizationMath.NormalizeCardElevation(Int(block, "cardElevation", 1)),
            sidebar,
            PersonalizationMath.NormalizeFocusThickness(Int(block, "focusRingThickness", 1)),
            Text(block, "bodyFont"),
            ThemeService.NormalizeGlowTier(Int(block, "ringStrength", ThemeService.GlowTierNormal)));
        return ReadResult.Read;
    }

    private static string? Text(JsonObject block, string key) =>
        block[key] is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private static int Int(JsonObject block, string key, int fallback)
    {
        if (block[key] is not JsonValue value)
        {
            return fallback;
        }

        return int.TryParse(value.ToJsonString().Trim('"'), out int number) ? number : fallback;
    }
}
