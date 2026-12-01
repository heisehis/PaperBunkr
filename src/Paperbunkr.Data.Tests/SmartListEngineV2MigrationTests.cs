using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.Data.Tests;

public class SmartListEngineV2MigrationTests : IDisposable
{
    private const string PriorMigration = "20260828135146_ContinuityMembershipJoinEntity";
    private readonly string _dbPath;

    public SmartListEngineV2MigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_smartv2_migration_{Guid.NewGuid():N}.db");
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
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        return new PaperbunkrDbContext(options);
    }

    [Fact]
    public void Migration_GivesEveryListAFlatAndRootGroup_WithConditionsRepointedAndDefaultsSet()
    {
        using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            migrator.Migrate(PriorMigration);

            context.Database.ExecuteSqlRaw(
                "INSERT INTO Series (Id, Name, ContentType, ReadingMode, Status) VALUES (1, 'Alpha', 'Comic', 'LeftToRight', 'Completed');");

            context.Database.ExecuteSqlRaw(
                "INSERT INTO Issues (Id, SeriesId, Number, Publisher, ColorMode, FileIsMissing, Checked, IsPlaceholder, MissingAcknowledged, OpenCount, IsFinalIssue) " +
                "VALUES (1, 1, '1', 'Acme', 'Unknown', 0, 0, 0, 0, 0, 0), (2, 1, '2', 'Zenith', 'Unknown', 0, 0, 0, 0, 0, 0);");

            context.Database.ExecuteSqlRaw("INSERT INTO SmartLists (Id, Name, IsSystem, SortOrder) VALUES (10, 'Acme books', 0, 0);");
            context.Database.ExecuteSqlRaw("INSERT INTO SmartLists (Id, Name, IsSystem, SortOrder) VALUES (20, 'Two rules', 0, 1);");
            context.Database.ExecuteSqlRaw("INSERT INTO SmartLists (Id, Name, IsSystem, SortOrder) VALUES (30, 'No rules', 0, 2);");

            context.Database.ExecuteSqlRaw("INSERT INTO SmartListConditions (Id, SmartListId, Field, Operator, Value, SortOrder) VALUES (100, 10, 'Publisher', 'Is', 'Acme', 0);");
            context.Database.ExecuteSqlRaw("INSERT INTO SmartListConditions (Id, SmartListId, Field, Operator, Value, SortOrder) VALUES (200, 20, 'ContentType', 'Is', 'Comic', 0);");
            context.Database.ExecuteSqlRaw("INSERT INTO SmartListConditions (Id, SmartListId, Field, Operator, Value, SortOrder) VALUES (201, 20, 'SeriesComplete', 'Is', 'true', 1);");

            migrator.Migrate();
        }

        using (var context = CreateContext())
        {
            var groups = context.SmartListConditionGroups.ToList();
            Assert.Equal(3, groups.Count);
            Assert.All(groups, g =>
            {
                Assert.Equal(SmartListGroupMode.And, g.Mode);
                Assert.Null(g.ParentGroupId);
                Assert.NotNull(g.SmartListId);
            });

            var conditions = context.SmartListConditions.ToList();
            Assert.Equal(3, conditions.Count);
            Assert.All(conditions, c =>
            {
                Assert.False(c.Not);
                Assert.True(c.IgnoreCase);
                Assert.Null(c.SearchMode);
            });

            var groupById = groups.ToDictionary(g => g.Id);
            Assert.Equal(10, groupById[conditions.Single(c => c.Id == 100).GroupId].SmartListId);
            Assert.Equal(20, groupById[conditions.Single(c => c.Id == 200).GroupId].SmartListId);
            Assert.Equal(20, groupById[conditions.Single(c => c.Id == 201).GroupId].SmartListId);

            var acmeList = SmartListTreeLoader.LoadWithTree(context, 10)!;
            Assert.Equal(new[] { 1 }, SmartListQueryBuilder.Build(context, acmeList).Select(i => i.Id));

            var noRules = SmartListTreeLoader.LoadWithTree(context, 30)!;
            Assert.Equal(2, SmartListQueryBuilder.Build(context, noRules).Count);
        }
    }
}
