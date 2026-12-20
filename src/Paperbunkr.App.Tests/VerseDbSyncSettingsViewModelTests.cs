using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Scheduling;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Tests;

public sealed class VerseDbSyncSettingsViewModelTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_versedb_prefs_{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<PaperbunkrDbContext> _options;

    public VerseDbSyncSettingsViewModelTests()
    {
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = Db();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch (IOException) { }
    }

    private PaperbunkrDbContext Db() => new(_options);

    private VerseDbSyncSettingsViewModel Vm(bool withToken) => new(Db, new ActivityService(action => action(), _ => { }),
        createSync: factory => withToken ? new VerseDbAccountSync(factory, new NoOpApi()) : null,
        runInBackground: work => work());

    private sealed class NoOpApi : IVerseDbAccountApi
    {
        private static Task<VerseDbWriteResult> Ok() => Task.FromResult(new VerseDbWriteResult(System.Net.HttpStatusCode.Created, null, null, null));

        public Task<VerseDbWriteResult> MarkReadAsync(int issueId, DateOnly? readAt, int? variantId, CancellationToken cancellationToken) => Ok();

        public Task<VerseDbWriteResult> AddCopyAsync(int issueId, float? personalRating, int? variantId, Guid idempotencyKey, CancellationToken cancellationToken) => Ok();

        public Task<VerseDbWriteResult> UpdateCopyRatingAsync(int issueId, long copyId, float personalRating, CancellationToken cancellationToken) => Ok();

        public Task<VerseDbWriteResult> AddToWishListAsync(int issueId, int? variantId, CancellationToken cancellationToken) => Ok();

        public Task<VerseDbPage<VerseDbReadStatusEntry>> ListReadStatusAsync(int page, CancellationToken cancellationToken) =>
            Task.FromResult(new VerseDbPage<VerseDbReadStatusEntry>(Array.Empty<VerseDbReadStatusEntry>(), false, new VerseDbWriteResult(System.Net.HttpStatusCode.OK, null, null, null)));

        public Task<VerseDbPage<VerseDbCopyEntry>> ListCollectionAsync(int page, CancellationToken cancellationToken) =>
            Task.FromResult(new VerseDbPage<VerseDbCopyEntry>(Array.Empty<VerseDbCopyEntry>(), false, new VerseDbWriteResult(System.Net.HttpStatusCode.OK, null, null, null)));
    }

    [Fact]
    public void Switches_StartOffAndPersist()
    {
        var vm = Vm(withToken: true);
        Assert.False(vm.IsEnabled);
        Assert.False(vm.SyncReading);

        vm.IsEnabled = true;
        vm.SyncReading = true;
        vm.SyncCollection = true;
        vm.SyncWishList = true;
        vm.SyncPullList = true;

        using var context = Db();
        var settings = context.GetOrCreateAppSettings();
        Assert.True(settings.VerseDbSyncEnabled);
        Assert.True(settings.VerseDbSyncReading);
        Assert.True(settings.VerseDbSyncCollection);
        Assert.True(settings.VerseDbSyncWishList);
        Assert.True(settings.VerseDbSyncPullList);
    }

    [Fact]
    public void TurningSyncOnOrOff_TellsTheScheduler()
    {
        var vm = Vm(withToken: true);
        var seen = new List<bool>();
        vm.SetScheduledTaskEnabled = seen.Add;

        vm.IsEnabled = true;
        vm.IsEnabled = false;

        Assert.Equal(new[] { true, false }, seen);
    }

    [Fact]
    public async Task SyncNow_WithoutAToken_SaysSo()
    {
        var vm = Vm(withToken: false);

        await vm.SyncNowCommand.ExecuteAsync(null);

        Assert.Equal(VerseDbAccountSyncRunner.NoTokenMessage, vm.StatusText);
    }

    [Fact]
    public async Task SyncNow_WhileSwitchedOff_ReportsItIsOff()
    {
        var vm = Vm(withToken: true);

        await vm.SyncNowCommand.ExecuteAsync(null);

        Assert.Contains("off", vm.StatusText);
    }

    [Fact]
    public void TheScheduledTask_IsRegisteredHourlyAndOffByDefault()
    {
        var task = Assert.Single(ScheduledTaskCatalog.All, t => t.Id == ScheduledTaskCatalog.VerseDbSync);

        Assert.Equal(TimeSpan.FromHours(1), task.DefaultInterval);
        Assert.False(task.DefaultEnabled);
    }
}
