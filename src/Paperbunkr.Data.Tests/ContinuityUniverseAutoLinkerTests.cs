using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class ContinuityUniverseAutoLinkerTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_autolink_{Guid.NewGuid():N}.db");

    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public ContinuityUniverseAutoLinkerTests()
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

    private static void AddPair(PaperbunkrDbContext context, Issue issue, string metronId = "21", string verseDbId = "33")
    {
        context.IssueUniverseEvidence.AddRange(
            new IssueUniverseEvidence { IssueId = issue.Id, Provider = ComicProvider.Metron, ExternalUniverseId = metronId, Name = "Earth-616" },
            new IssueUniverseEvidence { IssueId = issue.Id, Provider = ComicProvider.VerseDB, ExternalUniverseId = verseDbId, Name = "Marvel Universe" });
        context.SaveChanges();
    }

    [Fact]
    public void ThreeAgreeingIssues_LinkAutomatically_AndRecordTheLink()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (series, issues) = SeedSeries(context, "Amazing Spider-Man", 3);
        foreach (var issue in issues) AddPair(context, issue);

        var created = Assert.Single(ContinuityUniverseAutoLinker.Run(context));

        Assert.Equal("21", created.MetronUniverseId);
        Assert.Equal("33", created.VerseDbUniverseId);
        Assert.True(created.CreatedContinuity);
        Assert.False(created.NeedsReview);
        Assert.Equal(series.Id.ToString(), created.AddedSeriesIds);
        Assert.Equal(created.ContinuityId, ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, "33"));
        Assert.Equal(created.ContinuityId, ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.Metron, "21"));
        Assert.Contains(context.ContinuityMemberships, m => m.ContinuityId == created.ContinuityId && m.SeriesId == series.Id);
    }

    [Fact]
    public void TwoIssues_StayASuggestion()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Amazing Spider-Man", 2);
        foreach (var issue in issues) AddPair(context, issue);

        Assert.Empty(ContinuityUniverseAutoLinker.Run(context));
        Assert.Single(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
    }

    [Fact]
    public void AUniversePairedWithTwoOthers_IsNotLinkedAutomatically()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Amazing Spider-Man", 4);
        foreach (var issue in issues.Take(3)) AddPair(context, issue);
        AddPair(context, issues[3], metronId: "22", verseDbId: "33");

        Assert.Empty(ContinuityUniverseAutoLinker.Run(context));
        Assert.Empty(context.ContinuityUniverseAutoLinks);
    }

    [Fact]
    public void DismissedPair_IsNeverLinkedAutomatically()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Amazing Spider-Man", 3);
        foreach (var issue in issues) AddPair(context, issue);
        ContinuityUniverseLinkSuggestionResolver.Dismiss(context, "21", "33");

        Assert.Empty(ContinuityUniverseAutoLinker.Run(context));
    }

    [Fact]
    public void RunningTwice_DoesNotDuplicateTheLink()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Amazing Spider-Man", 3);
        foreach (var issue in issues) AddPair(context, issue);

        Assert.Single(ContinuityUniverseAutoLinker.Run(context));
        Assert.Empty(ContinuityUniverseAutoLinker.Run(context));
        Assert.Single(context.ContinuityUniverseAutoLinks);
    }

    [Fact]
    public void Undo_RemovesTheLinkTheMembershipAndTheContinuityItCreated_AndDismissesThePair()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (series, issues) = SeedSeries(context, "Amazing Spider-Man", 3);
        foreach (var issue in issues) AddPair(context, issue);
        var link = ContinuityUniverseAutoLinker.Run(context).Single();

        ContinuityUniverseAutoLinker.Undo(context, link.Id);

        Assert.Empty(context.ContinuityUniverseAutoLinks);
        Assert.Empty(context.ContinuityMemberships.Where(m => m.SeriesId == series.Id));
        Assert.Empty(context.Continuities);
        Assert.Null(ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, "33"));
        Assert.Single(context.ContinuityUniverseLinkDismissals);
        Assert.Empty(ContinuityUniverseAutoLinker.Run(context));
    }

    [Fact]
    public void Undo_KeepsAContinuityThatExistedBeforeTheLink()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (series, issues) = SeedSeries(context, "Amazing Spider-Man", 3);
        foreach (var issue in issues) AddPair(context, issue);
        var continuity = new Continuity { Name = "Marvel", MetronId = "21", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        context.Continuities.Add(continuity);
        context.SaveChanges();

        var link = ContinuityUniverseAutoLinker.Run(context).Single();
        Assert.False(link.CreatedContinuity);

        ContinuityUniverseAutoLinker.Undo(context, link.Id);

        Assert.Single(context.Continuities);
        Assert.Null(ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, "33"));
        Assert.DoesNotContain(context.ContinuityMemberships, m => m.SeriesId == series.Id);
    }

    [Fact]
    public void EvidenceFallingBelowTheThreshold_FlagsTheLinkWithoutRemovingIt()
    {
        using var context = new PaperbunkrDbContext(Options);
        var (_, issues) = SeedSeries(context, "Amazing Spider-Man", 3);
        foreach (var issue in issues) AddPair(context, issue);
        var link = ContinuityUniverseAutoLinker.Run(context).Single();

        context.IssueUniverseEvidence.RemoveRange(context.IssueUniverseEvidence.Where(e => e.IssueId == issues[2].Id));
        context.SaveChanges();
        ContinuityUniverseAutoLinker.Run(context);

        var reloaded = context.ContinuityUniverseAutoLinks.AsNoTracking().Single(l => l.Id == link.Id);
        Assert.True(reloaded.NeedsReview);
        Assert.Equal(2, reloaded.IssueCount);
        Assert.NotNull(ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.VerseDB, "33"));
    }
}
