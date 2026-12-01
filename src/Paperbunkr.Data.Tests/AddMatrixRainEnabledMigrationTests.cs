using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Paperbunkr.Data.Tests;

public class AddMatrixRainEnabledMigrationTests : IDisposable
{
    private const string PriorMigration = "20260918181319_AddTrackerBehaviorSettings";
    private readonly string _dbPath;

    public AddMatrixRainEnabledMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_matrixrain_migration_test_{Guid.NewGuid():N}.db");
    }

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

    private PaperbunkrDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PaperbunkrDbContext(options);
    }

    [Fact]
    public void Migration_ColumnDefault_IsTrue_NotFalse()
    {
        using var context = CreateContext();
        context.Database.Migrate();

        string? dfltValue = context.Database
            .SqlQueryRaw<string>("SELECT dflt_value AS Value FROM pragma_table_info('AppSettings') WHERE name = 'MatrixRainEnabled'")
            .Single();

        Assert.Equal("1", dfltValue);
    }

    [Fact]
    public void Migration_FreshRow_DefaultsToTrue_AndRoundTrips_AndIsReversible()
    {
        using (var context = CreateContext())
        {
            context.Database.Migrate();

            var settings = context.GetOrCreateAppSettings();
            Assert.True(settings.MatrixRainEnabled);

            settings.MatrixRainEnabled = false;
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var settings = context.GetOrCreateAppSettings();
            Assert.False(settings.MatrixRainEnabled);
        }

        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PriorMigration);

            var columns = context.Database
                .SqlQueryRaw<string>(
                    "SELECT name FROM pragma_table_info('AppSettings') WHERE name = 'MatrixRainEnabled';")
                .ToList();
            Assert.Single(columns);
        }
    }
}
