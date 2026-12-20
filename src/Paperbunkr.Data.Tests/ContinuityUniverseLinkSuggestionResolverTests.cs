using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class ContinuityUniverseLinkSuggestionResolverTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_universe_links_{Guid.NewGuid():N}.db");
    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public ContinuityUniverseLinkSuggestionResolverTests()
    {
        using var context = new PaperbunkrDbContext(Options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    private static (Series Series, Issue[] Issues) SeedSeries(PaperbunkrDbContext context, string name, int issueCount)
    {
        var series = new Series { Name = name };
        var issues = Enumerable.Range(1, issueCount).Select(number => new Issue { Number = number.ToString() }).ToArray();
        series.Issues.AddRange(issues);
        context.Series.Add(series);
        context.SaveChanges();
        return (series, issues);
    }

    private static void AddPair(PaperbunkrDbContext context, Issue issue, string metronId = "21", string verseDbId = "33",
        string metronName = "Earth-616", string verseDbName = "Marvel Universe")
    {
        context.IssueUniverseEvidence.AddRange(
            new IssueUniverseEvidence
            {
                IssueId = issue.Id, Provider = ComicProvider.Metron, ExternalUniverseId = metronId, Name = metronName,
            },
            new IssueUniverseEvidence
            {
                IssueId = issue.Id, Provider = ComicProvider.VerseDB, ExternalUniverseId = verseDbId, Name = verseDbName,
            });
        context.SaveChanges();
    }

    [Fact]
    public void GetSuggestions_RequiresTwoDistinctMatchedIssues_AndShowsProviderIdsAndEvidence()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (series, issues) = SeedSeries(context, "Amazing Spider-Man", 2);
        AddPair(context, issues[0]);
        AddPair(context, issues[1]);

        var suggestion = Assert.Single(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));

        Assert.Equal("21", suggestion.MetronUniverseId);
        Assert.Equal("33", suggestion.VerseDbUniverseId);
        Assert.Equal(2, suggestion.IssueCount);
        Assert.Equal(series.Id, Assert.Single(suggestion.Series).SeriesId);
        Assert.Equal(2, suggestion.Series[0].IssueCount);
        Assert.Empty(context.Continuities);
        Assert.Empty(context.ContinuityMemberships);
    }

    [Fact]
    public void GetSuggestions_OneCrossoverIssueDoesNotProposeAUniverseIdentityLink()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Crossover Special", 1);
        AddPair(context, issues[0]);

        Assert.Empty(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
    }

    [Fact]
    public void GetSuggestions_DoesNotUseSameNamesToConnectDifferentIds()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Series", 2);
        AddPair(context, issues[0], "21", "33", "Shared Name", "Shared Name");
        AddPair(context, issues[1], "22", "34", "Shared Name", "Shared Name");

        Assert.Empty(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
    }

    [Fact]
    public void Accept_StoresBothProviderIdentitiesAndAddsOnlySupportedSeries()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (series, issues) = SeedSeries(context, "Amazing Spider-Man", 2);
        AddPair(context, issues[0]);
        AddPair(context, issues[1]);
        var suggestion = Assert.Single(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));

        int continuityId = ContinuityUniverseLinkSuggestionResolver.Accept(context, suggestion);

        var continuity = context.Continuities.Single(c => c.Id == continuityId);
        Assert.Equal("Earth-616", continuity.Name);
        Assert.Equal("21", continuity.MetronId);
        Assert.Equal("21", ContinuityProviderIdentity.GetExternalId(context, continuityId, ComicProvider.Metron));
        Assert.Equal("33", ContinuityProviderIdentity.GetExternalId(context, continuityId, ComicProvider.VerseDB));
        Assert.Contains(context.ContinuityMemberships, membership => membership.ContinuityId == continuityId && membership.SeriesId == series.Id);
    }

    [Fact]
    public void GetSuggestions_SkipsPairAlreadyAssignedToDifferentContinuities()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Series", 2);
        AddPair(context, issues[0]);
        AddPair(context, issues[1]);
        var first = new Continuity { Name = "First", MetronId = "21", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        var second = new Continuity { Name = "Second", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        context.Continuities.AddRange(first, second);
        context.SaveChanges();
        Assert.True(ContinuityProviderIdentity.TryAttach(context, second, ComicProvider.VerseDB, "33"));

        Assert.Empty(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
    }

    [Fact]
    public void Dismiss_SuppressesOnlyTheExactUniverseIdPair()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Series", 2);
        AddPair(context, issues[0]);
        AddPair(context, issues[1]);

        ContinuityUniverseLinkSuggestionResolver.Dismiss(context, "21", "33");

        Assert.Empty(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
        Assert.Single(context.ContinuityUniverseLinkDismissals);
    }

    [Fact]
    public void GetSuggestions_IncludesProviderIssueIdsAndVerseDbStoryArcEvidence()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Series", 2);
        AddPair(context, issues[0]);
        AddPair(context, issues[1]);
        context.ComicMetadataExternalIds.AddRange(
            new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = issues[0].Id, Provider = ComicProvider.Metron, ExternalId = "101" },
            new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = issues[0].Id, Provider = ComicProvider.VerseDB, ExternalId = "201" });
        context.IssueProviderStoryArcEvidence.Add(new IssueProviderStoryArcEvidence
        {
            IssueId = issues[0].Id, Provider = ComicProvider.VerseDB, ExternalStoryArcId = "301", Name = "Secret Wars",
        });
        context.SaveChanges();

        var suggestion = Assert.Single(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
        var firstIssue = suggestion.Issues.Single(issue => issue.IssueId == issues[0].Id);
        Assert.Equal("101", firstIssue.MetronIssueId);
        Assert.Equal("201", firstIssue.VerseDbIssueId);
        var arc = Assert.Single(firstIssue.VerseDbStoryArcs);
        Assert.Equal("301", arc.ExternalId);
        Assert.Equal("Secret Wars", arc.Name);
    }
}
