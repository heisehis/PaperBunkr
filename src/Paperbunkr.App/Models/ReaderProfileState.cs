using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ReaderProfileState(
    ImageFitMode? FitMode = null,
    bool? AutoRotate = null,
    PageLayoutMode? PageLayoutMode = null,
    PageTransitionStyle? PageTransitionStyle = null,
    int? PageTransitionDurationMs = null,
    double? Brightness = null,
    double? Contrast = null,
    double? Saturation = null,
    double? Gamma = null,
    ImageBackgroundMode? ImageBackgroundMode = null,
    string? BackgroundColor = null,
    string? BackgroundTexture = null,
    bool? PageMarginEnabled = null,
    double? PageMarginPercentWidth = null,
    bool? ReaderAutoHideChrome = null,
    ReaderChromeHoverMode? ReaderChromeHoverMode = null,
    TapZoneLayout? PagedTapZoneLayout = null,
    TapZoneInvert? PagedTapZoneInvert = null,
    TapZoneLayout? ContinuousTapZoneLayout = null,
    TapZoneInvert? ContinuousTapZoneInvert = null,
    bool? ShowSessionHud = null,
    bool? WarmShiftEnabled = null,
    int? WarmShiftStrength = null,
    bool? GuidedView = null,
    bool? AutoLevels = null,
    int? Sharpen = null,
    bool? AutoCrop = null,
    bool? ReaderBookLook = null,
    ReaderPageFrameStyle? PageFrameStyle = null);

public static class ReaderProfileStateJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(ReaderProfileState state) => JsonSerializer.Serialize(state, Options);

    public static ReaderProfileState Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new ReaderProfileState();
        }

        try
        {
            return JsonSerializer.Deserialize<ReaderProfileState>(json, Options) ?? new ReaderProfileState();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return new ReaderProfileState();
        }
    }
}
