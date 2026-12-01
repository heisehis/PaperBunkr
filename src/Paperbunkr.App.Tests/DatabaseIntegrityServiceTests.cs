using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class DatabaseIntegrityServiceTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public DatabaseIntegrityServiceTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_integrity_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void CheckIntegrity_ReturnsTrue_WhenDatabaseFileDoesNotExistYet()
    {
        bool ok = DatabaseIntegrityService.CheckIntegrity(out string? detail);

        Assert.True(ok);
        Assert.Null(detail);
    }

    [Fact]
    public void CheckIntegrity_ReturnsTrue_ForACleanDatabase()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Database.EnsureCreated();
        }
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        bool ok = DatabaseIntegrityService.CheckIntegrity(out string? detail);

        Assert.True(ok);
        Assert.Equal("ok", detail);
    }

    [Fact]
    public void CheckIntegrity_ReturnsFalse_ForACorruptedDatabaseFile()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.Database.EnsureCreated();

            for (int i = 0; i < 500; i++)
            {
                context.Series.Add(new Series { Name = $"Series {i}", Summary = new string('x', 2000) });
            }
            context.SaveChanges();
        }
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        byte[] bytes = File.ReadAllBytes(_dbPath);
        int pageSize = (bytes[16] << 8) | bytes[17];
        if (pageSize == 1) pageSize = 65536;
        int start = 100;
        int length = Math.Min(pageSize - start, bytes.Length - start);
        for (int i = 0; i < length; i++)
        {
            bytes[start + i] = 0xFF;
        }
        File.WriteAllBytes(_dbPath, bytes);

        bool ok = DatabaseIntegrityService.CheckIntegrity(out string? detail);

        Assert.False(ok);
        Assert.NotNull(detail);
        Assert.NotEqual("ok", detail);
    }
}
