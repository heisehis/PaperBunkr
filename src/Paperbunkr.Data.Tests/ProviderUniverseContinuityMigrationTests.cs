using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Migrations;

namespace Paperbunkr.Data.Tests;

public sealed class ProviderUniverseContinuityMigrationTests
{
    [Fact]
    public void Up_BackfillsOnlyUniqueCanonicalMetronIds()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var setup = connection.CreateCommand())
        {
            setup.CommandText = """
                CREATE TABLE Continuities (Id INTEGER PRIMARY KEY, MetronId TEXT NULL);
                CREATE TABLE ComicMetadataExternalIds (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    EntityKind INTEGER NOT NULL,
                    EntityId INTEGER NOT NULL,
                    Provider INTEGER NOT NULL,
                    ExternalId TEXT NOT NULL);
                CREATE TABLE Issues (Id INTEGER PRIMARY KEY);
                INSERT INTO Continuities (Id, MetronId) VALUES
                    (1, '21'), (2, '22'), (3, '22'), (4, ''), (5, 'bad'), (6, '021');
                """;
            setup.ExecuteNonQuery();
        }

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite(connection).Options;
        using var context = new PaperbunkrDbContext(options);
        var migration = new AddProviderUniverseContinuityLinks();
        var builder = new MigrationBuilder("Microsoft.EntityFrameworkCore.Sqlite");
        typeof(AddProviderUniverseContinuityLinks)
            .GetMethod("Up", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(migration, new object[] { builder });
        var commands = context.GetService<IMigrationsSqlGenerator>().Generate(builder.Operations);

        foreach (var migrationCommand in commands)
        {
            using var command = connection.CreateCommand();
            command.CommandText = migrationCommand.CommandText;
            command.ExecuteNonQuery();
        }

        using var verify = connection.CreateCommand();
        verify.CommandText = "SELECT EntityId, ExternalId FROM ComicMetadataExternalIds WHERE EntityKind = 7 AND Provider = 1";
        using var reader = verify.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal("21", reader.GetString(1));
        Assert.False(reader.Read());
    }
}
