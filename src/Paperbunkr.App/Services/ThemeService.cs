using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using FluentAvalonia.Styling;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using SkiaSharp;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    public const string DefaultThemeKey = "default";

    public event Action? ThemeApplied;

    public event Action<string>? WindowBackdropRequested;

    private readonly Dictionary<string, Bitmap> _iconCache = new();
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Func<DateTimeOffset> _now;

    public static bool IsLightThemeActive
        => Application.Current is { } app && app.Resources.TryGetResource("PbThemeIsLight", null, out var value) && value is true;

    public event Action? ScheduledThemeCrossfadeRequested;

    public string GetActiveThemeKey()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().ActiveThemeKey;
    }

    public static bool IsMatrixRainTheme(string? themeKey)
    {
        if (string.IsNullOrEmpty(themeKey))
        {
            return false;
        }

        var (family, variant) = Theming.ThemeDocument.SplitKey(themeKey);
        return string.Equals(family, "matrix", StringComparison.OrdinalIgnoreCase)
            && (variant is null || string.Equals(variant, "dark", StringComparison.OrdinalIgnoreCase));
    }

    private IPlatformSettings? _subscribedPlatformSettings;
    private EventHandler<PlatformColorValues>? _followSystemHandler;
    private DispatcherTimer? _scheduledCheckTimer;

    public void InitializeAutoMode()
    {
        TeardownAutoMode();

        using var context = _contextFactory();
        var mode = context.GetOrCreateAppSettings().ThemeAutoMode;

        switch (mode)
        {
            case Data.Entities.ThemeAutoMode.FollowSystem:
                SubscribeFollowSystem();
                break;
            case Data.Entities.ThemeAutoMode.Scheduled:
                StartScheduledCheck();
                break;
        }
    }

    private void TeardownAutoMode()
    {
        if (_subscribedPlatformSettings is not null && _followSystemHandler is not null)
        {
            _subscribedPlatformSettings.ColorValuesChanged -= _followSystemHandler;
        }
        _subscribedPlatformSettings = null;
        _followSystemHandler = null;

        _scheduledCheckTimer?.Stop();
        _scheduledCheckTimer = null;
    }

    private void SubscribeFollowSystem()
    {
        if (Application.Current?.PlatformSettings is not { } settings)
        {
            return;
        }

        _followSystemHandler = (_, e) => OnPlatformColorValuesChanged(e);
        settings.ColorValuesChanged += _followSystemHandler;
        _subscribedPlatformSettings = settings;

        ApplyFollowSystemVariant(settings.GetColorValues().ThemeVariant);
    }

    private void OnPlatformColorValuesChanged(PlatformColorValues e)
    {
        Dispatcher.UIThread.Post(() => ApplyFollowSystemVariant(e.ThemeVariant));
    }

    private void ApplyFollowSystemVariant(PlatformThemeVariant variant)
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        if (settings.ThemeAutoMode != Data.Entities.ThemeAutoMode.FollowSystem)
        {
            return;
        }

        string? key = AutoSwitchTarget(settings, wantLight: variant == PlatformThemeVariant.Light);
        if (key is not null)
        {
            ApplyTheme(key);
        }
    }

    private void StartScheduledCheck()
    {
        _scheduledCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _scheduledCheckTimer.Tick += (_, _) => CheckScheduledSwitch();
        _scheduledCheckTimer.Start();
        CheckScheduledSwitch();
    }

    private void CheckScheduledSwitch()
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        if (settings.ThemeAutoMode != Data.Entities.ThemeAutoMode.Scheduled)
        {
            return;
        }

        int hour = _now().Hour;
        bool isDarkPeriod = IsDarkPeriod(hour, settings.ThemeScheduledDarkHour, settings.ThemeScheduledLightHour);

        string? targetKey = AutoSwitchTarget(settings, wantLight: !isDarkPeriod);
        if (targetKey is not null && targetKey != settings.ActiveThemeKey)
        {
            ScheduledThemeCrossfadeRequested?.Invoke();
            ApplyTheme(targetKey);
        }

        if (settings.TrueBlackAutoHour == hour && !settings.TrueBlackDark)
        {
            SetTrueBlackDark(true);
        }
    }

    public static bool IsDarkPeriod(int hour, int darkHour, int lightHour) => darkHour <= lightHour
        ? hour >= darkHour && hour < lightHour
        : hour >= darkHour || hour < lightHour;

    public void SetThemeAutoMode(Data.Entities.ThemeAutoMode mode)
    {
        using (var context = _contextFactory())
        {
            context.GetOrCreateAppSettings().ThemeAutoMode = mode;
            context.SaveChanges();
        }

        InitializeAutoMode();
        SaveSplashSnapshot();
    }

    public Data.Entities.ThemeAutoMode GetThemeAutoMode()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().ThemeAutoMode;
    }

    public (int DarkHour, int LightHour) GetThemeScheduleHours()
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        return (settings.ThemeScheduledDarkHour, settings.ThemeScheduledLightHour);
    }

    public void SetThemeScheduleHours(int darkHour, int lightHour)
    {
        using (var context = _contextFactory())
        {
            var settings = context.GetOrCreateAppSettings();
            settings.ThemeScheduledDarkHour = Math.Clamp(darkHour, 0, 23);
            settings.ThemeScheduledLightHour = Math.Clamp(lightHour, 0, 23);
            context.SaveChanges();
        }

        CheckScheduledSwitch();
        SaveSplashSnapshot();
    }

    public int? GetTrueBlackAutoHour()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().TrueBlackAutoHour;
    }

    public void SetTrueBlackAutoHour(int? hour)
    {
        using var context = _contextFactory();
        context.GetOrCreateAppSettings().TrueBlackAutoHour = hour is null ? null : Math.Clamp(hour.Value, 0, 23);
        context.SaveChanges();
    }

    public bool GetTrueBlackDark()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().TrueBlackDark;
    }

    public event Action? MatrixRainEnabledChanged;

    public bool GetMatrixRainEnabled()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().MatrixRainEnabled;
    }

    public void SetMatrixRainEnabled(bool enabled)
    {
        using (var context = _contextFactory())
        {
            var settings = context.GetOrCreateAppSettings();
            settings.MatrixRainEnabled = enabled;
            context.SaveChanges();
        }

        MatrixRainEnabledChanged?.Invoke();
    }

    public string? GetAccentOverrideHex()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().AccentOverrideHex;
    }

    public static BoxShadows BuildGlowRingInset(Color glowColor, int tier, double thickness = 1) =>
        NormalizeGlowTier(tier) switch
        {
            GlowTierOff => default,
            GlowTierSubtle => new BoxShadows(new BoxShadow { Spread = 1.5 * thickness, IsInset = true, Color = Color.FromArgb(0x66, glowColor.R, glowColor.G, glowColor.B) }),
            GlowTierVivid => new BoxShadows(new BoxShadow { Spread = 2 * thickness, IsInset = true, Color = Color.FromArgb(0xE6, glowColor.R, glowColor.G, glowColor.B) }),
            _ => new BoxShadows(new BoxShadow { Spread = 2 * thickness, IsInset = true, Color = Color.FromArgb(0x99, glowColor.R, glowColor.G, glowColor.B) }),
        };

    public const int GlowTierOff = 0;
    public const int GlowTierSubtle = 1;
    public const int GlowTierNormal = 2;
    public const int GlowTierVivid = 3;

    private static int _glowTier = GlowTierNormal;
    private static Color? _glowColor;

    public static int NormalizeGlowTier(int tier) => tier is >= GlowTierOff and <= GlowTierVivid ? tier : GlowTierNormal;

    private static string _ringStyle = "glow";

    public static BoxShadows BuildStyledRing(Color glowColor, int tier, double thickness, string style)
    {
        if (NormalizeGlowTier(tier) == GlowTierOff)
        {
            return default;
        }

        BoxShadow Solid(byte alpha, double spread, double x = 0, double y = 0, double blur = 0) => new()
        {
            OffsetX = x,
            OffsetY = y,
            Blur = blur,
            Spread = spread * thickness,
            Color = Color.FromArgb(alpha, glowColor.R, glowColor.G, glowColor.B),
        };

        return style switch
        {
            "double" => new BoxShadows(Solid(0xFF, 2), new[] { Solid(0x66, 5) }),
            "pixel" => new BoxShadows(Solid(0xFF, 2), new[] { Solid(0x99, 4), Solid(0x44, 6) }),
            "hard" => new BoxShadows(Solid(0xFF, 1), new[] { Solid(0xFF, 0, 4, 4) }),
            "dashed" or "outline" => new BoxShadows(Solid(0xFF, 2)),
            _ => BuildGlowRing(glowColor, tier, thickness),
        };
    }

    public static BoxShadows BuildGlowRing(Color glowColor, int tier, double thickness = 1)
    {
        BoxShadow Ring(Color c, byte alpha, double spread, double blur = 0) => new()
        {
            OffsetX = 0,
            OffsetY = 0,
            Blur = blur,
            Spread = spread * thickness,
            Color = Color.FromArgb(alpha, c.R, c.G, c.B),
        };

        return NormalizeGlowTier(tier) switch
        {
            GlowTierOff => default,
            GlowTierSubtle => new BoxShadows(Ring(glowColor, 0x66, 2)),
            GlowTierVivid => new BoxShadows(Ring(glowColor, 0xE6, 4), new[] { Ring(glowColor, 0x80, 0, 12) }),
            _ => new BoxShadows(Ring(glowColor, 0x99, 4)),
        };
    }

    internal static void ApplyDensityResources(int preset)
    {
        if (Application.Current is null)
        {
            return;
        }

        var values = DensityPresets.For(preset);
        var resources = Application.Current.Resources;
        resources["PbListRowPadding"] = values.ListRowPadding;
        resources["PbDetailsRowPadding"] = values.DetailsRowPadding;
        resources["PbSidebarItemPadding"] = values.SidebarItemPadding;
    }

    public int GetDensityPreset()
    {
        using var context = _contextFactory();
        return DensityPresets.Normalize(context.GetOrCreateAppSettings().DensityPreset);
    }

    public void ApplyDensity(int preset)
    {
        preset = DensityPresets.Normalize(preset);
        ApplyDensityResources(preset);

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.DensityPreset = preset;
        context.SaveChanges();
    }

    public int GetGlowTier()
    {
        using var context = _contextFactory();
        return NormalizeGlowTier(context.GetOrCreateAppSettings().GlowTier);
    }

    public void ApplyGlowTier(int tier)
    {
        _glowTier = NormalizeGlowTier(tier);
        if (_glowColor is { } color && Application.Current is not null)
        {
            Application.Current.Resources["PbGlowRing"] = BuildStyledRing(color, _glowTier, FocusThicknessFactor, _ringStyle);
            Application.Current.Resources["PbGlowRingInset"] = BuildGlowRingInset(color, _glowTier, FocusThicknessFactor);
        }

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.GlowTier = _glowTier;
        context.SaveChanges();
    }

    private static readonly (string Key, string Dark, string Light)[] s_eraDefaults =
    {
        ("Platinum", "#9AA5B1", "#5F6B78"),
        ("Golden", "#D4A437", "#9A7310"),
        ("Silver", "#B8C0CC", "#6E7886"),
        ("Bronze", "#C07A45", "#96542A"),
    };

    internal static IReadOnlyDictionary<string, Color> EraColors(ThemeDefinition theme, Color? accentOverride = null)
    {
        bool light = string.Equals(theme.Mode, "Light", StringComparison.OrdinalIgnoreCase);
        var colors = theme.Colors;
        var result = new Dictionary<string, Color>();
        foreach (var (key, dark, lightHex) in s_eraDefaults)
        {
            string? custom = key switch
            {
                "Platinum" => colors.EraPlatinum,
                "Golden" => colors.EraGolden,
                "Silver" => colors.EraSilver,
                _ => colors.EraBronze,
            };
            result[key] = custom is not null && Color.TryParse(custom, out var parsed) ? parsed : Color.Parse(light ? lightHex : dark);
        }

        result["Modern"] = colors.EraModern is not null && Color.TryParse(colors.EraModern, out var modern) ? modern
            : accentOverride ?? (Color.TryParse(colors.Accent, out var accent) ? accent : Color.Parse("#C9803F"));
        return result;
    }

    internal static double ContrastRatio(Color a, Color b) => Theming.ThemeColorMath.ContrastRatio(a, b);

    internal static Color AdjustForContrast(Color fg, Color bg, double targetRatio) => Theming.ThemeColorMath.AdjustForContrast(fg, bg, targetRatio);

    public string? GetSelectedFontFamily()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().SelectedFontFamily;
    }

    public void ApplyFont(string? fontFamilyName)
    {
        string? normalized = fontFamilyName is null or "System Default" ? null : fontFamilyName;

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        var theme = LoadTheme(settings.ActiveThemeKey);
        ApplyFontResource(normalized, theme.DefaultFontFamily);

        settings.SelectedFontFamily = normalized;
        context.SaveChanges();
    }

    private static readonly FontFamily DefaultFontFamily =
        new("avares://Paperbunkr.App/Assets/Fonts/#Instrument Sans, Segoe UI, sans-serif");

    private static void ApplyFontResource(string? explicitOverride, string? themeDefaultFontFamily)
    {
        var resources = Application.Current!.Resources;
        string? resolved = explicitOverride ?? themeDefaultFontFamily;
        resources["PbFontFamily"] = resolved is null ? DefaultFontFamily : new FontFamily(resolved);
    }

    public bool GetSplashAmbientMotion()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().SplashAmbientMotion;
    }

    public bool GetReducedMotion()
    {
        return Theming.Motion.MotionPolicy.IsReducedMotion(GetMotionPreference());
    }

    public MotionPreferenceMode GetMotionPreference()
    {
        bool platformPreferenceChanged = Theming.Motion.MotionPolicy.RefreshSystemPreference();
        using var context = _contextFactory();
        var preference = context.GetOrCreateAppSettings().MotionPreference;
        Theming.Motion.MotionPolicy.SetPreference(preference);
        Theming.Motion.MotionPolicy.SetEffectQuality(GetEffectQuality());
        if (platformPreferenceChanged)
        {
            ApplyMotionResources(preference);
            Theming.Motion.ThemeMotionRuntime.SetPreference(preference);
        }

        return preference;
    }

    public bool IsSystemMotionPreferenceAvailable
    {
        get
        {
            Theming.Motion.MotionPolicy.RefreshSystemPreference();
            return Theming.Motion.MotionPolicy.IsSystemPreferenceAvailable;
        }
    }

    public void ApplyMotionPreference(MotionPreferenceMode preference)
    {
        Theming.Motion.MotionPolicy.RefreshSystemPreference();
        ApplyMotionResources(preference);
        Theming.Motion.ThemeMotionRuntime.SetPreference(preference);

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.MotionPreference = preference;
        settings.ReducedMotion = preference is MotionPreferenceMode.Reduced or MotionPreferenceMode.Off;
        context.SaveChanges();
    }

    public void ApplyReducedMotion(bool enabled)
    {
        ApplyMotionPreference(enabled ? MotionPreferenceMode.Reduced : MotionPreferenceMode.Full);
    }

    private void ApplyMotionResources(MotionPreferenceMode preference)
    {
        Theming.Motion.MotionPolicy.SetPreference(preference);
        Theming.Motion.MotionPolicy.SetEffectQuality(GetEffectQuality());
        if (Application.Current is not { } app)
        {
            return;
        }

        WriteMotionTokens(app.Resources);
        ApplyMotionWindowClass();
    }

    internal static void WriteMotionTokens(Avalonia.Controls.IResourceDictionary resources)
    {
        var acknowledge = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Acknowledge);
        var hover = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Hover);
        var reveal = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Reveal);
        var replace = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Replace);
        var travel = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Travel);
        var ambient = Theming.Motion.MotionPolicy.Resolve(Theming.Motion.MotionRole.Ambient);
        var flight = Theming.Motion.MotionPolicy.FlightDuration();

        resources["PbMotionAcknowledge"] = acknowledge.Fade;
        resources["PbMotionAcknowledgeMove"] = acknowledge.Move;
        resources["PbMotionHoverFade"] = hover.Fade;
        resources["PbMotionHoverMove"] = hover.Move;
        resources["PbMotionRevealFade"] = reveal.Fade;
        resources["PbMotionRevealMove"] = reveal.Move;
        resources["PbMotionRevealExit"] = reveal.Exit;
        resources["PbMotionReplace"] = replace.Fade;
        resources["PbMotionTravelFade"] = travel.Fade;
        resources["PbMotionTravelMove"] = travel.Move;
        resources["PbMotionFlight"] = flight;
        resources["PbMotionAmbient"] = ambient.Fade;

        resources["PbMotionFast"] = hover.Fade;
        resources["PbMotionStandard"] = reveal.Fade;
        resources["PbMotionLarge"] = flight;
        resources["PbMotionSlow"] = ambient.Fade;
    }

    public const string ReducedMotionWindowClass = "motionReduced";

    private static bool s_windowClassHookInstalled;

    internal static void ApplyMotionWindowClass()
    {
        if (!s_windowClassHookInstalled)
        {
            s_windowClassHookInstalled = true;
            Avalonia.Controls.Control.LoadedEvent.AddClassHandler<Avalonia.Controls.Window>((window, _) => SetMotionWindowClass(window));
            Controls.PopupMotion.Install();
            Controls.TabIndicator.Install();
        }

        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var window in desktop.Windows)
            {
                SetMotionWindowClass(window);
            }
        }
    }

    internal static void SetMotionWindowClass(Avalonia.Controls.Window window) =>
        window.Classes.Set(ReducedMotionWindowClass, Theming.Motion.MotionPolicy.IsReducedMotion(Theming.Motion.MotionPolicy.Preference));

    public IReadOnlyList<string> GetInstalledFontFamilies()
    {
        var families = new List<string> { "System Default" };
        families.AddRange(SKFontManager.Default.FontFamilies.Distinct().OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
        return families;
    }

    public void OpenSkinsFolder()
    {
        Directory.CreateDirectory(ThemePaths.InstalledDirectory);
        try
        {
            Process.Start(new ProcessStartInfo { FileName = ThemePaths.InstalledDirectory, UseShellExecute = true });
        }
        catch
        {
        }
    }

}
