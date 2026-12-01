using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ToastRequestTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;
    private readonly CoverCacheTestRedirect _coverRedirect;

    public ToastRequestTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_toastrequest_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        _coverRedirect = new CoverCacheTestRedirect();

        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        _coverRedirect.Dispose();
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
    public void ShowToastForPlugin_RaisesAToastRequest_WithDefaultInfoSeverity()
    {
        var vm = new MainViewModel();
        ToastRequest? captured = null;
        vm.ToastRequested += r => captured = r;

        vm.ShowToastForPlugin("Plugin error", "Something went wrong.");

        Assert.NotNull(captured);
        Assert.Equal("Plugin error", captured!.Title);
        Assert.Equal("Something went wrong.", captured.Message);
        Assert.Equal(ToastSeverity.Info, captured.Severity);
        Assert.Null(captured.Actions);
    }

    [Fact]
    public void ShowMinimizeToTrayNotice_RaisesAToastRequest()
    {
        var vm = new MainViewModel();
        ToastRequest? captured = null;
        vm.ToastRequested += r => captured = r;

        vm.ShowMinimizeToTrayNotice();

        Assert.NotNull(captured);
        Assert.Equal("Still running", captured!.Title);
    }
}
