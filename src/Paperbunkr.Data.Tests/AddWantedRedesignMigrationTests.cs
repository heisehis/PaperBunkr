using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class AddWantedRedesignMigrationTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;

    public AddWantedRedesignMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_wanted_redesign_mig_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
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

    [Fact]
    public void ExistingFollowedSeries_PauseWhenTheyEnd_AndAnExplicitNoSurvivesASave()
    {
        using (var ctx = new PaperbunkrDbContext(_dbOptions))
        {
            ctx.GetService<IMigrator>().Migrate("20261201132211_AddLibrarySnapshotBooks");
            ctx.Database.ExecuteSqlRaw(
                "INSERT INTO WatchedSeries (ExternalVolumeId, Provider, Name, WatchFutureReleases, IsPaused, AddedAt) VALUES (10, 1, 'Spawn', 1, 0, '2026-11-01 00:00:00')");
        }

        using (var ctx = new PaperbunkrDbContext(_dbOptions))
        {
            ctx.Database.Migrate();
        }

        using (var ctx = new PaperbunkrDbContext(_dbOptions))
        {
            var watched = ctx.WatchedSeries.Single();
            Assert.True(watched.PauseWhenEnded);
            Assert.Equal(WatchedSeriesPauseReason.None, watched.PausedReason);
            Assert.Null(watched.StopAfterIssue);
            watched.PauseWhenEnded = false;
            watched.StopAfterIssue = "360";
            ctx.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = 10, Name = "Spawn", SeriesType = "Ongoing Series", Status = "Ongoing", FetchedAt = DateTime.UtcNow });
            ctx.PullListReleases.Add(new PullListRelease { ExternalIssueId = 1, SeriesId = 10, SeriesName = "Spawn", IssueNumber = "350", StoreDate = new DateTime(2026, 12, 2), FetchedAt = DateTime.UtcNow, Price = 3.99m, PriceCurrency = "USD" });
            ctx.GetOrCreateAppSettings().WantedDownloadHintDismissed = true;
            ctx.SaveChanges();
        }

        using (var ctx = new PaperbunkrDbContext(_dbOptions))
        {
            var watched = ctx.WatchedSeries.Single();
            Assert.False(watched.PauseWhenEnded);
            Assert.Equal("360", watched.StopAfterIssue);
            Assert.Equal("Ongoing Series", ctx.ReleaseSeries.Single().SeriesType);
            Assert.Equal(3.99m, ctx.PullListReleases.Single().Price);
            Assert.True(ctx.GetOrCreateAppSettings().WantedDownloadHintDismissed);
        }
    }

    [Fact]
    public void ANewWatchedSeries_PausesWhenItEndsByDefault()
    {
        using (var ctx = new PaperbunkrDbContext(_dbOptions))
        {
            ctx.Database.Migrate();
            ctx.WatchedSeries.Add(new WatchedSeries { ExternalVolumeId = 5, Name = "Saga", AddedAt = DateTime.UtcNow });
            ctx.SaveChanges();
        }

        using (var ctx = new PaperbunkrDbContext(_dbOptions))
        {
            Assert.True(ctx.WatchedSeries.Single().PauseWhenEnded);
        }
    }
}
