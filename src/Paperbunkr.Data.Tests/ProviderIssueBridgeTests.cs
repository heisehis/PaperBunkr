using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class ProviderIssueBridgeTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_bridge_{Guid.NewGuid():N}.db");

    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public ProviderIssueBridgeTests()
    {
        using var context = new PaperbunkrDbContext(Options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    private sealed class FakeSource : IProviderBridgeSource
    {
        public IReadOnlyList<ComicIssueHit> UpcHits { get; set; } = Array.Empty<ComicIssueHit>();
        public IReadOnlyList<ComicIssueHit> IsbnHits { get; set; } = Array.Empty<ComicIssueHit>();
        public ComicVineIssueDetails? Details { get; set; }
        public bool Throw { get; set; }
        public int Calls { get; private set; }

        public Task<IReadOnlyList<ComicIssueHit>> FindByUpcAsync(string upc, CancellationToken cancellationToken)
        {
            Calls++;
            if (Throw) throw new ComicVineException("Rate limited", 429);
            return Task.FromResult(UpcHits);
        }

        public Task<IReadOnlyList<ComicIssueHit>> FindByIsbnAsync(string isbn, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(IsbnHits);
        }

        public IReadOnlyList<ComicIssueHit> NumberHits { get; set; } = Array.Empty<ComicIssueHit>();
        public List<(int Series, string Number)> NumberQueries { get; } = new();

        public Task<IReadOnlyList<ComicIssueHit>> FindByNumberAsync(int metronSeriesId, string number, CancellationToken cancellationToken)
        {
            NumberQueries.Add((metronSeriesId, number));
            return Task.FromResult(NumberHits);
        }

        public Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken) =>
            Task.FromResult(Details);
    }

    private static ComicVineIssueDetails MetronDetails(string? upc, string? isbn = null, params (int Id, string Name)[] universes)
    {
        var none = new ComicVineDatePart(null, null, null);
        return new ComicVineIssueDetails(900, 77, "Amazing Spider-Man", "1", "Title", null, none, none, null,
            Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineIdName>(),
            Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineCredit>(),
            Universes: universes.Select(u => new ComicVineIdName(u.Id, u.Name)).ToList(), Isbn: isbn, Upc: upc);
    }

    private (int IssueId, int SeriesId) SeedVerseDbIssue(string? upc = "759606202373", string? isbn = null, bool withMetron = false, int verseDbId = 5001)
    {
        using var context = new PaperbunkrDbContext(Options);
        var series = new Series { Name = "Amazing Spider-Man" };
        var issue = new Issue { Number = "1", Upc = upc, ISBN = isbn };
        series.Issues.Add(issue);
        context.Series.Add(series);
        context.SaveChanges();
        context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
        {
            EntityKind = ComicMetadataEntityKind.Issue, EntityId = issue.Id, Provider = ComicProvider.VerseDB, ExternalId = verseDbId.ToString(),
        });
        if (withMetron)
        {
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Issue, EntityId = issue.Id, Provider = ComicProvider.Metron, ExternalId = "900",
            });
        }

        context.SaveChanges();
        return (issue.Id, series.Id);
    }

    private async Task<ProviderBridgeResult> Run(int issueId, FakeSource source)
    {
        using var context = new PaperbunkrDbContext(Options);
        return await ProviderIssueBridge.LinkVerseDbIssueToMetronAsync(context, issueId, source, CancellationToken.None);
    }

    [Fact]
    public async Task SingleBarcodeHit_LinksIssueAndSeriesAndWritesMetronEvidence()
    {
        var (issueId, seriesId) = SeedVerseDbIssue();
        var source = new FakeSource
        {
            UpcHits = new[] { new ComicIssueHit(900, 77) },
            Details = MetronDetails("75960620237300111", null, (21, "Earth-616")),
        };

        var result = await Run(issueId, source);

        Assert.Equal(ProviderBridgeOutcome.Linked, result.Outcome);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Equal("900", context.ComicMetadataExternalIds.Single(e => e.EntityKind == ComicMetadataEntityKind.Issue
            && e.EntityId == issueId && e.Provider == ComicProvider.Metron).ExternalId);
        Assert.Equal("77", context.ComicMetadataExternalIds.Single(e => e.EntityKind == ComicMetadataEntityKind.Series
            && e.EntityId == seriesId && e.Provider == ComicProvider.Metron).ExternalId);
        var evidence = context.IssueUniverseEvidence.Single(e => e.IssueId == issueId && e.Provider == ComicProvider.Metron);
        Assert.Equal("21", evidence.ExternalUniverseId);
        var membership = Assert.Single(context.ContinuityMemberships);
        Assert.Equal(seriesId, membership.SeriesId);
        Assert.Equal("21", context.Continuities.Single().MetronId);
    }

    [Fact]
    public async Task IsbnIsUsedWhenThereIsNoUpc()
    {
        var (issueId, _) = SeedVerseDbIssue(upc: null, isbn: "0-7851-3040-9");
        var source = new FakeSource
        {
            IsbnHits = new[] { new ComicIssueHit(900, 77) },
            Details = MetronDetails(null, "9780785130406"),
        };

        Assert.Equal(ProviderBridgeOutcome.Linked, (await Run(issueId, source)).Outcome);
    }

    [Fact]
    public async Task NoBarcode_MakesNoRequest()
    {
        var (issueId, _) = SeedVerseDbIssue(upc: null);
        var source = new FakeSource();

        Assert.Equal(ProviderBridgeOutcome.NoBarcode, (await Run(issueId, source)).Outcome);
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task NoHit_AndTwoHits_LinkNothing()
    {
        var (issueId, _) = SeedVerseDbIssue();
        Assert.Equal(ProviderBridgeOutcome.NoMatch, (await Run(issueId, new FakeSource())).Outcome);

        var ambiguous = new FakeSource { UpcHits = new[] { new ComicIssueHit(900, 77), new ComicIssueHit(901, 77) } };
        Assert.Equal(ProviderBridgeOutcome.Ambiguous, (await Run(issueId, ambiguous)).Outcome);

        using var context = new PaperbunkrDbContext(Options);
        Assert.DoesNotContain(context.ComicMetadataExternalIds, e => e.Provider == ComicProvider.Metron);
    }

    [Fact]
    public async Task HitWhoseDetailsDisagreeOnBarcode_IsRejected()
    {
        var (issueId, _) = SeedVerseDbIssue();
        var source = new FakeSource
        {
            UpcHits = new[] { new ComicIssueHit(900, 77) },
            Details = MetronDetails("111111111111"),
        };

        Assert.Equal(ProviderBridgeOutcome.Mismatch, (await Run(issueId, source)).Outcome);
        using var context = new PaperbunkrDbContext(Options);
        Assert.DoesNotContain(context.ComicMetadataExternalIds, e => e.Provider == ComicProvider.Metron);
    }

    [Fact]
    public async Task SeriesOwnedByAnotherLocalSeries_IsAConflictAndNothingIsOverwritten()
    {
        var (issueId, seriesId) = SeedVerseDbIssue();
        using (var context = new PaperbunkrDbContext(Options))
        {
            var other = new Series { Name = "Amazing Spider-Man (Metron copy)" };
            context.Series.Add(other);
            context.SaveChanges();
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Series, EntityId = other.Id, Provider = ComicProvider.Metron, ExternalId = "77",
            });
            context.SaveChanges();
        }

        var source = new FakeSource
        {
            UpcHits = new[] { new ComicIssueHit(900, 77) },
            Details = MetronDetails("759606202373"),
        };

        var result = await Run(issueId, source);

        Assert.Equal(ProviderBridgeOutcome.SeriesConflict, result.Outcome);
        using var verify = new PaperbunkrDbContext(Options);
        Assert.DoesNotContain(verify.ComicMetadataExternalIds, e => e.EntityKind == ComicMetadataEntityKind.Series
            && e.EntityId == seriesId && e.Provider == ComicProvider.Metron);
        Assert.Contains(verify.ComicMetadataExternalIds, e => e.EntityKind == ComicMetadataEntityKind.Issue
            && e.EntityId == issueId && e.Provider == ComicProvider.Metron);
    }

    [Fact]
    public async Task AlreadyLinkedIssue_IsSkippedWithoutRequests()
    {
        var (issueId, _) = SeedVerseDbIssue(withMetron: true);
        var source = new FakeSource();

        Assert.Equal(ProviderBridgeOutcome.AlreadyLinked, (await Run(issueId, source)).Outcome);
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task ProviderFailure_ReturnsUnavailableAndLinksNothing()
    {
        var (issueId, _) = SeedVerseDbIssue();
        var source = new FakeSource { Throw = true };

        Assert.Equal(ProviderBridgeOutcome.Unavailable, (await Run(issueId, source)).Outcome);
    }

    [Fact]
    public async Task RerunAfterLinking_IsIdempotent()
    {
        var (issueId, _) = SeedVerseDbIssue();
        var source = new FakeSource
        {
            UpcHits = new[] { new ComicIssueHit(900, 77) },
            Details = MetronDetails("759606202373", null, (21, "Earth-616")),
        };

        Assert.Equal(ProviderBridgeOutcome.Linked, (await Run(issueId, source)).Outcome);
        Assert.Equal(ProviderBridgeOutcome.AlreadyLinked, (await Run(issueId, source)).Outcome);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Single(context.IssueUniverseEvidence.Where(e => e.Provider == ComicProvider.Metron));
    }

    private void LinkSeries(int seriesId, int metronSeriesId)
    {
        using var context = new PaperbunkrDbContext(Options);
        context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
        {
            EntityKind = ComicMetadataEntityKind.Series, EntityId = seriesId, Provider = ComicProvider.Metron, ExternalId = metronSeriesId.ToString(),
        });
        context.SaveChanges();
    }

    [Fact]
    public async Task WhenTheBarcodeFindsNothing_TheKnownSeriesAndNumberAreUsed()
    {
        var (issueId, seriesId) = SeedVerseDbIssue();
        LinkSeries(seriesId, 77);
        var source = new FakeSource { NumberHits = new[] { new ComicIssueHit(900, 77) }, Details = MetronDetails(null) };

        var result = await Run(issueId, source);

        Assert.Equal(ProviderBridgeOutcome.Linked, result.Outcome);
        Assert.True(result.BySeriesNumber);
        Assert.Equal((77, "1"), Assert.Single(source.NumberQueries));
    }

    [Fact]
    public async Task SeriesAndNumber_IsRefusedWhenTheBarcodesContradict()
    {
        var (issueId, seriesId) = SeedVerseDbIssue();
        LinkSeries(seriesId, 77);
        var source = new FakeSource { NumberHits = new[] { new ComicIssueHit(900, 77) }, Details = MetronDetails("111111111111") };

        Assert.Equal(ProviderBridgeOutcome.Mismatch, (await Run(issueId, source)).Outcome);
    }

    [Fact]
    public async Task Backfill_LinksEveryUnlinkedVerseDbIssue_AndSkipsLinkedOnes()
    {
        var (issueId, seriesId) = SeedVerseDbIssue(upc: null);
        LinkSeries(seriesId, 77);
        var source = new FakeSource { NumberHits = new[] { new ComicIssueHit(900, 77) }, Details = MetronDetails(null) };

        var report = await ProviderBridgeBackfill.RunAsync(() => new PaperbunkrDbContext(Options), source, null, CancellationToken.None);
        var second = await ProviderBridgeBackfill.RunAsync(() => new PaperbunkrDbContext(Options), source, null, CancellationToken.None);

        Assert.Equal(1, report.Total);
        Assert.Equal(1, report.BySeriesNumber);
        Assert.False(report.Stopped);
        Assert.Equal(0, second.Total);
        using var context = new PaperbunkrDbContext(Options);
        Assert.Contains(context.ComicMetadataExternalIds, e => e.EntityKind == ComicMetadataEntityKind.Issue && e.EntityId == issueId && e.Provider == ComicProvider.Metron);
    }

    [Fact]
    public async Task Backfill_StopsWhenMetronKeepsFailing()
    {
        for (int i = 0; i < 5; i++) SeedVerseDbIssue(verseDbId: 6000 + i);
        var source = new FakeSource { Throw = true };

        var report = await ProviderBridgeBackfill.RunAsync(() => new PaperbunkrDbContext(Options), source, null, CancellationToken.None);

        Assert.True(report.Stopped);
        Assert.Equal(ProviderBridgeBackfill.MaxConsecutiveFailures, source.Calls);
    }
}
