using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class IssueProviderEvidenceSyncTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_provider_evidence_{Guid.NewGuid():N}.db");
    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public IssueProviderEvidenceSyncTests()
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
    public void Sync_ReplacesStaleUniverseAndStoryArcEvidenceForProvider()
    {
        using var context = new PaperbunkrDbContext(Options);
        var series = new Series { Name = "Series" };
        var issue = new Issue { Number = "1" };
        series.Issues.Add(issue);
        context.Series.Add(series);
        context.SaveChanges();

        IssueUniverseEvidenceSync.SyncFromIssueDetails(context, issue.Id, ComicProvider.VerseDB,
            new[] { new ComicVineIdName(33, "Earth"), new ComicVineIdName(34, "Earth-2") });
        IssueProviderStoryArcEvidenceSync.SyncFromIssueDetails(context, issue.Id, ComicProvider.VerseDB,
            new[] { new ComicVineIdName(77, "Secret Wars") });

        IssueUniverseEvidenceSync.SyncFromIssueDetails(context, issue.Id, ComicProvider.VerseDB,
            new[] { new ComicVineIdName(34, "Earth-2 revised") });
        IssueProviderStoryArcEvidenceSync.SyncFromIssueDetails(context, issue.Id, ComicProvider.VerseDB,
            Array.Empty<ComicVineIdName>());

        var universe = Assert.Single(context.IssueUniverseEvidence);
        Assert.Equal("34", universe.ExternalUniverseId);
        Assert.Equal("Earth-2 revised", universe.Name);
        Assert.Empty(context.IssueProviderStoryArcEvidence);
    }
}
