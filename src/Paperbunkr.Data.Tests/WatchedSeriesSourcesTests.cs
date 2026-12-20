using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public sealed class WatchedSeriesSourcesTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_sources_{Guid.NewGuid():N}.db");

    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public WatchedSeriesSourcesTests()
    {
        using var context = new PaperbunkrDbContext(Options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    [Fact]
    public void OneRow_ShowsItsProviderUnlessComicVine()
    {
        using var context = new PaperbunkrDbContext(Options);
        var verse = new WatchedSeries { Provider = ComicProvider.VerseDB, ExternalVolumeId = 5, Name = "A" };
        var metron = new WatchedSeries { Provider = ComicProvider.Metron, ExternalVolumeId = 6, Name = "B" };
        var cv = new WatchedSeries { Provider = ComicProvider.ComicVine, ExternalVolumeId = 7, Name = "C" };
        context.WatchedSeries.AddRange(verse, metron, cv);
        context.SaveChanges();

        var badges = WatchedSeriesSources.Badges(context, new[] { verse, metron, cv });

        Assert.Equal("VerseDB", badges[verse.Id]);
        Assert.Equal("Metron", badges[metron.Id]);
        Assert.Null(badges[cv.Id]);
    }

    [Fact]
    public void TwoRowsOnTheSameLocalSeries_BothShowBothProviders()
    {
        using var context = new PaperbunkrDbContext(Options);
        var series = new Series { Name = "Amazing Spider-Man" };
        context.Series.Add(series);
        context.SaveChanges();
        var metron = new WatchedSeries { Provider = ComicProvider.Metron, ExternalVolumeId = 77, Name = "Amazing Spider-Man", SeriesId = series.Id };
        var verse = new WatchedSeries { Provider = ComicProvider.VerseDB, ExternalVolumeId = 5, Name = "Amazing Spider-Man" };
        context.WatchedSeries.AddRange(metron, verse);
        context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
        {
            EntityKind = ComicMetadataEntityKind.Series, EntityId = series.Id, Provider = ComicProvider.VerseDB, ExternalId = "5",
        });
        context.SaveChanges();

        var badges = WatchedSeriesSources.Badges(context, new[] { metron, verse });

        Assert.Equal("Metron + VerseDB", badges[metron.Id]);
        Assert.Equal("Metron + VerseDB", badges[verse.Id]);
    }

    [Fact]
    public void SameNameButNoSharedLocalSeries_StaysSeparate()
    {
        using var context = new PaperbunkrDbContext(Options);
        var metron = new WatchedSeries { Provider = ComicProvider.Metron, ExternalVolumeId = 77, Name = "Batman" };
        var verse = new WatchedSeries { Provider = ComicProvider.VerseDB, ExternalVolumeId = 5, Name = "Batman" };
        context.WatchedSeries.AddRange(metron, verse);
        context.SaveChanges();

        var badges = WatchedSeriesSources.Badges(context, new[] { metron, verse });

        Assert.Equal("Metron", badges[metron.Id]);
        Assert.Equal("VerseDB", badges[verse.Id]);
    }
}
