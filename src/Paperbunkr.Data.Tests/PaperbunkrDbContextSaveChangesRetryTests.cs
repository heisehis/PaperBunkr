using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class PaperbunkrDbContextSaveChangesRetryTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;

    public PaperbunkrDbContextSaveChangesRetryTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_dbcontext_retry_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath};Default Timeout=1").Options;
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void SaveChanges_LockReleasedWithinRetryWindow_SucceedsWithoutThrowing()
    {
        using var lockingConnection = new SqliteConnection($"Data Source={_dbPath}");
        lockingConnection.Open();
        using (var begin = lockingConnection.CreateCommand())
        {
            begin.CommandText = "BEGIN IMMEDIATE;";
            begin.ExecuteNonQuery();
        }
        using (var write = lockingConnection.CreateCommand())
        {
            write.CommandText = "PRAGMA user_version = 1;";
            write.ExecuteNonQuery();
        }

        var releaseLock = new Timer(_ =>
        {
            using var commit = lockingConnection.CreateCommand();
            commit.CommandText = "COMMIT;";
            commit.ExecuteNonQuery();
        }, null, dueTime: 1800, period: Timeout.Infinite);

        try
        {
            using var context = new PaperbunkrDbContext(_dbOptions);
            context.Series.Add(new Series { Name = "Written Under Contention" });

            var exception = Record.Exception(() => context.SaveChanges());

            Assert.Null(exception);
            using var verify = new PaperbunkrDbContext(_dbOptions);
            Assert.Contains(verify.Series, s => s.Name == "Written Under Contention");
        }
        finally
        {
            releaseLock.Dispose();
        }
    }

    [Fact]
    public void IsTransientLockError_NonLockDbUpdateException_ReturnsFalse()
    {
        var constraintViolation = new SqliteException("constraint failed", 19);
        var wrapped = new DbUpdateException("failed", constraintViolation);

        Assert.False(PaperbunkrDbContext.IsTransientLockError(wrapped));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void IsTransientLockError_LockErrorCodes_ReturnsTrue(int sqliteErrorCode)
    {
        var lockError = new SqliteException("database is locked", sqliteErrorCode);
        var wrapped = new DbUpdateException("failed", lockError);

        Assert.True(PaperbunkrDbContext.IsTransientLockError(wrapped));
    }
}
