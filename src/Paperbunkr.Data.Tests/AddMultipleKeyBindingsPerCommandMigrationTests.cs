using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class AddMultipleKeyBindingsPerCommandMigrationTests : IDisposable
{
    private const string PriorMigration = "20260907163358_AddLibraryHealthConfirmedMissingThreshold";
    private readonly string _dbPath;

    public AddMultipleKeyBindingsPerCommandMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_multikeybindings_migration_test_{Guid.NewGuid():N}.db");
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
    public void Migration_AllowsTwoDistinctGesturesForTheSameCommand()
    {
        using var context = CreateContext();
        context.Database.Migrate();

        context.KeyBindings.Add(new KeyBinding { CommandId = "Reader.PageTurnLeft", Key = "Left" });
        context.KeyBindings.Add(new KeyBinding { CommandId = "Reader.PageTurnLeft", Key = "J" });
        context.SaveChanges();

        Assert.Equal(2, context.KeyBindings.Count(k => k.CommandId == "Reader.PageTurnLeft"));
    }

    [Fact]
    public void Migration_StillRejectsTheExactSameGestureTwiceForOneCommand()
    {
        using var context = CreateContext();
        context.Database.Migrate();

        context.KeyBindings.Add(new KeyBinding { CommandId = "Reader.PageTurnLeft", Key = "Left" });
        context.SaveChanges();

        context.KeyBindings.Add(new KeyBinding { CommandId = "Reader.PageTurnLeft", Key = "Left" });
        Assert.ThrowsAny<DbUpdateException>(() => context.SaveChanges());
    }

    [Fact]
    public void Down_DropsTheCompositeIndex_WithoutRestoringTheOldSingleColumnOne()
    {
        using var context = CreateContext();
        context.Database.Migrate();

        context.GetService<IMigrator>().Migrate(PriorMigration);

        var indexes = context.Database
            .SqlQueryRaw<string>("SELECT name FROM pragma_index_list('KeyBindings');")
            .ToList();
        Assert.DoesNotContain("IX_KeyBindings_CommandId_Key", indexes);
        Assert.DoesNotContain("IX_KeyBindings_CommandId", indexes);
    }
}
