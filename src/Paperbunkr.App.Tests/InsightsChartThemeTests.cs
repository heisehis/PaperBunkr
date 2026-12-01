using System;
using System.IO;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class InsightsChartThemeTests
{
    [Fact]
    public void CategoricalPalette_HasSixDistinctSlots()
    {
        var palette = InsightsChartTheme.CategoricalPalette;

        Assert.Equal(6, palette.Count);
        Assert.Equal(6, palette.Distinct().Count());
    }

    [Fact]
    public void CategoricalPalette_ReflectsTheAppliedThemesChartColors()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_charttheme_test_{Guid.NewGuid():N}.db");
        var dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={dbPath}").Options;
        using (var ctx = new PaperbunkrDbContext(dbOptions))
        {
            ctx.Database.EnsureCreated();
        }

        try
        {
            var service = new ThemeService(() => new PaperbunkrDbContext(dbOptions));
            service.ApplyTheme(ThemeService.DefaultThemeKey);

            Assert.Equal(ScottPlot.Color.FromHex("#5B8DBE"), InsightsChartTheme.Blue);
            Assert.Equal(ScottPlot.Color.FromHex("#9B7EBD"), InsightsChartTheme.Violet);
            Assert.Contains(InsightsChartTheme.Blue, InsightsChartTheme.CategoricalPalette);
            Assert.Contains(InsightsChartTheme.Violet, InsightsChartTheme.CategoricalPalette);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { if (File.Exists(dbPath)) File.Delete(dbPath); } catch (IOException) { }
        }
    }
}
