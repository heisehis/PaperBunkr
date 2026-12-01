using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Paperbunkr.Data.Tests;

public class ConsolidateLibraryViewModesMigrationTests : IDisposable
{
    private const string PriorMigration = "20260914121101_AddConfirmBeforeClose";
    private readonly string _dbPath;

    public ConsolidateLibraryViewModesMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_consolidateviewmode_migration_test_{Guid.NewGuid():N}.db");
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

    private (string ViewMode, string GridCoverFit) MigrateWithSeededViewMode(string legacyValue)
    {
        using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            migrator.Migrate(PriorMigration);

            context.Database.ExecuteSqlRaw(
                $"INSERT INTO AppSettings (Id, LibraryViewMode, MinimizeToTray, MinimizeToTrayNoticeShown, NavRailPinned, ReducedMotion) VALUES (1, '{legacyValue}', 0, 0, 0, 0);");

            migrator.Migrate("20260914220638_ConsolidateLibraryViewModes");
        }

        using (var context = CreateContext())
        {
            var viewMode = context.Database
                .SqlQueryRaw<string>("SELECT LibraryViewMode AS Value FROM AppSettings WHERE Id = 1")
                .Single();
            var coverFit = context.Database
                .SqlQueryRaw<string>("SELECT LibraryGridCoverFit AS Value FROM AppSettings WHERE Id = 1")
                .Single();
            return (viewMode, coverFit);
        }
    }

    [Fact]
    public void Migration_PosterGrid_IsUnchanged_WithPosterCoverFit()
    {
        var (viewMode, coverFit) = MigrateWithSeededViewMode("PosterGrid");

        Assert.Equal("PosterGrid", viewMode);
        Assert.Equal("Poster", coverFit);
    }

    [Fact]
    public void Migration_PanoramaGrid_BecomesPosterGrid_WithPanoramaCoverFit()
    {
        var (viewMode, coverFit) = MigrateWithSeededViewMode("PanoramaGrid");

        Assert.Equal("PosterGrid", viewMode);
        Assert.Equal("Panorama", coverFit);
    }

    [Fact]
    public void Migration_Tiles_BecomesPosterGrid_WithTilesCoverFit()
    {
        var (viewMode, coverFit) = MigrateWithSeededViewMode("Tiles");

        Assert.Equal("PosterGrid", viewMode);
        Assert.Equal("Tiles", coverFit);
    }

    [Fact]
    public void Migration_List_IsUnchanged()
    {
        var (viewMode, coverFit) = MigrateWithSeededViewMode("List");

        Assert.Equal("List", viewMode);
        Assert.Equal("Poster", coverFit);
    }

    [Fact]
    public void Migration_Details_BecomesDetailsTable()
    {
        var (viewMode, _) = MigrateWithSeededViewMode("Details");

        Assert.Equal("DetailsTable", viewMode);
    }

    [Fact]
    public void Migration_AddsNewColumns_WithCorrectDefaults()
    {
        using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            migrator.Migrate(PriorMigration);
            context.Database.ExecuteSqlRaw(
                "INSERT INTO AppSettings (Id, LibraryViewMode, MinimizeToTray, MinimizeToTrayNoticeShown, NavRailPinned, ReducedMotion) VALUES (1, 'List', 0, 0, 0, 0);");
            migrator.Migrate("20260914220638_ConsolidateLibraryViewModes");
        }

        using (var context = CreateContext())
        {
            var isPanelVisible = context.Database
                .SqlQueryRaw<long>("SELECT IsLibraryPreviewPanelVisible AS Value FROM AppSettings WHERE Id = 1")
                .Single();
            var panelWidth = context.Database
                .SqlQueryRaw<double>("SELECT LibraryPreviewPanelWidth AS Value FROM AppSettings WHERE Id = 1")
                .Single();

            Assert.Equal(1, isPanelVisible);
            Assert.Equal(320.0, panelWidth);
        }
    }

    [Fact]
    public void Migration_PreservesUnmappedOrphanColumns()
    {
        using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            migrator.Migrate(PriorMigration);
            context.Database.ExecuteSqlRaw(
                "INSERT INTO AppSettings (Id, LibraryViewMode, LibraryGroupField, LibrarySortField, LibrarySortDirection, MinimizeToTray, MinimizeToTrayNoticeShown, NavRailPinned, ReducedMotion) VALUES (1, 'PanoramaGrid', 'Publisher', 'Name', 'Ascending', 0, 0, 0, 0);");
            migrator.Migrate("20260914220638_ConsolidateLibraryViewModes");
        }

        using (var context = CreateContext())
        {
            var groupField = context.Database
                .SqlQueryRaw<string>("SELECT LibraryGroupField AS Value FROM AppSettings WHERE Id = 1")
                .Single();
            var sortField = context.Database
                .SqlQueryRaw<string>("SELECT LibrarySortField AS Value FROM AppSettings WHERE Id = 1")
                .Single();
            var sortDirection = context.Database
                .SqlQueryRaw<string>("SELECT LibrarySortDirection AS Value FROM AppSettings WHERE Id = 1")
                .Single();

            Assert.Equal("Publisher", groupField);
            Assert.Equal("Name", sortField);
            Assert.Equal("Ascending", sortDirection);
        }
    }
}
