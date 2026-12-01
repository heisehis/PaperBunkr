using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class PaperbunkrDbTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public PaperbunkrDbTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_pragma_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
            if (File.Exists(_dbPath + "-wal")) File.Delete(_dbPath + "-wal");
            if (File.Exists(_dbPath + "-shm")) File.Delete(_dbPath + "-shm");
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void CreateContext_SetsWalModeAndFullSynchronous()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Database.EnsureCreated();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_dbPath}");
        conn.Open();

        using var journalCmd = conn.CreateCommand();
        journalCmd.CommandText = "PRAGMA journal_mode;";
        string journalMode = (string)journalCmd.ExecuteScalar()!;
        Assert.Equal("wal", journalMode, ignoreCase: true);

        using var syncCmd = conn.CreateCommand();
        syncCmd.CommandText = "PRAGMA synchronous;";
        long synchronous = (long)syncCmd.ExecuteScalar()!;
        Assert.Equal(2, synchronous);
    }

    [Fact]
    public void CreateContext_SetsForeignKeysOn()
    {
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();

        using var cmd = context.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys;";
        long foreignKeys = (long)cmd.ExecuteScalar()!;
        Assert.Equal(1, foreignKeys);
    }
}
