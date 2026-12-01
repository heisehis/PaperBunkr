using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Paperbunkr.Data.Tests;

public class AddBehaviorSettingsBatch2MigrationTests : IDisposable
{
    private const string PriorMigration = "20260903215515_AddActivityRuns";
    private readonly string _dbPath;

    public AddBehaviorSettingsBatch2MigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_behaviorbatch2_migration_test_{Guid.NewGuid():N}.db");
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
    public void Migration_AddsFourColumns_WithBehaviorPreservingDefaults_ThatRoundTrip()
    {
        using (var context = CreateContext())
        {
            context.Database.Migrate();
            var settings = context.GetOrCreateAppSettings();

            Assert.True(settings.RestoreSessionOnStartup);
            Assert.True(settings.EnableDragDropImport);
            Assert.False(settings.PromptReviewOnFinish);

            settings.RestoreSessionOnStartup = false;
            settings.PromptReviewOnFinish = true;
            settings.EnableDragDropImport = false;
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var settings = context.GetOrCreateAppSettings();
            Assert.False(settings.RestoreSessionOnStartup);
            Assert.True(settings.PromptReviewOnFinish);
            Assert.False(settings.EnableDragDropImport);
        }
    }

    [Fact]
    public void Migration_Down_IsANoOp_LeavingTheColumnsAndRowInPlace()
    {
        using (var context = CreateContext())
        {
            context.Database.Migrate();
            context.GetOrCreateAppSettings();
        }

        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PriorMigration);

            var columns = context.Database
                .SqlQueryRaw<string>(
                    "SELECT name FROM pragma_table_info('AppSettings') WHERE name IN " +
                    "('RestoreSessionOnStartup','PromptReviewOnFinish','EnableDragDropImport');")
                .ToList();
            Assert.Equal(3, columns.Count);

            var rowCount = context.Database
                .SqlQueryRaw<long>("SELECT COUNT(*) AS Value FROM AppSettings WHERE Id = 1")
                .Single();
            Assert.Equal(1, rowCount);
        }
    }
}
