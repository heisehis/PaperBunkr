using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    private readonly ThemeCatalog _catalog = new();
    private readonly IThemeOverrideStore _overrideStore;

    public ResolvedTheme? Current { get; private set; }

    public event Action<ResolvedTheme>? ResolvedThemeApplied;

    public ThemeCatalog Catalog => _catalog;

    public IThemeOverrideStore OverrideStore => _overrideStore;

    public ThemeInstallResult? LastInstallResult { get; private set; }

    public ThemeService()
        : this(PaperbunkrDb.CreateContext, null, new FileThemeOverrideStore(FileThemeOverrideStore.DefaultPath()))
    {
        UseSplashStore(new Splash.SplashThemeStore(Splash.SplashThemeStore.DefaultPath()));
    }

    internal ThemeService(Func<PaperbunkrDbContext> contextFactory, Func<DateTimeOffset>? now = null, IThemeOverrideStore? overrideStore = null)
    {
        _contextFactory = contextFactory;
        _now = now ?? (() => DateTimeOffset.Now);
        _overrideStore = overrideStore ?? new MemoryThemeOverrideStore();
    }

    public IReadOnlyList<ThemeSummary> GetAvailableThemes()
    {
        using var context = _contextFactory();
        string activeKey = context.GetOrCreateAppSettings().ActiveThemeKey;

        var summaries = new List<ThemeSummary>();
        var quality = _overrideStore.Load().EffectQuality;
        foreach (var document in _catalog.LoadAll())
        {
            foreach (var variant in document.Variants)
            {
                var resolved = ThemeResolver.Resolve(document, variant.Id);
                var materials = new ThemeMaterialBuilder(resolved, quality, path => _catalog.OpenAsset(document.Key, path), _materialImages);
                summaries.Add(SummaryFrom(resolved, IsActiveKey(activeKey, document, variant), materials));
            }
        }

        return summaries;
    }

    private static bool IsActiveKey(string activeKey, ThemeDocument document, ThemeVariantDefinition variant)
    {
        if (string.Equals(activeKey, document.ThemeKeyFor(variant), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var (familyKey, variantId) = ThemeDocument.SplitKey(activeKey);
        if (!string.Equals(familyKey, document.Key, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return variantId is null
            ? ReferenceEquals(variant, document.DefaultVariant)
            : string.Equals(variantId, variant.Id, StringComparison.OrdinalIgnoreCase)
                || (document.FindVariant(variantId) is null && ReferenceEquals(variant, document.DefaultVariant));
    }

    private static ThemeSummary SummaryFrom(ResolvedTheme theme, bool isActive, ThemeMaterialBuilder materials)
    {
        IBrush Brush(string role) => new SolidColorBrush(theme.Color(role) ?? Colors.Transparent);
        Color bg = theme.Color("surface.canvas") ?? Colors.Black;
        var document = theme.Document;

        IBrush Surface(string surface, string role) =>
            (theme.Text("surfaces." + surface) is { } material ? materials.Build(material) : null) ?? Brush(role);
        double radiusSm = theme.Number("metrics.radiusSm") ?? 5;
        string? headingFamily = theme.Text("typography.heading.family");

        return new ThemeSummary
        {
            Key = theme.ThemeKey,
            Name = document.HasMultipleVariants ? $"{document.Name} · {theme.Variant.Name}" : document.Name,
            IsActive = isActive,
            Mode = theme.Mode,
            BackgroundBrush = Brush("surface.canvas"),
            ChromeBrush = Brush("surface.navigation"),
            AccentBrush = Brush("action.primary"),
            SurfaceBrush = Brush("surface.overlay"),
            TextMutedBrush = Brush("text.secondary"),
            Group = GroupOf(document, theme.Variant),
            ChromeSurfaceBrush = Brush("surface.navigation"),
            Surface1Brush = Brush("surface.default"),
            BorderBrush = Brush("border.default"),
            TextBrush = Brush("text.primary"),
            AccentTextBrush = Brush("text.accent"),
            BadgeBrush = Brush("badge.background"),
            SuccessBrush = Brush("status.success"),
            ChartBlueBrush = Brush("chart.series.1"),
            ChartVioletBrush = Brush("chart.series.2"),
            TextContrast = ThemeColorMath.ContrastRatio(theme.Color("text.primary") ?? Colors.White, bg),
            AccentContrast = ThemeColorMath.ContrastRatio(theme.Color("action.primary") ?? Colors.White, bg),
            FamilyKey = document.Key,
            FamilyId = document.Id,
            FamilyName = document.Name,
            VariantId = theme.VariantId,
            VariantName = theme.Variant.Name,
            VariantCount = document.Variants.Count,
            VariantKind = theme.Variant.Kind,
            IsLegacy = document.IsLegacy,
            IsBuiltIn = ThemeCatalog.IsBuiltIn(document.Key),
            Warnings = theme.Warnings.Select(w => w.Message).ToList(),
            CanvasBrush = Surface("canvas", "surface.canvas"),
            NavigationBrush = Surface("navigation", "surface.navigation"),
            TileRadius = new CornerRadius(radiusSm),
            ButtonRadius = ThemeSkinProjector.ComponentValue(theme, "button.primary", "radius", materials) as CornerRadius? ?? new CornerRadius(radiusSm),
            ButtonForegroundBrush = ThemeSkinProjector.ComponentValue(theme, "button.primary", "foreground", materials) as IBrush ?? Brush("badge.text"),
            HeadingFontFamily = string.IsNullOrWhiteSpace(headingFamily) ? FontFamily.Default : new FontFamily(headingFamily),
        };
    }

    internal static string GroupOf(ThemeDefinition theme)
    {
        if (string.Equals(theme.Category, "accessibility", StringComparison.OrdinalIgnoreCase))
        {
            return "Accessibility";
        }

        return string.Equals(theme.Mode, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";
    }

    internal static string GroupOf(ThemeDocument document, ThemeVariantDefinition variant)
    {
        if (string.Equals(document.Category, "accessibility", StringComparison.OrdinalIgnoreCase) || variant.Kind == ThemeVariantKind.HighContrast)
        {
            return "Accessibility";
        }

        return variant.IsLight ? "Light" : "Dark";
    }

    public ThemeDefinition LoadTheme(string key)
    {
        if (!_catalog.TryFind(key, out var document, out var variant))
        {
            throw new InvalidOperationException($"Theme '{key}' was not found or its theme.json is invalid.");
        }

        return LegacyThemeAdapter.FromResolved(ThemeResolver.Resolve(document, variant.Id));
    }

    public ResolvedTheme ResolveTheme(string themeKey, AppSettings settings, bool suspendTrueBlack = false)
    {
        if (!_catalog.TryFind(themeKey, out var document, out var variant))
        {
            throw new InvalidOperationException($"Theme '{themeKey}' was not found or its theme.json is invalid.");
        }

        bool trueBlack = settings.TrueBlackDark && !suspendTrueBlack;
        if (trueBlack && !variant.IsLight && variant.Kind != ThemeVariantKind.Oled
            && document.Variants.FirstOrDefault(v => v.Kind == ThemeVariantKind.Oled) is { } oled)
        {
            variant = oled;
        }

        var environment = new ThemeEnvironment { TrueBlack = trueBlack, AccentOverrideHex = settings.AccentOverrideHex };
        return ThemeResolver.Resolve(document, variant.Id, _overrideStore.Load(), environment);
    }

    private void ApplyResolved(ResolvedTheme theme)
    {
        var personality = ThemePersonality.FromResolved(theme);
        _ringStyle = personality.Ring;
        var plan = ThemeRuntimeApplier.BuildPlan(theme, AddGlowToPlan);
        ContributeToPlan(theme, plan);
        ThemeRuntimeApplier.Commit(plan);

        _glowColor = plan.GlowColor;
        Current = theme;
        PersonalityRuntime.Set(personality);
        Theming.Motion.MotionPolicy.SetCharacter(personality.MotionCharacter);
        if (Application.Current is { } motionApp)
        {
            WriteMotionTokens(motionApp.Resources);
        }

        AfterCommit(theme);
        ResolvedThemeApplied?.Invoke(theme);
    }

    partial void ContributeToPlan(ResolvedTheme theme, ThemeApplyPlan plan);

    partial void AfterCommit(ResolvedTheme theme);

    private static bool AddGlowToPlan(Color glow, ThemeApplyPlan plan)
    {
        plan.Resources["PbGlowRing"] = BuildStyledRing(glow, _glowTier, FocusThicknessFactor, _ringStyle);

        plan.Resources["PbGlowPulseRing"] = BuildGlowRing(glow, GlowTierNormal);

        plan.Resources["PbGlowRingInset"] = BuildGlowRingInset(glow, _glowTier, FocusThicknessFactor);

        AddCardShadowsToPlan(glow, plan);
        return true;
    }

    private bool Reapply(AppSettings settings, bool suspendTrueBlack = false)
    {
        LoadPersonalization(settings);
        try
        {
            ApplyResolved(ResolveTheme(settings.ActiveThemeKey, settings, suspendTrueBlack));
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ThemeApplyException)
        {
            ApplyProtectedFallback(settings, suspendTrueBlack);
            return false;
        }
    }

    private void ApplyProtectedFallback(AppSettings settings, bool suspendTrueBlack = false)
    {
        if (_catalog.Load(DefaultThemeKey) is not { } fallback)
        {
            return;
        }

        var environment = new ThemeEnvironment { TrueBlack = settings.TrueBlackDark && !suspendTrueBlack, AccentOverrideHex = settings.AccentOverrideHex };
        ApplyResolved(ThemeResolver.Resolve(fallback, null, UserThemeOverrides.Empty, environment));
    }

    public void ApplyTheme(string key)
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();

        LoadPersonalization(settings);
        var resolved = ResolveTheme(key, settings);
        ApplyResolved(resolved);

        settings.ActiveThemeKey = key;

        if (resolved.IsLight)
        {
            settings.LastLightThemeKey = key;
        }
        else
        {
            settings.LastDarkThemeKey = key;
        }

        context.SaveChanges();

        ApplyFontResource(settings.SelectedFontFamily, resolved.Text("typography.body.family"));

        _iconCache.Clear();
        ThemeApplied?.Invoke();
        WindowBackdropRequested?.Invoke(resolved.Text("settings.windowBackdrop") ?? "None");
    }

    private static string? _pendingThemeNotice;

    public static string? TakePendingThemeNotice()
    {
        string? notice = _pendingThemeNotice;
        _pendingThemeNotice = null;
        return notice;
    }

    private string? FullKeyOf(string familyKey) =>
        _catalog.TryFind(familyKey, out var document, out _) && document.HasMultipleVariants ? document.ThemeKeyFor(document.DefaultVariant) : null;

    private AppSettings? _suppliedSettings;

    public void ApplySettings(AppSettings settings)
    {
        _suppliedSettings = settings;
        _glowTier = NormalizeGlowTier(settings.GlowTier);
        ApplyDensityResources(settings.DensityPreset);
        Reapply(settings);
        ApplyFontAndMotion(settings);
        ThemeApplied?.Invoke();
    }

    private void ApplyFontAndMotion(AppSettings settings)
    {
        ApplyFontResource(settings.SelectedFontFamily, Current?.Text("typography.body.family"));
        Theming.Motion.MotionPolicy.RefreshSystemPreference();
        ApplyMotionResources(settings.MotionPreference);
        Theming.Motion.ThemeMotionRuntime.SetPreference(settings.MotionPreference);
    }

    public void ApplyPersistedSettings()
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();

        var migration = ThemeKeyMigration.Apply(settings, FullKeyOf);
        if (migration.Changed)
        {
            context.SaveChanges();
        }

        if (migration.Notice is not null)
        {
            _pendingThemeNotice = migration.Notice;
        }

        _glowTier = NormalizeGlowTier(settings.GlowTier);
        ApplyDensityResources(settings.DensityPreset);

        if (!Reapply(settings) && !string.Equals(settings.ActiveThemeKey, DefaultThemeKey, StringComparison.Ordinal))
        {
            settings.ActiveThemeKey = DefaultThemeKey;
            context.SaveChanges();
        }

        ApplyFontAndMotion(settings);

        ThemeApplied?.Invoke();
    }

    public void RefreshActiveTheme()
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        Reapply(settings, _trueBlackSuspended);
        ApplyFontResource(settings.SelectedFontFamily, Current?.Text("typography.body.family"));
        ThemeApplied?.Invoke();
    }

    private bool _trueBlackSuspended;

    public void SetTrueBlackDark(bool enabled)
    {
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.TrueBlackDark = enabled;
        context.SaveChanges();

        Reapply(settings, _trueBlackSuspended);
    }

    public void SetTrueBlackReaderSuspend(bool suspend)
    {
        _trueBlackSuspended = suspend;
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        Reapply(settings, suspend);
    }

    public void SetAccentOverrideHex(string? hex)
    {
        string? normalized = string.IsNullOrWhiteSpace(hex) ? null : hex;

        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.AccentOverrideHex = normalized;
        context.SaveChanges();

        Reapply(settings, _trueBlackSuspended);
    }

    private string? AutoSwitchTarget(AppSettings settings, bool wantLight)
    {
        if (_catalog.TryFind(settings.ActiveThemeKey, out var document, out _) && document.HasMultipleVariants)
        {
            var match = document.Variants.FirstOrDefault(v => v.IsLight == wantLight && v.Kind is ThemeVariantKind.Light or ThemeVariantKind.Dark)
                ?? document.Variants.FirstOrDefault(v => v.IsLight == wantLight);
            if (match is not null)
            {
                return document.ThemeKeyFor(match);
            }
        }

        return wantLight ? settings.LastLightThemeKey : settings.LastDarkThemeKey;
    }

    public ThemeInstallResult InstallThemePackage(string crpckPath)
    {
        var result = ThemePackageInstaller.Install(crpckPath, ThemePaths.InstalledDirectory, ThemePaths.ExtractedDirectory);
        _catalog.Invalidate();
        LastInstallResult = result;
        return result;
    }

    public bool TryInstallSkin(string crpckPath, out string? error)
    {
        var result = InstallThemePackage(crpckPath);
        error = result.Success ? null : result.Error ?? "This file doesn't contain a valid theme.json.";
        return result.Success;
    }

    public Bitmap? GetIcon(string themeKey, string iconKey)
    {
        string cacheKey = $"{themeKey}::{iconKey}";
        if (_iconCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        if (!_catalog.TryFind(themeKey, out var document, out var variant)
            || ThemeResolver.Resolve(document, variant.Id).Text("icons." + iconKey) is not { } relativePath)
        {
            return null;
        }

        try
        {
            using var stream = _catalog.OpenAsset(document.Key, relativePath);
            if (stream is null)
            {
                return null;
            }

            var bitmap = new Bitmap(stream);
            _iconCache[cacheKey] = bitmap;
            return bitmap;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
