using System;
using System.Linq;
using Avalonia;
using Avalonia.Threading;
using Paperbunkr.App.Services.Splash;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    private SplashThemeStore? _splashStore;
    private bool _splashSavePending;

    internal void UseSplashStore(SplashThemeStore store)
    {
        if (_splashStore is null)
        {
            ResolvedThemeApplied += _ => ScheduleSplashSnapshot();
        }

        _splashStore = store;
    }

    private void ScheduleSplashSnapshot()
    {
        if (_splashSavePending)
        {
            return;
        }

        if (Application.Current is null)
        {
            SaveSplashSnapshot();
            return;
        }

        _splashSavePending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _splashSavePending = false;
            SaveSplashSnapshot();
        });
    }

    public void SaveSplashSnapshot()
    {
        if (_splashStore is null)
        {
            return;
        }

        try
        {
            using var context = _contextFactory();
            var settings = context.GetOrCreateAppSettings();

            var current = PaletteFor(Current) ?? PaletteForKey(settings.ActiveThemeKey, settings) ?? SplashPalette.Default;
            var light = PaletteForKey(AutoSwitchTarget(settings, wantLight: true), settings);
            var dark = PaletteForKey(AutoSwitchTarget(settings, wantLight: false), settings);

            _splashStore.Save(new SplashThemeSnapshot(
                settings.ThemeAutoMode, settings.ThemeScheduledDarkHour, settings.ThemeScheduledLightHour, current, light, dark));
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Splash theme snapshot failed ({ex.GetType().Name}: {ex.Message}).");
        }
    }

    private SplashPalette? PaletteForKey(string? key, AppSettings settings)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        try
        {
            return PaletteFor(ResolveTheme(key, settings));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ThemeApplyException)
        {
            return null;
        }
    }

    private static SplashPalette? PaletteFor(ResolvedTheme? theme) =>
        theme is null ? null : SplashPalette.FromTheme(LegacyThemeAdapter.FromResolved(theme)) is { } palette
            ? palette with { Effect = EffectFor(theme) }
            : null;

    public static string EffectFor(ThemePersonality personality) => personality.SplashEffect;

    public static string EffectFor(ResolvedTheme theme)
    {
        string? authored = theme.Text("personality.splash.effect");
        if (authored is not (null or "dots") && PersonalityAxes.SplashEffects.Contains(authored, StringComparer.Ordinal))
        {
            return authored;
        }

        return EffectForFamily(theme.FamilyKey);
    }

    public static string EffectForFamily(string familyKey) =>
        LegacySplashEffects.TryGetValue(familyKey, out string? effect) ? effect : "dots";

    private static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> LegacySplashEffects =
        new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["default"] = "dots",
            ["newsprint"] = "ticker",
            ["arcade"] = "arcade-grid",
            ["blueprint"] = "blueprint-draft",
            ["matrix"] = "matrix-rain",
            ["screentone"] = "screentone-impact",
            ["kraft"] = "kraft-fiber",
            ["golden_age"] = "golden-sunburst",
            ["crimson_ink"] = "crimson-ink",
            ["risograph"] = "risograph-register",
            ["dune"] = "dune-heat",
            ["reading_room"] = "reading-lamplight",
            ["abyss"] = "abyss-current",
            ["tokyo_midnight"] = "tokyo-neon",
            ["sunset_boulevard"] = "sunset-marquee",
            ["canopy"] = "canopy-leaves",
            ["nordic_frost"] = "nordic-snow",
            ["graphite"] = "graphite-hatch",
            ["windows_11"] = "windows-ribbon",
            ["daylight"] = "daylight-paper",
            ["colorblind_safe"] = "colorblind-signal",
            ["maximum_contrast"] = "contrast-hardline",
        };
}
