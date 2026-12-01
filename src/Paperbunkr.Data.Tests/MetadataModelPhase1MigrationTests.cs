using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class MetadataModelPhase1MigrationTests : IDisposable
{
    private const string PriorMigration = "20260817043912_AddLibraryListLayoutSettings";
    private readonly string _dbPath;

    public MetadataModelPhase1MigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_phase1_migration_test_{Guid.NewGuid():N}.db");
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
    public void Migration_BackfillsColorModeAndStatus_FromOldBoolColumns_AndPreservesVolumeAsText()
    {
        using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            migrator.Migrate(PriorMigration);

            context.Database.ExecuteSql(
                $"INSERT INTO Series (Name, ContentType, ReadingMode, IsComplete) VALUES ('Old Shape Series', 'Unknown', 'LeftToRight', 1);");
            context.Database.ExecuteSql(
                $"INSERT INTO Issues (SeriesId, Number, Volume, BlackAndWhite, FileIsMissing, Checked, IsPlaceholder, MissingAcknowledged) SELECT Id, '1', 5, 1, 0, 0, 0, 0 FROM Series WHERE Name = 'Old Shape Series';");
            context.Database.ExecuteSql(
                $"INSERT INTO Issues (SeriesId, Number, Volume, BlackAndWhite, FileIsMissing, Checked, IsPlaceholder, MissingAcknowledged) SELECT Id, '2', NULL, 0, 0, 0, 0, 0 FROM Series WHERE Name = 'Old Shape Series';");

            migrator.Migrate();
        }

        using (var context = CreateContext())
        {
            var series = context.Series.Include(s => s.Issues).First(s => s.Name == "Old Shape Series");
            Assert.Equal(SeriesStatus.Completed, series.Status);
            Assert.True(series.IsComplete);

            var bwIssue = series.Issues.First(i => i.Number == "1");
            Assert.Equal(ColorMode.BlackAndWhite, bwIssue.ColorMode);
            Assert.Equal("5", bwIssue.Volume);
            Assert.Equal(0, bwIssue.OpenCount);

            var colorIssue = series.Issues.First(i => i.Number == "2");
            Assert.Equal(ColorMode.Color, colorIssue.ColorMode);
            Assert.Null(colorIssue.Volume);
        }
    }
}
