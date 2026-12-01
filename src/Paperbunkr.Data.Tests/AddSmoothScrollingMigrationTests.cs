using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Paperbunkr.Data.Tests;

public class AddSmoothScrollingMigrationTests : IDisposable
{
    private readonly string _dbPath;

    public AddSmoothScrollingMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_smoothscrolling_migration_test_{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch (IOException)
        {
        }
    }

    private PaperbunkrDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;
        return new PaperbunkrDbContext(options);
    }

    [Fact]
    public void Migration_AddsTheColumn_DefaultingToTrue_ThatRoundTrips()
    {
        using (var context = CreateContext())
        {
            context.Database.Migrate();

            var settings = context.GetOrCreateAppSettings();
            Assert.True(settings.SmoothScrolling);

            settings.SmoothScrolling = false;
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            Assert.False(context.GetOrCreateAppSettings().SmoothScrolling);
        }
    }

    [Fact]
    public void Migration_IsTheLatestOne_SoAFreshDatabaseHasTheColumn()
    {
        using var context = CreateContext();
        context.Database.Migrate();

        var columns = context.Database
            .SqlQueryRaw<string>("SELECT name FROM pragma_table_info('AppSettings') WHERE name = 'SmoothScrolling';")
            .ToList();

        Assert.Equal(new[] { "SmoothScrolling" }, columns);
    }
}
