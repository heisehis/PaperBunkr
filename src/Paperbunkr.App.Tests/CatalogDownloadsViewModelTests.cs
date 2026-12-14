using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Opds;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class CatalogDownloadsViewModelTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_cdvm_{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<PaperbunkrDbContext> _options;

    public CatalogDownloadsViewModelTests()
    {
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private PaperbunkrDbContext Db() => new(_options);

    private void Add(string title, OpdsDownloadJobStatus status, string? error = null)
    {
        using var db = Db();
        db.OpdsDownloadJobs.Add(new OpdsDownloadJob
        {
            CatalogId = 1, EntryId = title, Title = title, EntryJson = "{}", LinkHref = "https://x/y", Status = status,
            Error = error, SortOrder = db.OpdsDownloadJobs.Count() + 1, CreatedUtc = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    private (CatalogDownloadsViewModel Vm, OpdsDownloadQueue Queue) Build()
    {
        var queue = new OpdsDownloadQueue(() => Db(), useHeavyLane: false);
        var vm = new CatalogDownloadsViewModel(() => Db(), action => action());
        vm.Attach(queue);
        return (vm, queue);
    }

    [Fact]
    public void Rows_OfferTheActionsThatFitEachState()
    {
        Add("waiting", OpdsDownloadJobStatus.Queued);
        Add("broken", OpdsDownloadJobStatus.Failed, "The catalog no longer has this file.");
        Add("finished", OpdsDownloadJobStatus.Done);

        var (vm, _) = Build();

        Assert.True(vm.HasRows);
        Assert.Equal("1 to go · 1 failed", vm.Summary);
        Assert.True(vm.Rows[0].CanPause);
        Assert.True(vm.Rows[1].CanRetry);
        Assert.Equal("The catalog no longer has this file.", vm.Rows[1].StatusText);
        Assert.False(vm.Rows[2].CanCancel);
    }

    [Fact]
    public void Commands_UpdateTheListAndClearingKeepsUnfinishedRows()
    {
        Add("waiting", OpdsDownloadJobStatus.Queued);
        Add("finished", OpdsDownloadJobStatus.Done);
        var (vm, _) = Build();

        vm.PauseCommand.Execute(vm.Rows[0]);
        Assert.True(vm.Rows[0].CanResume);

        vm.ClearFinishedCommand.Execute(null);

        Assert.Equal("waiting", Assert.Single(vm.Rows).Title);
        Assert.False(vm.HasFinished);
    }

    [Fact]
    public void TheDatabaseModelMatchesTheMigrations()
    {
        using var db = Db();
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
