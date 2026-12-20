using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class ContinuityMetronMatchResolverTests : IDisposable
{
    private sealed class FakeUniverses(MetronUniverseInfo? info) : IMetronUniverses
    {
        public Task<IReadOnlyList<MetronUniverseInfo>> SearchUniversesAsync(string query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MetronUniverseInfo>>(info is null ? Array.Empty<MetronUniverseInfo>() : new[] { info! });

        public Task<MetronUniverseInfo?> GetUniverseAsync(int universeId, CancellationToken cancellationToken) => Task.FromResult(info);
    }

    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;

    public ContinuityMetronMatchResolverTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_continuitymetron_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Database.EnsureCreated();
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

    private static int SeedSeries(PaperbunkrDbContext context, string name)
    {
        var series = new Series { Name = name };
        context.Series.Add(series);
        context.SaveChanges();
        return series.Id;
    }

    [Fact]
    public void SyncFromIssueDetails_MetronProvider_CreatesContinuityAndMembership()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        int seriesId = SeedSeries(context, "Captain America");

        ContinuityMetronMatchResolver.SyncFromIssueDetails(context, seriesId, ComicProvider.Metron,
            new[] { new ComicVineIdName(21, "Earth-616") });

        var continuity = context.Continuities.Single();
        Assert.Equal("Earth-616", continuity.Name);
        Assert.Equal("21", continuity.MetronId);
        Assert.True(context.ContinuityMemberships.Any(m => m.ContinuityId == continuity.Id && m.SeriesId == seriesId));
    }

    [Fact]
    public void SyncFromIssueDetails_ComicVineProvider_IsANoOp()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        int seriesId = SeedSeries(context, "Captain America");

        ContinuityMetronMatchResolver.SyncFromIssueDetails(context, seriesId, ComicProvider.ComicVine,
            new[] { new ComicVineIdName(21, "Earth-616") });

        Assert.Empty(context.Continuities);
    }

    [Fact]
    public void SyncFromIssueDetails_DoesNotMergeSameNameWhenMetronUniverseIdIsDifferent()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        int seriesId = SeedSeries(context, "Captain America");
        context.Continuities.Add(new Continuity { Name = "Earth-616", WikidataId = "Q2246088", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        context.SaveChanges();

        ContinuityMetronMatchResolver.SyncFromIssueDetails(context, seriesId, ComicProvider.Metron,
            new[] { new ComicVineIdName(21, "Earth-616") });

        Assert.Equal(2, context.Continuities.Count());
        int wikidataContinuityId = context.Continuities.AsEnumerable().Single(c => c.WikidataId is not null).Id;
        Assert.Equal("Q2246088", context.Continuities.Find(wikidataContinuityId)!.WikidataId);
        var metronContinuity = context.Continuities.Single(c => c.MetronId == "21");
        Assert.Equal("Earth-616", metronContinuity.Name);
        Assert.Contains(context.ComicMetadataExternalIds, link =>
            link.EntityKind == ComicMetadataEntityKind.Continuity
            && link.EntityId == metronContinuity.Id
            && link.Provider == ComicProvider.Metron
            && link.ExternalId == "21");
        Assert.DoesNotContain(context.ContinuityMemberships, membership => membership.ContinuityId == wikidataContinuityId);
    }

    [Fact]
    public void SyncFromIssueDetails_ReusesExistingContinuityByMetronIdWhenItsNameChanged()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        int seriesId = SeedSeries(context, "Captain America");
        context.Continuities.Add(new Continuity { Name = "Old universe label", MetronId = "21", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        context.SaveChanges();

        ContinuityMetronMatchResolver.SyncFromIssueDetails(context, seriesId, ComicProvider.Metron,
            new[] { new ComicVineIdName(21, "Earth-616") });

        Assert.Single(context.Continuities);
        Assert.True(context.ContinuityMemberships.Any(membership => membership.SeriesId == seriesId && membership.Continuity.MetronId == "21"));
    }

    [Fact]
    public async Task RefreshUniverseDetailsAsync_RefreshesNameDesignationPublisherAndDescriptionByMetronId()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        var continuity = new Continuity
        {
            Name = "Old label", MetronId = "21", Designation = "Old designation",
            Publisher = "Old publisher", Description = "Old description",
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
        };
        context.Continuities.Add(continuity);
        context.SaveChanges();
        var source = new FakeUniverses(new MetronUniverseInfo(21, "Earth-616", "616", "Marvel", "The main universe."));

        bool changed = await ContinuityMetronMatchResolver.RefreshUniverseDetailsAsync(context, source, 21, CancellationToken.None);

        Assert.True(changed);
        Assert.Equal(("Earth-616", "616", "Marvel", "The main universe."),
            (continuity.Name, continuity.Designation, continuity.Publisher, continuity.Description));
    }
}
