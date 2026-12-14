using System.IO.Compression;
using System.Linq;
using Avalonia;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Views;
using Paperbunkr.Data;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ThemeServiceTests : IDisposable
{
    private readonly string _originalInstalledDirectory;
    private readonly string _originalExtractedDirectory;
    private readonly string _installedDirectory;
    private readonly string _extractedDirectory;
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;

    public ThemeServiceTests()
    {
        _originalInstalledDirectory = ThemePaths.InstalledDirectory;
        _originalExtractedDirectory = ThemePaths.ExtractedDirectory;

        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_skins_test_{Guid.NewGuid():N}");
        _installedDirectory = Path.Combine(root, "skins");
        _extractedDirectory = Path.Combine(root, "skins-extracted");
        ThemePaths.InstalledDirectory = _installedDirectory;
        ThemePaths.ExtractedDirectory = _extractedDirectory;

        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_skins_db_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        ThemePaths.InstalledDirectory = _originalInstalledDirectory;
        ThemePaths.ExtractedDirectory = _originalExtractedDirectory;

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(Path.GetDirectoryName(_installedDirectory)))
            {
                Directory.Delete(Path.GetDirectoryName(_installedDirectory)!, recursive: true);
            }

            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private ThemeService CreateService() => new(() => new PaperbunkrDbContext(_dbOptions));

    private ThemeService CreateService(Func<DateTimeOffset> now) => new(() => new PaperbunkrDbContext(_dbOptions), now);

    private static string CreateCrpckFixture(string key, string themeJson)
    {
        string crpckPath = Path.Combine(Path.GetTempPath(), $"{key}_{Guid.NewGuid():N}.crpck");
        using (var stream = new FileStream(crpckPath, FileMode.Create))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("theme.json");
            using var writer = new StreamWriter(entry.Open());
            writer.Write(themeJson);
        }

        return crpckPath;
    }

    [Fact]
    public void GetAvailableThemes_ListsAllBuiltIns_WhenNothingInstalled()
    {
        var service = CreateService();

        var themes = service.GetAvailableThemes();

        Assert.Equal(2, themes.Count(t => t.IsLegacy));
        Assert.Equal(43, themes.Count);
        Assert.Equal(22, themes.Select(t => t.FamilyKey).Distinct().Count());
        Assert.All(themes, t => Assert.True(t.IsBuiltIn));
        Assert.Contains(themes, t => t.Key == ThemeService.DefaultThemeKey && t.IsActive);
        Assert.Contains(themes, t => t.Key == "windows_11:light");
        Assert.Contains(themes, t => t.Key == "crimson_ink:dark");
        Assert.Contains(themes, t => t.Key == "graphite:dark");
        Assert.DoesNotContain(themes, t => t.Key is "cool_technical" or "vibrant_pop" or "vintage_paperback" or "overcast" or "graphite:light");
    }

    [Fact]
    public void GetAvailableThemes_PopulatesPreviewBrushes_MatchingTheme()
    {
        var service = CreateService();

        var themes = service.GetAvailableThemes();

        var defaultTheme = themes.Single(t => t.Key == ThemeService.DefaultThemeKey);
        Assert.Equal(Avalonia.Media.Color.Parse("#0A0B0D"), ((Avalonia.Media.SolidColorBrush)defaultTheme.BackgroundBrush).Color);
        Assert.Equal(Avalonia.Media.Color.Parse("#131519"), ((Avalonia.Media.SolidColorBrush)defaultTheme.ChromeBrush).Color);
        Assert.Equal(Avalonia.Media.Color.Parse("#C9803F"), ((Avalonia.Media.SolidColorBrush)defaultTheme.AccentBrush).Color);
        Assert.Equal(Avalonia.Media.Color.Parse("#1B1E24"), ((Avalonia.Media.SolidColorBrush)defaultTheme.SurfaceBrush).Color);
        Assert.Equal(Avalonia.Media.Color.Parse("#B3ADA0"), ((Avalonia.Media.SolidColorBrush)defaultTheme.TextMutedBrush).Color);

        var windows11 = themes.Single(t => t.Key == "windows_11:light");
        Assert.Equal(Avalonia.Media.Color.Parse("#0078D4"), ((Avalonia.Media.SolidColorBrush)windows11.AccentBrush).Color);
    }

    [Theory]
    [InlineData("windows_11")]
    [InlineData("matrix")]
    [InlineData("maximum_contrast")]
    [InlineData("colorblind_safe")]
    public void LoadTheme_EveryNewBuiltIn_ParsesWithoutThrowing(string key)
    {
        var service = CreateService();

        var theme = service.LoadTheme(key);

        Assert.False(string.IsNullOrWhiteSpace(theme.Name));
        Assert.False(string.IsNullOrWhiteSpace(theme.Colors.Accent));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("graphite:dark")]
    [InlineData("abyss:dark")]
    public void ApplyTheme_EveryNewBuiltIn_AppliesWithoutThrowing(string key)
    {
        var service = CreateService();

        service.ApplyTheme(key);

        Assert.Equal(key, service.GetAvailableThemes().Single(t => t.IsActive).Key);
    }

    [Fact]
    public void ApplyTheme_EveryBuiltIn_GivesWeightedTagChipsReadableColours()
    {
        var service = CreateService();
        var app = Application.Current!;
        Avalonia.Media.Color Resource(string key) => app.TryGetResource(key, null, out object? value) && value is Avalonia.Media.Color color
            ? color
            : throw new Xunit.Sdk.XunitException($"{key} is missing");

        foreach (string key in service.GetAvailableThemes().Select(t => t.Key).ToList())
        {
            service.ApplyTheme(key);

            var accent = Resource("PbAccentColor");
            Assert.True(Paperbunkr.App.Theming.ThemeColorMath.ContrastRatio(Resource("PbOnAccentColor"), accent) >= 3.0, $"{key}: text on a Core chip");
            Assert.True(Paperbunkr.App.Theming.ThemeColorMath.ContrastRatio(Resource("PbAccentTextColor"), Resource("PbSurface2Color")) >= 3.0, $"{key}: Defining chip and weight dot");
            Assert.True(app.TryGetResource("PbAccentHoverBrush", null, out _), $"{key}: Core chip hover");
        }

        service.ApplyTheme(ThemeService.DefaultThemeKey);
    }

    [Fact]
    public void EraColors_DefaultPerMode_ModernFollowsTheAccent()
    {
        var dark = new Paperbunkr.App.Models.ThemeDefinition { Mode = "Dark" };
        dark.Colors.Accent = "#112233";
        var light = new Paperbunkr.App.Models.ThemeDefinition { Mode = "Light" };

        var darkEras = ThemeService.EraColors(dark);
        var lightEras = ThemeService.EraColors(light);

        Assert.Equal(new[] { "Platinum", "Golden", "Silver", "Bronze", "Modern" }, darkEras.Keys);
        Assert.Equal(Avalonia.Media.Color.Parse("#D4A437"), darkEras["Golden"]);
        Assert.NotEqual(darkEras["Golden"], lightEras["Golden"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#112233"), darkEras["Modern"]);
        Assert.Equal(Avalonia.Media.Colors.Red, ThemeService.EraColors(dark, accentOverride: Avalonia.Media.Colors.Red)["Modern"]);
    }

    [Fact]
    public void EraColors_ThemeKeysOverrideTheDefaults_AndBadValuesFallBack()
    {
        var theme = new Paperbunkr.App.Models.ThemeDefinition { Mode = "Dark" };
        theme.Colors.EraGolden = "#FFD700";
        theme.Colors.EraModern = "#00FF00";
        theme.Colors.EraSilver = "not a colour";

        var eras = ThemeService.EraColors(theme, accentOverride: Avalonia.Media.Colors.Red);

        Assert.Equal(Avalonia.Media.Color.Parse("#FFD700"), eras["Golden"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#00FF00"), eras["Modern"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#B8C0CC"), eras["Silver"]);
    }

    [Fact]
    public void ApplyTheme_WritesTheEraTokens()
    {
        CreateService().ApplyTheme("reading_room:lamplight");

        var resources = Application.Current!.Resources;
        foreach (var age in new[] { "Platinum", "Golden", "Silver", "Bronze", "Modern" })
        {
            Assert.True(resources.ContainsKey($"PbEra{age}Brush"));
            var soft = Assert.IsType<Avalonia.Media.Color>(resources[$"PbEra{age}SoftColor"]);
            Assert.Equal(0x2E, soft.A);
        }
    }

    [Fact]
    public void ApplyTheme_RaisesThemeApplied_ExactlyOnce()
    {
        var service = CreateService();
        int raisedCount = 0;
        service.ThemeApplied += () => raisedCount++;

        service.ApplyTheme("graphite:dark");

        Assert.Equal(1, raisedCount);
    }

    [Theory]
    [InlineData("default", "Dark")]
    [InlineData("graphite:dark", "Dark")]
    [InlineData("abyss:dark", "Dark")]
    [InlineData("reading_room:lamplight", "Dark")]
    [InlineData("windows_11", "Light")]
    public void ApplyTheme_SetsRequestedThemeVariant_MatchingThemeMode(string key, string expectedVariantName)
    {
        var service = CreateService();

        service.ApplyTheme(key);

        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            return;
        }

        var expectedVariant = expectedVariantName == "Light" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
        Assert.Equal(expectedVariant, Avalonia.Application.Current!.RequestedThemeVariant);
    }

    [Fact]
    public void MatrixRainEnabled_DefaultsTrue_PersistsAndRaisesChangedEvent()
    {
        var service = CreateService();
        Assert.True(service.GetMatrixRainEnabled());

        int raised = 0;
        service.MatrixRainEnabledChanged += () => raised++;

        service.SetMatrixRainEnabled(false);

        Assert.False(service.GetMatrixRainEnabled());
        Assert.Equal(1, raised);

        service.SetMatrixRainEnabled(true);

        Assert.True(service.GetMatrixRainEnabled());
        Assert.Equal(2, raised);
    }

    [Fact]
    public void ApplyTheme_RebuildsGlowRing_FromThemeGlowColor()
    {
        var service = CreateService();

        service.ApplyTheme("matrix");

        var ring = Assert.IsType<Avalonia.Media.BoxShadows>(Avalonia.Application.Current!.Resources["PbGlowRing"]);
        Assert.Equal(1, ring.Count);
        Assert.Equal(4, ring[0].Spread);
        var glow = Avalonia.Media.Color.Parse(service.LoadTheme("matrix").Colors.Glow);
        Assert.Equal(Avalonia.Media.Color.FromArgb(0x99, glow.R, glow.G, glow.B), ring[0].Color);
    }

    [Fact]
    public void BuildGlowRing_Tiers_MatchDesign()
    {
        var glow = Avalonia.Media.Color.Parse("#66E0995A");

        var normal = ThemeService.BuildGlowRing(glow, ThemeService.GlowTierNormal);
        Assert.Equal(1, normal.Count);
        Assert.Equal(4, normal[0].Spread);
        Assert.Equal(Avalonia.Media.Color.FromArgb(0x99, glow.R, glow.G, glow.B), normal[0].Color);

        Assert.Equal(0, ThemeService.BuildGlowRing(glow, ThemeService.GlowTierOff).Count);

        var subtle = ThemeService.BuildGlowRing(glow, ThemeService.GlowTierSubtle);
        Assert.Equal(1, subtle.Count);
        Assert.True(subtle[0].Spread < normal[0].Spread);
        Assert.True(subtle[0].Color.A < normal[0].Color.A);

        var vivid = ThemeService.BuildGlowRing(glow, ThemeService.GlowTierVivid);
        Assert.Equal(2, vivid.Count);
        Assert.True(vivid[0].Color.A > normal[0].Color.A);
        Assert.True(vivid[1].Blur > 0);

        Assert.Equal(normal[0].Spread, ThemeService.BuildGlowRing(glow, 99)[0].Spread);
    }

    [Fact]
    public void ApplyGlowTier_RebuildsRingLive_Persists_AndLeavesPulseRingAlone()
    {
        var service = CreateService();
        service.ApplyTheme("matrix");

        try
        {
            service.ApplyGlowTier(ThemeService.GlowTierOff);

            var resources = Avalonia.Application.Current!.Resources;
            Assert.Equal(0, Assert.IsType<Avalonia.Media.BoxShadows>(resources["PbGlowRing"]).Count);
            Assert.Equal(1, Assert.IsType<Avalonia.Media.BoxShadows>(resources["PbGlowPulseRing"]).Count);
            Assert.Equal(ThemeService.GlowTierOff, service.GetGlowTier());

            service.ApplyGlowTier(ThemeService.GlowTierVivid);
            Assert.Equal(2, Assert.IsType<Avalonia.Media.BoxShadows>(resources["PbGlowRing"]).Count);
            Assert.Equal(ThemeService.GlowTierVivid, service.GetGlowTier());
        }
        finally
        {
            service.ApplyGlowTier(ThemeService.GlowTierNormal);
        }
    }

    [Fact]
    public void SetTrueBlackDark_On_OverwritesFiveSurfaceTokens_UnderDarkTheme()
    {
        var service = CreateService();
        service.ApplyTheme("default");

        service.SetTrueBlackDark(true);

        var resources = Avalonia.Application.Current!.Resources;
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbBgColor"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbChromeColor"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbSurface0Color"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbSurface1Color"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbSurface2Color"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbSurface3Color"]);
    }

    [Fact]
    public void SetTrueBlackDark_Off_RestoresRealThemeValues_ViaFullApplyTheme()
    {
        var service = CreateService();
        service.ApplyTheme("default");
        service.SetTrueBlackDark(true);

        service.SetTrueBlackDark(false);

        var resources = Avalonia.Application.Current!.Resources;
        Assert.Equal(Avalonia.Media.Color.Parse("#0A0B0D"), resources["PbBgColor"]);
        Assert.Equal(Avalonia.Media.Color.Parse("#131519"), resources["PbChromeColor"]);
    }

    [Fact]
    public void SetTrueBlackDark_On_IsNoOp_UnderLightTheme()
    {
        var service = CreateService();
        service.ApplyTheme("windows_11");

        service.SetTrueBlackDark(true);

        var resources = Avalonia.Application.Current!.Resources;
        Assert.Equal(Avalonia.Media.Color.Parse("#F3F3F3"), resources["PbBgColor"]);
    }

    [Fact]
    public void SetTrueBlackReaderSuspend_LeavesPersistedSettingUntouched_OnlyLiveResources()
    {
        var service = CreateService();
        service.ApplyTheme("default");
        service.SetTrueBlackDark(true);

        service.SetTrueBlackReaderSuspend(suspend: true);
        var resourcesSuspended = Avalonia.Application.Current!.Resources;
        Assert.Equal(Avalonia.Media.Color.Parse("#0A0B0D"), resourcesSuspended["PbBgColor"]);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            Assert.True(context.GetOrCreateAppSettings().TrueBlackDark);
        }

        service.SetTrueBlackReaderSuspend(suspend: false);
        var resourcesResumed = Avalonia.Application.Current!.Resources;
        Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resourcesResumed["PbBgColor"]);
    }

    [Fact]
    public void ApplyTheme_UpdatesLastLightAndDarkThemeKeys_PerAppliedThemeMode()
    {
        var service = CreateService();

        service.ApplyTheme("graphite:dark");
        service.ApplyTheme("daylight");

        using var context = new PaperbunkrDbContext(_dbOptions);
        var settings = context.GetOrCreateAppSettings();
        Assert.Equal("graphite:dark", settings.LastDarkThemeKey);
        Assert.Equal("daylight", settings.LastLightThemeKey);
    }

    [Fact]
    public void AccentOverride_UnderLightTheme_DarkensToReachContrast()
    {
        var service = CreateService();
        service.ApplyTheme("windows_11");

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().AccentOverrideHex = "#FFD700";
            context.SaveChanges();
        }
        service.ApplyTheme("windows_11");

        var resources = Avalonia.Application.Current!.Resources;
        var bg = Avalonia.Media.Color.Parse("#F3F3F3");
        var accentText = (Avalonia.Media.Color)resources["PbAccentTextColor"]!;
        Assert.True(ContrastRatioForTest(accentText, bg) >= 4.5);
    }

    [Fact]
    public void AccentOverride_UnderDarkTheme_LightensToReachContrast()
    {
        var service = CreateService();
        service.ApplyTheme("default");

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().AccentOverrideHex = "#1A1A2E";
            context.SaveChanges();
        }
        service.ApplyTheme("default");

        var resources = Avalonia.Application.Current!.Resources;
        var bg = Avalonia.Media.Color.Parse("#0A0B0D");
        var accentText = (Avalonia.Media.Color)resources["PbAccentTextColor"]!;
        Assert.True(ContrastRatioForTest(accentText, bg) >= 4.5);
    }

    private static double ContrastRatioForTest(Avalonia.Media.Color a, Avalonia.Media.Color b)
    {
        static double Lin(byte channel)
        {
            double v = channel / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        static double Lum(Avalonia.Media.Color c) => (0.2126 * Lin(c.R)) + (0.7152 * Lin(c.G)) + (0.0722 * Lin(c.B));

        double l1 = Lum(a), l2 = Lum(b);
        if (l2 > l1) (l1, l2) = (l2, l1);
        return (l1 + 0.05) / (l2 + 0.05);
    }

    [Fact]
    public void TryInstallSkin_RoundTrips_InstallExtractParseApply()
    {
        string crpckPath = CreateCrpckFixture("windows_11", """
            {"name":"Windows 11","colors":{"bg":"#111111","chrome":"#222222","border":"#333333","text":"#EEEEEE","textMuted":"#CCCCCC","textFaint":"#999999","accent":"#4488FF","accentText":"#66AAFF","accentSoft":"#204488FF","badge":"#FFAA00","badgeText":"#000000","success":"#33AA55"},"spacingUnit":4,"radius":8,"icons":{}}
            """);

        try
        {
            var service = CreateService();

            bool installed = service.TryInstallSkin(crpckPath, out string? error);
            Assert.True(installed);
            Assert.Null(error);

            string key = Path.GetFileNameWithoutExtension(crpckPath);
            var themes = service.GetAvailableThemes();
            Assert.Contains(themes, t => t.Key == key && t.Name == "Windows 11");

            service.ApplyTheme(key);

            var refreshed = service.GetAvailableThemes();
            Assert.True(refreshed.Single(t => t.Key == key).IsActive);
            Assert.False(refreshed.Single(t => t.Key == ThemeService.DefaultThemeKey).IsActive);

            var resources = Avalonia.Application.Current!.Resources;
            Assert.Equal(Avalonia.Media.Color.Parse("#111111"), resources["PbBgColor"]);

            Assert.Equal(Avalonia.Media.Color.Parse("#000000"), resources["PbSurface0Color"]);
            Assert.Equal(Avalonia.Media.Color.Parse("#66E0995A"), resources["PbGlowColor"]);
            Assert.Equal(new CornerRadius(5), resources["PbRadiusSm"]);

            Assert.Equal(Avalonia.Media.Color.Parse("#5B8DBE"), resources["PbChartBlueColor"]);
            Assert.Equal(Avalonia.Media.Color.Parse("#9B7EBD"), resources["PbChartVioletColor"]);
        }
        finally
        {
            if (File.Exists(crpckPath)) File.Delete(crpckPath);
        }
    }

    [Fact]
    public void TryInstallSkin_RejectsMalformedThemeJson_WithoutCrashing()
    {
        string crpckPath = CreateCrpckFixture("broken", "{ not valid json");

        try
        {
            var service = CreateService();

            bool installed = service.TryInstallSkin(crpckPath, out string? error);

            Assert.False(installed);
            Assert.NotNull(error);

            string key = Path.GetFileNameWithoutExtension(crpckPath);
            Assert.DoesNotContain(service.GetAvailableThemes(), t => t.Key == key);
        }
        finally
        {
            if (File.Exists(crpckPath)) File.Delete(crpckPath);
        }
    }

    [Theory]
    [InlineData("windows_11", "#038387", "#8764B8")]
    [InlineData("abyss:dark", "#4FC3F7", "#9D8CFF")]
    [InlineData("tokyo_midnight:dark", "#7DF9FF", "#B388FF")]
    public void ApplyTheme_SetsChartColors_PerTheme(string key, string expectedBlue, string expectedViolet)
    {
        var service = CreateService();

        service.ApplyTheme(key);

        var resources = Avalonia.Application.Current!.Resources;
        Assert.Equal(Avalonia.Media.Color.Parse(expectedBlue), resources["PbChartBlueColor"]);
        Assert.Equal(Avalonia.Media.Color.Parse(expectedViolet), resources["PbChartVioletColor"]);
    }

    [Fact]
    public void GetIcon_ReturnsNull_ForUndefinedIcon()
    {
        var service = CreateService();

        var icon = service.GetIcon(ThemeService.DefaultThemeKey, "does-not-exist");

        Assert.Null(icon);
    }

    [Theory]
    [InlineData("daylight", "Light")]
    [InlineData("maximum_contrast", "Dark")]
    [InlineData("colorblind_safe", "Dark")]
    [InlineData("matrix", "Dark")]
    public void LoadTheme_NewCatalogEntries_ParseWithCorrectMode(string key, string expectedMode)
    {
        var service = CreateService();

        var theme = service.LoadTheme(key);

        Assert.False(string.IsNullOrWhiteSpace(theme.Name));
        Assert.Equal(expectedMode, theme.Mode);
    }

    [Theory]
    [InlineData("daylight")]
    [InlineData("maximum_contrast")]
    [InlineData("colorblind_safe")]
    [InlineData("matrix")]
    public void ApplyTheme_NewCatalogEntries_AppliesWithoutThrowing(string key)
    {
        var service = CreateService();

        service.ApplyTheme(key);

        Assert.StartsWith(key, service.GetAvailableThemes().Single(t => t.IsActive).Key);
    }

    [Fact]
    public void LoadTheme_Matrix_HasCategoryAndGlyphsAndFont()
    {
        var service = CreateService();

        var theme = service.LoadTheme("matrix");

        Assert.Equal("matrix", theme.Category);
        Assert.NotNull(theme.MatrixGlyphs);
        Assert.NotEmpty(theme.MatrixGlyphs!);
        Assert.Equal("Cascadia Code, Consolas, monospace", theme.DefaultFontFamily);
    }

    [Fact]
    public void BatteryStatusInterop_IsThrottled_DoesNotThrow()
    {
        var exception = Record.Exception(() => BatteryStatusInterop.IsThrottled());
        Assert.Null(exception);
    }

    [Fact]
    public void MatrixRainOverlay_IsOpaqueBackplateProperty_RoundTrips()
    {
        var control = new Avalonia.Controls.Border();

        Assert.False(MatrixRainOverlay.GetIsOpaqueBackplate(control));

        MatrixRainOverlay.SetIsOpaqueBackplate(control, true);
        Assert.True(MatrixRainOverlay.GetIsOpaqueBackplate(control));

        MatrixRainOverlay.SetIsOpaqueBackplate(control, false);
        Assert.False(MatrixRainOverlay.GetIsOpaqueBackplate(control));
    }

    [Fact]
    public void SetThemeAutoMode_Persists()
    {
        var service = CreateService();

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.Scheduled);

        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Equal(Paperbunkr.Data.Entities.ThemeAutoMode.Scheduled, context.GetOrCreateAppSettings().ThemeAutoMode);
    }

    [Fact]
    public void SetThemeAutoMode_FollowSystem_SubscribesAndUnsubscribes_ColorValuesChanged()
    {
        var settings = Avalonia.Application.Current!.PlatformSettings;
        Assert.NotNull(settings);
        var field = FindColorValuesChangedField(settings!);
        Assert.NotNull(field);

        int CountSubscribers() => (field!.GetValue(settings) as Delegate)?.GetInvocationList().Length ?? 0;

        var service = CreateService();
        int before = CountSubscribers();

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.FollowSystem);
        Assert.True(CountSubscribers() > before);

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.Off);
        Assert.Equal(before, CountSubscribers());
    }

    private static System.Reflection.FieldInfo? FindColorValuesChangedField(object settings)
    {
        for (var type = settings.GetType(); type is not null; type = type.BaseType)
        {
            var field = type
                .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .FirstOrDefault(f => typeof(Delegate).IsAssignableFrom(f.FieldType) && f.Name.Contains("ColorValuesChanged", StringComparison.Ordinal));
            if (field is not null)
            {
                return field;
            }
        }
        return null;
    }

    [Fact]
    public void Scheduled_AtDarkHour_SwitchesToLastDarkTheme_AndRaisesCrossfade()
    {
        var fixedNow = new DateTimeOffset(2026, 1, 1, 21, 0, 0, TimeSpan.Zero);
        var service = CreateService(() => fixedNow);
        service.ApplyTheme("default");
        service.ApplyTheme("daylight");
        int crossfadeRaised = 0;
        service.ScheduledThemeCrossfadeRequested += () => crossfadeRaised++;

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.Scheduled);

        Assert.Equal("default", service.GetActiveThemeKey());
        Assert.Equal(1, crossfadeRaised);
    }

    [Fact]
    public void Scheduled_AtLightHour_SwitchesToLastLightTheme()
    {
        var fixedNow = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var service = CreateService(() => fixedNow);
        service.ApplyTheme("daylight");
        service.ApplyTheme("default");

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.Scheduled);

        Assert.Equal("daylight", service.GetActiveThemeKey());
    }

    [Fact]
    public void Scheduled_AlreadyOnTargetTheme_DoesNotRaiseCrossfade()
    {
        var fixedNow = new DateTimeOffset(2026, 1, 1, 21, 0, 0, TimeSpan.Zero);
        var service = CreateService(() => fixedNow);
        service.ApplyTheme("daylight");
        service.ApplyTheme("default");
        int crossfadeRaised = 0;
        service.ScheduledThemeCrossfadeRequested += () => crossfadeRaised++;

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.Scheduled);

        Assert.Equal(0, crossfadeRaised);
    }

    [Fact]
    public void Scheduled_AtTrueBlackAutoHour_EnablesTrueBlackDark()
    {
        var fixedNow = new DateTimeOffset(2026, 1, 1, 22, 0, 0, TimeSpan.Zero);
        var service = CreateService(() => fixedNow);
        service.ApplyTheme("default");
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().TrueBlackAutoHour = 22;
            context.SaveChanges();
        }

        service.SetThemeAutoMode(Paperbunkr.Data.Entities.ThemeAutoMode.Scheduled);

        using var verify = new PaperbunkrDbContext(_dbOptions);
        Assert.True(verify.GetOrCreateAppSettings().TrueBlackDark);
    }

    [Fact]
    public void ApplyFont_ExplicitOverride_WinsOverThemeDefault()
    {
        var service = CreateService();
        service.ApplyTheme("matrix");

        service.ApplyFont("Arial");

        var resolved = (Avalonia.Media.FontFamily)Avalonia.Application.Current!.Resources["PbFontFamily"]!;
        Assert.Contains("Arial", resolved.Name);
    }

    [Fact]
    public void ApplyTheme_NoExplicitOverride_FallsBackToThemeDefaultFont()
    {
        var service = CreateService();
        service.ApplyFont(null);
        service.ApplyTheme("default");

        service.ApplyTheme("matrix");

        var resolved = (Avalonia.Media.FontFamily)Avalonia.Application.Current!.Resources["PbFontFamily"]!;
        Assert.Contains("Cascadia Code", resolved.Name);
    }

    [Fact]
    public void ApplyTheme_NoExplicitOverride_NoThemeDefault_FallsBackToHardcodedDefault()
    {
        var service = CreateService();
        service.ApplyFont(null);
        service.ApplyTheme("matrix");

        service.ApplyTheme("default");

        var resolved = (Avalonia.Media.FontFamily)Avalonia.Application.Current!.Resources["PbFontFamily"]!;
        Assert.Contains("Instrument Sans", resolved.Name);
    }

    [Fact]
    public void ApplyTheme_RaisesWindowBackdropRequested_WithThemesOwnBackdrop()
    {
        var service = CreateService();
        string? received = null;
        service.WindowBackdropRequested += backdrop => received = backdrop;

        service.ApplyTheme("windows_11");
        Assert.Equal("Mica", received);

        service.ApplyTheme("default");
        Assert.Equal("None", received);
    }
}
