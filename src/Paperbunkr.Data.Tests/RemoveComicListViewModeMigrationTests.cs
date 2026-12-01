using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Paperbunkr.Data.Tests;

public class RemoveComicListViewModeMigrationTests : IDisposable
{
    private const string PriorMigration = "20260827035758_AddRenderingBackendSettings";
    private readonly string _dbPath;

    public RemoveComicListViewModeMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_removecomiclist_migration_test_{Guid.NewGuid():N}.db");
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

    private string MigrateWithSeededViewMode(string legacyValue)
    {
        using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            migrator.Migrate(PriorMigration);

            context.Database.ExecuteSqlRaw(
                $"INSERT INTO AppSettings (Id, LibraryViewMode) VALUES (1, '{legacyValue}');");

            migrator.Migrate("20260903122815_RemoveComicListViewMode");
        }

        using (var context = CreateContext())
        {
            return context.Database
                .SqlQueryRaw<string>("SELECT LibraryViewMode AS Value FROM AppSettings WHERE Id = 1")
                .Single();
        }
    }

    [Fact]
    public void Migration_IssueList_BecomesDetails()
    {
        Assert.Equal("Details", MigrateWithSeededViewMode("IssueList"));
    }

    [Theory]
    [InlineData("PosterGrid")]
    [InlineData("PanoramaGrid")]
    [InlineData("List")]
    [InlineData("Details")]
    [InlineData("Tiles")]
    public void Migration_SurvivingModes_Unchanged(string mode)
    {
        Assert.Equal(mode, MigrateWithSeededViewMode(mode));
    }
}
