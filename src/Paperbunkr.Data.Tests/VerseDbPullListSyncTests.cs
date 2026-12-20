using System.Net;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class VerseDbPullListSyncTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_versedb_pull_{Guid.NewGuid():N}.db");

    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public VerseDbPullListSyncTests()
    {
        using var context = new PaperbunkrDbContext(Options);
        context.Database.EnsureCreated();
        var settings = context.GetOrCreateAppSettings();
        settings.VerseDbSyncEnabled = true;
        settings.VerseDbSyncPullList = true;
        context.SaveChanges();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    private sealed class FakeApi : IVerseDbPullListApi
    {
        public List<VerseDbPullEntry> Remote { get; } = new();
        public List<int> Added { get; } = new();
        public List<int> Removed { get; } = new();
        public HttpStatusCode WriteStatus { get; set; } = HttpStatusCode.Created;

        public Task<VerseDbPage<VerseDbPullEntry>> ListPullListAsync(int page, CancellationToken cancellationToken) =>
            Task.FromResult(new VerseDbPage<VerseDbPullEntry>(page == 1 ? Remote : new List<VerseDbPullEntry>(), false,
                new VerseDbWriteResult(HttpStatusCode.OK, null, null, null)));

        public Task<VerseDbWriteResult> AddToPullListAsync(int seriesId, CancellationToken cancellationToken)
        {
            Added.Add(seriesId);
            return Task.FromResult(new VerseDbWriteResult(WriteStatus, null, null, null));
        }

        public Task<VerseDbWriteResult> RemoveFromPullListAsync(int seriesId, CancellationToken cancellationToken)
        {
            Removed.Add(seriesId);
            return Task.FromResult(new VerseDbWriteResult(WriteStatus == HttpStatusCode.Created ? HttpStatusCode.NoContent : WriteStatus, null, null, null));
        }
    }

    private int Watch(int verseDbSeriesId, bool follow = true, string name = "Series")
    {
        using var context = new PaperbunkrDbContext(Options);
        var watched = new WatchedSeries { Provider = ComicProvider.VerseDB, ExternalVolumeId = verseDbSeriesId, Name = name, WatchFutureReleases = follow, AddedAt = DateTime.UtcNow };
        context.WatchedSeries.Add(watched);
        context.SaveChanges();
        return watched.Id;
    }

    private void Link(int watchedId, int verseDbSeriesId)
    {
        using var context = new PaperbunkrDbContext(Options);
        context.AccountSyncLinks.Add(new AccountSyncLink
        {
            Provider = ComicProvider.VerseDB, Kind = AccountSyncKind.PullListSeries, LocalId = watchedId, RemoteId = verseDbSeriesId.ToString(), SyncedAt = DateTime.UtcNow,
        });
        context.SaveChanges();
    }

    private VerseDbPullListSync Sync(FakeApi api) => new(() => new PaperbunkrDbContext(Options), api);

    [Fact]
    public async Task FollowedLocalSeriesMissingRemotely_IsAddedAndLinked()
    {
        int id = Watch(11);
        var api = new FakeApi();

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(new[] { 11 }, api.Added);
        Assert.Equal(1, report.AddedRemotely);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Contains(context.AccountSyncLinks, l => l.Kind == AccountSyncKind.PullListSeries && l.LocalId == id);
    }

    [Fact]
    public async Task FollowedLocalSeriesAlreadyRemote_IsLinkedWithoutAWrite()
    {
        Watch(11);
        var api = new FakeApi();
        api.Remote.Add(new VerseDbPullEntry(11, "Series", null, null, null, "active"));

        await Sync(api).RunAsync(CancellationToken.None);

        Assert.Empty(api.Added);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Single(context.AccountSyncLinks);
    }

    [Fact]
    public async Task RemoteOnlySeries_IsFollowedLocallyAndLinkedToAMatchingLocalSeries()
    {
        int localSeriesId;
        using (var context = new PaperbunkrDbContext(Options))
        {
            var series = new Series { Name = "Saga" };
            context.Series.Add(series);
            context.SaveChanges();
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Series, EntityId = series.Id, Provider = ComicProvider.VerseDB, ExternalId = "21",
            });
            context.SaveChanges();
            localSeriesId = series.Id;
        }

        var api = new FakeApi();
        api.Remote.Add(new VerseDbPullEntry(21, "Saga", "Image", 2012, null, "active"));

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(1, report.FollowedLocally);
        using var verify = new PaperbunkrDbContext(Options);
        var watched = verify.WatchedSeries.Single(w => w.Provider == ComicProvider.VerseDB);
        Assert.True(watched.WatchFutureReleases);
        Assert.Equal(21, watched.ExternalVolumeId);
        Assert.Equal(localSeriesId, watched.SeriesId);
        Assert.Single(verify.AccountSyncLinks);
    }

    [Fact]
    public async Task CanceledRemoteEntries_AreIgnored()
    {
        var api = new FakeApi();
        api.Remote.Add(new VerseDbPullEntry(21, "Saga", null, null, null, "canceled"));

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(0, report.FollowedLocally);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Empty(context.WatchedSeries);
    }

    [Fact]
    public async Task LocalUnfollowOfALinkedSeries_RemovesItRemotely()
    {
        int id = Watch(11, follow: false);
        Link(id, 11);
        var api = new FakeApi();
        api.Remote.Add(new VerseDbPullEntry(11, "Series", null, null, null, "active"));

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(new[] { 11 }, api.Removed);
        Assert.Equal(1, report.RemovedRemotely);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Empty(context.AccountSyncLinks);
    }

    [Fact]
    public async Task RemoteRemovalOfALinkedSeries_OnlyUnfollowsLocally()
    {
        int id = Watch(11, name: "Series Eleven");
        Link(id, 11);
        var api = new FakeApi();

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Empty(api.Removed);
        Assert.Equal(1, report.UnfollowedLocally);
        Assert.Contains("Series Eleven", report.UnfollowedNames);
        using var context = new PaperbunkrDbContext(Options);
        Assert.False(context.WatchedSeries.Single().WatchFutureReleases);
        Assert.Empty(context.AccountSyncLinks);
    }

    [Fact]
    public async Task RefusedWrite_NamesTheScope_AndStops()
    {
        Watch(11);
        Watch(12);
        var api = new FakeApi { WriteStatus = HttpStatusCode.Forbidden };

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Contains("write:pull-list", report.MissingScopes);
        Assert.Single(api.Added);
    }

    [Fact]
    public async Task SwitchedOff_DoesNothing()
    {
        using (var context = new PaperbunkrDbContext(Options))
        {
            context.GetOrCreateAppSettings().VerseDbSyncPullList = false;
            context.SaveChanges();
        }

        Watch(11);
        var api = new FakeApi();

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.True(report.SwitchedOff);
        Assert.Empty(api.Added);
    }
}
