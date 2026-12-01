using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class AddSmartFeaturesSettingsMigrationTests : IDisposable
{
    private const string PriorMigration = "20261006101119_AddReadingEventActiveSeconds";
    private const string ThisMigration = "20261006105543_AddSmartFeaturesSettings";
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_smart_settings_migration_test_{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private PaperbunkrDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options);

    private int ColumnCount(string table, string column)
    {
        using var context = CreateContext();
        return context.Database.SqlQueryRaw<int>($"SELECT COUNT(*) AS Value FROM pragma_table_info('{table}') WHERE name = '{column}'").Single();
    }

    [Fact]
    public void Migration_GivesAnExistingLibraryTodaysBehaviour_AndRollsBack()
    {
        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PriorMigration);
            context.Database.ExecuteSqlRaw(
                "INSERT INTO AppSettings (Id, MinimizeToTray, MinimizeToTrayNoticeShown, NavRailPinned, ReducedMotion) VALUES (1, 0, 0, 0, 0);");
            context.Database.ExecuteSqlRaw("INSERT INTO Continuities (Name, CreatedAt, UpdatedAt) VALUES ('Earth-616', '2026-01-01 00:00:00', '2026-01-01 00:00:00');");
        }

        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(ThisMigration);
        }

        using (var context = CreateContext())
        {
            Assert.Equal(1, context.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM AppSettings WHERE CAST(AutoApplyMinConfidence AS REAL) = 0 AND RefreshProviderDataOnComplete = 1").Single());
            Assert.Equal(1, context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Continuities WHERE CompletedNotifiedAt IS NULL").Single());
        }

        Assert.Equal(1, ColumnCount("StoryEvents", "CompletedNotifiedAt"));

        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PriorMigration);
        }

        Assert.Equal(0, ColumnCount("Continuities", "CompletedNotifiedAt"));
        Assert.Equal(0, ColumnCount("StoryEvents", "CompletedNotifiedAt"));

        Assert.Equal(1, ColumnCount("AppSettings", "AutoApplyMinConfidence"));
        Assert.Equal(1, ColumnCount("AppSettings", "RefreshProviderDataOnComplete"));
    }

    [Fact]
    public void TheSettings_RoundTripThroughTheModel()
    {
        using (var context = CreateContext())
        {
            context.Database.Migrate();
            var settings = context.GetOrCreateAppSettings();
            Assert.Equal(0m, settings.AutoApplyMinConfidence);
            Assert.True(settings.RefreshProviderDataOnComplete);
            settings.AutoApplyMinConfidence = 0.65m;
            settings.RefreshProviderDataOnComplete = false;
            context.SaveChanges();
        }

        using var fresh = CreateContext();
        var saved = fresh.GetOrCreateAppSettings();
        Assert.Equal(0.65m, saved.AutoApplyMinConfidence);
        Assert.False(saved.RefreshProviderDataOnComplete);
    }
}
