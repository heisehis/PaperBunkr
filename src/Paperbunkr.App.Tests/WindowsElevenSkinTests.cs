using System.IO.Compression;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class WindowsElevenSkinTests : IDisposable
{
    private readonly string _originalInstalledDirectory;
    private readonly string _originalExtractedDirectory;
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;
    private readonly string _crpckPath;

    public WindowsElevenSkinTests()
    {
        _originalInstalledDirectory = ThemePaths.InstalledDirectory;
        _originalExtractedDirectory = ThemePaths.ExtractedDirectory;

        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_win11_test_{Guid.NewGuid():N}");
        ThemePaths.InstalledDirectory = Path.Combine(root, "skins");
        ThemePaths.ExtractedDirectory = Path.Combine(root, "skins-extracted");

        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_win11_db_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.Database.EnsureCreated();
        }

        string fixtureDir = Path.Combine(Path.GetTempPath(), $"paperbunkr_win11_fixture_{Guid.NewGuid():N}");
        Directory.CreateDirectory(fixtureDir);
        _crpckPath = Path.Combine(fixtureDir, "windows_11.crpck");
        using var themeStream = AssetLoader.Open(new Uri("avares://Paperbunkr.App/Assets/Skins/windows_11/theme.json"));
        using var zipStream = new FileStream(_crpckPath, FileMode.Create);
        using var archive = new ZipArchive(zipStream, ZipArchiveMode.Create);
        using var entryStream = archive.CreateEntry("theme.json").Open();
        themeStream.CopyTo(entryStream);
    }

    public void Dispose()
    {
        ThemePaths.InstalledDirectory = _originalInstalledDirectory;
        ThemePaths.ExtractedDirectory = _originalExtractedDirectory;

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            string? fixtureDir = Path.GetDirectoryName(_crpckPath);
            if (fixtureDir is not null && Directory.Exists(fixtureDir)) Directory.Delete(fixtureDir, recursive: true);
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Windows11Theme_InstallsAndAppliesWithRealAlternateValues()
    {
        var service = new ThemeService(() => new PaperbunkrDbContext(_dbOptions));

        bool installed = service.TryInstallSkin(_crpckPath, out string? error);
        Assert.True(installed);
        Assert.Null(error);

        var theme = service.LoadTheme("windows_11");
        Assert.Equal("Windows 11 · Light", theme.Name);
        Assert.Equal(8, theme.Radius);

        var themes = service.GetAvailableThemes();
        Assert.Contains(themes, t => t.Key == "windows_11:light" && t.Name == "Windows 11 · Light");

        service.ApplyTheme("windows_11");

        var resources = Avalonia.Application.Current!.Resources;
        Assert.Equal(Color.Parse("#F3F3F3"), resources["PbBgColor"]);
        Assert.Equal(Color.Parse("#0078D4"), resources["PbAccentColor"]);
        Assert.Equal(Color.Parse("#107C10"), resources["PbSuccessColor"]);
        Assert.Equal(new CornerRadius(8), resources["PbRadius"]);

        Assert.Equal(Color.Parse("#F3F3F3"), resources["PbSurface0Color"]);
        Assert.Equal(Color.Parse("#FFFFFF"), resources["PbSurface1Color"]);
        Assert.Equal(Color.Parse("#FAFAFA"), resources["PbSurface2Color"]);
        Assert.Equal(Color.Parse("#4D0078D4"), resources["PbGlowColor"]);
        Assert.Equal(new CornerRadius(6), resources["PbRadiusSm"]);
        Assert.Equal(new CornerRadius(16), resources["PbRadiusLg"]);

        Assert.True(service.GetAvailableThemes().Single(t => t.Key == "windows_11:light").IsActive);
    }
}
