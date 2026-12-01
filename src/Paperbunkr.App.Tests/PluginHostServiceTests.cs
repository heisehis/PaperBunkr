using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Plugins;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class PluginHostServiceTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public PluginHostServiceTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_plugin_host_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); }
        catch (IOException) { }
    }

    private static CSharpCommand MakeCommand(bool enabled) => new()
    {
        PluginKey = "sample",
        Hook = "Startup",
        Key = "sample.cmd",
        Name = "Sample",
        Enabled = enabled,
        ScriptPath = "unused.csx",
    };

    [Fact]
    public void SetCommandEnabled_writes_a_new_override_row_when_none_exists()
    {
        var host = new PluginHostService();
        var command = MakeCommand(enabled: true);

        host.SetCommandEnabled(command, enabled: false);

        Assert.False(command.Enabled);
        using var context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options);
        var row = Assert.Single(context.PluginCommandStates);
        Assert.Equal("sample", row.PluginKey);
        Assert.Equal("sample.cmd", row.CommandKey);
        Assert.False(row.Enabled);
    }

    [Fact]
    public void SetCommandEnabled_updates_the_existing_row_instead_of_duplicating_it()
    {
        var host = new PluginHostService();
        var command = MakeCommand(enabled: true);

        host.SetCommandEnabled(command, enabled: false);
        host.SetCommandEnabled(command, enabled: true);

        using var context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options);
        var row = Assert.Single(context.PluginCommandStates);
        Assert.True(row.Enabled);
    }
}
