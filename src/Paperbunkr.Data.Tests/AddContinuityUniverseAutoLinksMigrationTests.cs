using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Migrations;

namespace Paperbunkr.Data.Tests;

public sealed class AddContinuityUniverseAutoLinksMigrationTests
{
    [Fact]
    public void Up_CreatesTheTableWithAUniquePairIndex()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite(connection).Options;
        using var context = new PaperbunkrDbContext(options);
        var builder = new MigrationBuilder("Microsoft.EntityFrameworkCore.Sqlite");
        typeof(AddContinuityUniverseAutoLinks)
            .GetMethod("Up", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(new AddContinuityUniverseAutoLinks(), new object[] { builder });

        foreach (var migrationCommand in context.GetService<IMigrationsSqlGenerator>().Generate(builder.Operations))
        {
            using var command = connection.CreateCommand();
            command.CommandText = migrationCommand.CommandText;
            command.ExecuteNonQuery();
        }

        const string insert = """
            INSERT INTO ContinuityUniverseAutoLinks
                (MetronUniverseId, VerseDbUniverseId, ContinuityId, CreatedContinuity, AddedSeriesIds, IssueCount, AcceptedAt, NeedsReview)
            VALUES ('21', '33', 1, 0, '', 3, '2026-12-19', 0)
            """;
        using var first = connection.CreateCommand();
        first.CommandText = insert;
        Assert.Equal(1, first.ExecuteNonQuery());
        using var duplicate = connection.CreateCommand();
        duplicate.CommandText = insert;
        Assert.Throws<SqliteException>(() => duplicate.ExecuteNonQuery());
    }
}
