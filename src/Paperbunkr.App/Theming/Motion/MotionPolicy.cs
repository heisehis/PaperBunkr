using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Paperbunkr.App.Theming;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Theming.Motion;

public enum MotionRole
{
    Acknowledge,

    Hover,

    Reveal,

    Replace,

    Travel,

    Ambient,
}

public enum EffectiveMotion
{
    Full,
    Reduced,
    Off,
}

public readonly record struct MotionSpec(TimeSpan Fade, TimeSpan Move, TimeSpan Exit, bool AllowsTransform)
{
    public static readonly MotionSpec None = new(TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, false);

    public bool Enabled => Fade > TimeSpan.Zero || Move > TimeSpan.Zero;
}

public static class MotionPolicy
{
    public const string ScaleEnvironmentVariable = "PB_MOTION_SCALE";

    private static bool? s_systemAnimationsEnabled;
    private static MotionPreferenceMode s_preference = MotionPreferenceMode.System;
    private static ThemeEffectQuality s_quality = ThemeEffectQuality.High;
    private static double s_scale = ReadScale(Environment.GetEnvironmentVariable(ScaleEnvironmentVariable));

    public static bool IsSystemPreferenceAvailable => s_systemAnimationsEnabled.HasValue;

    public static bool? SystemAnimationsEnabled => s_systemAnimationsEnabled;

    public static MotionPreferenceMode Preference => s_preference;

    public static ThemeEffectQuality EffectQuality => s_quality;

    private static double s_characterScale = 1;

    public static double TimeScale => s_scale * s_characterScale;

    public static double CharacterScale(string character) => character switch
    {
        "linear" => 0.7,
        "stepped" => 0.5,
        "slam" => 0.45,
        "draw" => 1.35,
        _ => 1.0,
    };

    private static string s_character = "spring";

    public static string Character => s_character;

    public static void SetCharacter(string character)
    {
        s_character = character;
        s_characterScale = CharacterScale(character);
    }

    internal static void SetSystemPreferenceForTests(bool? animationsEnabled) => s_systemAnimationsEnabled = animationsEnabled;

    internal static void SetTimeScaleForTests(double scale) => s_scale = scale;

    public static bool RefreshSystemPreference()
    {
        bool? previous = s_systemAnimationsEnabled;
        s_systemAnimationsEnabled = SystemMotionPreference.TryGetAnimationsEnabled(out bool enabled) ? enabled : null;
        return previous != s_systemAnimationsEnabled;
    }

    public static void SetPreference(MotionPreferenceMode preference) => s_preference = preference;

    public static void SetEffectQuality(ThemeEffectQuality quality) => s_quality = quality;

    internal static double ReadScale(string? raw) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value > 0 && double.IsFinite(value)
            ? Math.Clamp(value, 0.1, 10)
            : 1;

    public static EffectiveMotion Effective(MotionPreferenceMode preference) => Effective(preference, s_systemAnimationsEnabled);

    internal static EffectiveMotion Effective(MotionPreferenceMode preference, bool? systemAnimationsEnabled) => preference switch
    {
        MotionPreferenceMode.Full => EffectiveMotion.Full,
        MotionPreferenceMode.Reduced => EffectiveMotion.Reduced,
        MotionPreferenceMode.Off => EffectiveMotion.Off,
        _ => systemAnimationsEnabled == false ? EffectiveMotion.Reduced : EffectiveMotion.Full,
    };

    public static bool IsReducedMotion(MotionPreferenceMode preference) => Effective(preference) != EffectiveMotion.Full;

    internal static bool IsReducedMotion(MotionPreferenceMode preference, bool? systemAnimationsEnabled) =>
        Effective(preference, systemAnimationsEnabled) != EffectiveMotion.Full;

    public static MotionSpec Resolve(MotionRole role) => Resolve(role, Effective(s_preference), s_quality, s_scale * s_characterScale);

    internal static MotionSpec Resolve(MotionRole role, EffectiveMotion mode, ThemeEffectQuality quality, double scale = 1)
    {
        if (mode == EffectiveMotion.Off)
        {
            return MotionSpec.None;
        }

        if (mode == EffectiveMotion.Full && quality == ThemeEffectQuality.Performance)
        {
            if (role == MotionRole.Travel)
            {
                mode = EffectiveMotion.Reduced;
            }
            else if (role == MotionRole.Ambient)
            {
                return MotionSpec.None;
            }
        }

        var spec = mode == EffectiveMotion.Full ? FullSpec(role) : ReducedSpec(role);
        return scale == 1 ? spec : spec with { Fade = Scale(spec.Fade, scale), Move = Scale(spec.Move, scale), Exit = Scale(spec.Exit, scale) };
    }

    public static TimeSpan FlightDuration() => FlightDuration(Effective(s_preference), s_quality, s_scale * s_characterScale);

    internal static TimeSpan FlightDuration(EffectiveMotion mode, ThemeEffectQuality quality, double scale = 1) =>
        Resolve(MotionRole.Travel, mode, quality).AllowsTransform ? Scale(Ms(280), scale) : TimeSpan.Zero;

    public static bool AllowsMotion(MotionRole role) => Resolve(role).AllowsTransform;

    public static bool AllowsContinuous(bool batteryLow = false) => AllowsContinuous(Effective(s_preference), s_quality, batteryLow);

    internal static bool AllowsContinuous(EffectiveMotion mode, ThemeEffectQuality quality, bool batteryLow) =>
        mode == EffectiveMotion.Full && quality == ThemeEffectQuality.High && !batteryLow;

    private static MotionSpec FullSpec(MotionRole role) => role switch
    {
        MotionRole.Acknowledge => new(Ms(90), Ms(90), Ms(90), true),
        MotionRole.Hover => new(Ms(120), Ms(160), Ms(120), true),
        MotionRole.Reveal => new(Ms(180), Ms(180), Ms(120), true),
        MotionRole.Replace => new(Ms(160), TimeSpan.Zero, Ms(160), true),
        MotionRole.Travel => new(Ms(220), Ms(220), Ms(140), true),
        MotionRole.Ambient => new(Ms(360), Ms(360), Ms(360), true),
        _ => MotionSpec.None,
    };

    private static MotionSpec ReducedSpec(MotionRole role) => role switch
    {
        MotionRole.Acknowledge => new(Ms(90), TimeSpan.Zero, Ms(90), false),
        MotionRole.Hover => new(Ms(100), TimeSpan.Zero, Ms(100), false),
        MotionRole.Reveal => new(Ms(100), TimeSpan.Zero, Ms(80), false),
        MotionRole.Replace => new(Ms(100), TimeSpan.Zero, Ms(100), false),
        MotionRole.Travel => new(Ms(120), TimeSpan.Zero, Ms(120), false),
        _ => MotionSpec.None,
    };

    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static TimeSpan Scale(TimeSpan value, double scale) => TimeSpan.FromTicks((long)(value.Ticks * scale));
}

internal static class SystemMotionPreference
{
    private const uint SpiGetClientAreaAnimation = 0x1042;

    public static bool TryGetAnimationsEnabled(out bool enabled)
    {
        enabled = true;
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            return SystemParametersInfo(SpiGetClientAreaAnimation, 0, out enabled, 0);
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(
        uint action,
        uint uiParam,
        [MarshalAs(UnmanagedType.Bool)] out bool pvParam,
        uint fWinIni);
}
