using Microsoft.EntityFrameworkCore;

namespace Paperbunkr.Data.Tests;

public class AppSettingsTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _options;
    private readonly PaperbunkrDbContext _context;

    public AppSettingsTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_appsettings_test_{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        _context = new PaperbunkrDbContext(_options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void GetOrCreateAppSettings_CreatesRowWithDefaults_OnFirstAccess()
    {
        var settings = _context.GetOrCreateAppSettings();

        Assert.Equal(1, settings.Id);
        Assert.Equal("default", settings.ActiveThemeKey);
        Assert.Null(settings.SelectedFontFamily);
        Assert.True(settings.OpenLastPage);
        Assert.True(settings.AutoNavigateComics);
        Assert.True(settings.ReverseRtlNavigation);
        Assert.True(settings.HighQualityPageDisplay);
    }

    [Fact]
    public void GetOrCreateAppSettings_ReaderPolishFields_DefaultToCeVerifiedValues()
    {
        var settings = _context.GetOrCreateAppSettings();

        Assert.Equal(2.0, settings.MagnifierZoom);
        Assert.Equal(1.0, settings.MagnifierOpacity);
        Assert.Equal(200, settings.MagnifierSizePixels);
        Assert.Equal(0.0, settings.DefaultBrightness);
        Assert.Equal(0.0, settings.DefaultContrast);
        Assert.Equal(0.0, settings.DefaultSaturation);
        Assert.Equal(0.0, settings.DefaultGamma);
        Assert.Equal(Entities.ImageBackgroundMode.Color, settings.ImageBackgroundMode);
        Assert.Equal("WhiteSmoke", settings.BackgroundColor);
        Assert.False(settings.PageMarginEnabled);
        Assert.Equal(0.05, settings.PageMarginPercentWidth);
        Assert.True(settings.ShowScrubberOverlay);
    }

    [Fact]
    public void GetOrCreateAppSettings_ReaderPolishFields_PersistAcrossContexts()
    {
        var settings = _context.GetOrCreateAppSettings();
        settings.MagnifierZoom = 3.5;
        settings.ImageBackgroundMode = Entities.ImageBackgroundMode.Auto;
        settings.BackgroundColor = "Black";
        settings.PageMarginEnabled = true;
        settings.ShowScrubberOverlay = false;
        _context.SaveChanges();

        using var freshContext = new PaperbunkrDbContext(_options);
        var reloaded = freshContext.GetOrCreateAppSettings();

        Assert.Equal(3.5, reloaded.MagnifierZoom);
        Assert.Equal(Entities.ImageBackgroundMode.Auto, reloaded.ImageBackgroundMode);
        Assert.Equal("Black", reloaded.BackgroundColor);
        Assert.True(reloaded.PageMarginEnabled);
        Assert.False(reloaded.ShowScrubberOverlay);
    }

    [Fact]
    public void GetOrCreateAppSettings_BehaviorFlags_PersistAcrossContexts()
    {
        var settings = _context.GetOrCreateAppSettings();
        settings.OpenLastPage = false;
        settings.AutoNavigateComics = false;
        settings.ReverseRtlNavigation = false;
        settings.HighQualityPageDisplay = false;
        _context.SaveChanges();

        using var freshContext = new PaperbunkrDbContext(_options);
        var reloaded = freshContext.GetOrCreateAppSettings();

        Assert.False(reloaded.OpenLastPage);
        Assert.False(reloaded.AutoNavigateComics);
        Assert.False(reloaded.ReverseRtlNavigation);
        Assert.False(reloaded.HighQualityPageDisplay);
    }

    [Fact]
    public void GetOrCreateAppSettings_PageTransitionFields_DefaultToNoneAnd250()
    {
        var settings = _context.GetOrCreateAppSettings();

        Assert.Equal(Entities.PageTransitionStyle.None, settings.PageTransitionStyle);
        Assert.Equal(250, settings.PageTransitionDurationMs);
    }

    [Fact]
    public void GetOrCreateAppSettings_PageTransitionFields_PersistAcrossContexts()
    {
        var settings = _context.GetOrCreateAppSettings();
        settings.PageTransitionStyle = Entities.PageTransitionStyle.Crossfade;
        settings.PageTransitionDurationMs = 400;
        _context.SaveChanges();

        using var freshContext = new PaperbunkrDbContext(_options);
        var reloaded = freshContext.GetOrCreateAppSettings();

        Assert.Equal(Entities.PageTransitionStyle.Crossfade, reloaded.PageTransitionStyle);
        Assert.Equal(400, reloaded.PageTransitionDurationMs);
    }

    [Fact]
    public void GetOrCreateAppSettings_PageLayoutModeField_DefaultsToSingle()
    {
        var settings = _context.GetOrCreateAppSettings();

        Assert.Equal(Entities.PageLayoutMode.Single, settings.DefaultPageLayoutMode);
    }

    [Fact]
    public void GetOrCreateAppSettings_PageLayoutModeField_PersistsAcrossContexts()
    {
        var settings = _context.GetOrCreateAppSettings();
        settings.DefaultPageLayoutMode = Entities.PageLayoutMode.Double;
        _context.SaveChanges();

        using var freshContext = new PaperbunkrDbContext(_options);
        var reloaded = freshContext.GetOrCreateAppSettings();

        Assert.Equal(Entities.PageLayoutMode.Double, reloaded.DefaultPageLayoutMode);
    }

    [Fact]
    public void GetOrCreateAppSettings_RenderingBackendFields_DefaultToAutoAndFalse()
    {
        var settings = _context.GetOrCreateAppSettings();

        Assert.Equal(Entities.RenderBackend.Auto, settings.RenderingBackend);
        Assert.False(settings.PreferNativeOpenGl);
    }

    [Fact]
    public void GetOrCreateAppSettings_RenderingBackendFields_PersistAcrossContexts()
    {
        var settings = _context.GetOrCreateAppSettings();
        settings.RenderingBackend = Entities.RenderBackend.Software;
        settings.PreferNativeOpenGl = true;
        _context.SaveChanges();

        using var freshContext = new PaperbunkrDbContext(_options);
        var reloaded = freshContext.GetOrCreateAppSettings();

        Assert.Equal(Entities.RenderBackend.Software, reloaded.RenderingBackend);
        Assert.True(reloaded.PreferNativeOpenGl);
    }

    [Fact]
    public void GetOrCreateAppSettings_AutoBackupFields_DefaultToEnabledAndFourHours()
    {
        var settings = _context.GetOrCreateAppSettings();

        Assert.True(settings.AutoBackupEnabled);
        Assert.Equal(4, settings.AutoBackupMinIntervalHours);
    }

    [Fact]
    public void GetOrCreateAppSettings_AutoBackupFields_PersistAcrossContexts()
    {
        var settings = _context.GetOrCreateAppSettings();
        settings.AutoBackupEnabled = false;
        settings.AutoBackupMinIntervalHours = 12;
        _context.SaveChanges();

        using var freshContext = new PaperbunkrDbContext(_options);
        var reloaded = freshContext.GetOrCreateAppSettings();

        Assert.False(reloaded.AutoBackupEnabled);
        Assert.Equal(12, reloaded.AutoBackupMinIntervalHours);
    }

    [Fact]
    public void GetOrCreateAppSettings_IsIdempotent_DoesNotDuplicateRow()
    {
        var first = _context.GetOrCreateAppSettings();
        first.ActiveThemeKey = "windows_11";
        _context.SaveChanges();

        var second = _context.GetOrCreateAppSettings();

        Assert.Equal(first.Id, second.Id);
        Assert.Equal("windows_11", second.ActiveThemeKey);
        Assert.Single(_context.AppSettings);
    }
}
