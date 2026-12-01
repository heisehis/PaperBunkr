using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class RemoteRowIsolationTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_isolation_{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<PaperbunkrDbContext> _options;
    private int _sourceId, _localSeriesId, _remoteSeriesId, _localIssueId, _remoteIssueId;

    public RemoteRowIsolationTests()
    {
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = Create(includeRemote: true);
        context.Database.EnsureCreated();

        var source = new RemoteSource { InstanceId = "host-1", DisplayName = "Den PC", Host = "h", CertFingerprint = "x" };
        context.RemoteSources.Add(source);
        context.SaveChanges();
        _sourceId = source.Id;

        var local = new Series { Name = "Saga" };
        var remote = new Series { Name = "Saga", RemoteSourceId = source.Id, RemoteSeriesId = 5 };
        context.Series.AddRange(local, remote);
        context.SaveChanges();
        (_localSeriesId, _remoteSeriesId) = (local.Id, remote.Id);

        var localIssue = new Issue { SeriesId = local.Id, Number = "1", FilePath = @"C:\a.cbz" };
        var remoteIssue = new Issue { SeriesId = remote.Id, Number = "1", RemoteSourceId = source.Id, RemoteIssueId = 50 };
        context.Issues.AddRange(localIssue, remoteIssue);
        context.SaveChanges();
        (_localIssueId, _remoteIssueId) = (localIssue.Id, remoteIssue.Id);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { if (File.Exists(_dbPath)) File.Delete(_dbPath); } catch (IOException) { }
    }

    private PaperbunkrDbContext Create(bool includeRemote = false) => new(_options) { IncludeRemote = includeRemote };

    [Fact]
    public void DefaultContext_SeesOnlyLocalRows()
    {
        using var context = Create();

        Assert.Equal(new[] { _localIssueId }, context.Issues.Select(i => i.Id).ToList());
        Assert.Equal(new[] { _localSeriesId }, context.Series.Select(s => s.Id).ToList());
        Assert.Equal(1, context.Issues.Count());
        Assert.False(context.Series.Any(s => s.Id == _remoteSeriesId));
    }

    [Fact]
    public void IncludeRemoteContext_SeesBoth()
    {
        using var context = Create(includeRemote: true);

        Assert.Equal(2, context.Issues.Count());
        Assert.Equal(2, context.Series.Count());
    }

    [Fact]
    public void NavigationCollections_DoNotLeakRemoteRows()
    {
        using var context = Create();

        var series = context.Series.Include(s => s.Issues).Single();

        Assert.Equal(new[] { _localIssueId }, series.Issues.Select(i => i.Id));
    }

    [Fact]
    public void NameBasedSeriesLookup_NeverResolvesToTheRemoteSeries()
    {
        using var context = Create();

        var match = context.Series.FirstOrDefault(s => s.Name.ToLower() == "saga");

        Assert.Equal(_localSeriesId, match!.Id);
    }

    [Fact]
    public void Find_OfARemoteRow_ReflectsTheFilterOrIsHarmless()
    {
        using var context = Create();

        Assert.Null(context.Issues.Find(_remoteIssueId));
        Assert.Null(context.Series.Find(_remoteSeriesId));
    }

    [Fact]
    public void SeriesReassignment_ToANameThatOnlyExistsRemotely_CreatesALocalSeries_NotAttachToRemote()
    {
        int reassignedIssueId;
        using (var context = Create())
        {
            var other = new Series { Name = "Elsewhere" };
            context.Series.Add(other);
            context.SaveChanges();
            var issue = new Issue { SeriesId = other.Id, Number = "9", FilePath = @"C:\z.cbz" };
            context.Issues.Add(issue);
            context.SaveChanges();
            reassignedIssueId = issue.Id;
        }
        using (var seed = Create(includeRemote: true))
        {
            seed.Series.Add(new Series { Name = "Remote Only", RemoteSourceId = _sourceId, RemoteSeriesId = 99 });
            seed.SaveChanges();
        }

        using (var context = Create())
        {
            var proposal = new MetadataProposal { IssueId = reassignedIssueId, ProposedValue = "Remote Only" };
            SeriesReassignmentResolver.Apply(context, proposal);
        }

        using var check = Create(includeRemote: true);
        var moved = check.Issues.Single(i => i.Id == reassignedIssueId);
        var target = check.Series.Single(s => s.Id == moved.SeriesId);
        Assert.Null(target.RemoteSourceId);
        Assert.Equal("Remote Only", target.Name);
    }

    [Fact]
    public void RemovingTheSource_LeavesLocalDataUntouched_AndClearsTheMirror()
    {
        using (var context = Create(includeRemote: true))
        {
            context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = ON;");
            context.RemoteSources.Remove(context.RemoteSources.Single(s => s.Id == _sourceId));
            context.SaveChanges();
        }

        using var check = Create(includeRemote: true);
        Assert.Equal(new[] { _localIssueId }, check.Issues.Select(i => i.Id).ToList());
        Assert.Equal(new[] { _localSeriesId }, check.Series.Select(s => s.Id).ToList());
    }

    [Fact]
    public void MirrorRows_NeverCarryALocalFilePath()
    {
        using var context = Create(includeRemote: true);

        Assert.All(context.Issues.Where(i => i.RemoteSourceId != null).ToList(), i => Assert.Null(i.FilePath));
    }

    [Fact]
    public void OptInSites_AreExplicit_AndMatchTheAllowlist()
    {
        string root = FindSrcRoot();
        var optIns = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains("Tests"))
            .Where(f =>
            {
                string text = File.ReadAllText(f);
                return text.Contains("includeRemote: true") || text.Contains("IncludeRemote = true") || text.Contains("IgnoreQueryFilters");
            })
            .Select(f => Path.GetFileName(f))
            .OrderBy(n => n)
            .ToList();

        var allowed = new[]
        {
            "PaperbunkrDb.cs",
            "LibraryScreenViewModel.cs", "DetailScreenViewModel.cs", "MangaDetailScreenViewModel.cs", "ReaderScreenViewModel.cs", "ReaderScreenViewModel.Profiles.cs", "ReaderScreenViewModel.ImageQuality.cs", "ReaderScreenViewModel.Notes.cs", "ReaderScreenViewModel.Clips.cs",
            "RemoteMirrorSync.cs", "RemoteRelinkReconciler.cs",
            "InsightsResolver.cs", "StatsResolver.cs",
            "RecapResolver.cs", "MilestoneResolver.cs",
            "ReadingHistoryResolver.cs", "ReadingEventRecorder.cs",
            "MainViewModel.cs",
            "LibraryScreenViewModel.DataTransfer.cs", "LibraryScreenViewModel.SelectionActions.cs",
        }.OrderBy(n => n).ToList();
        var unexpected = optIns.Except(allowed).ToList();

        Assert.True(unexpected.Count == 0, "New remote opt-in site(s) need review and an allowlist entry: " + string.Join(", ", unexpected));
    }

    private static string FindSrcRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Paperbunkr.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return Path.Combine(dir ?? throw new InvalidOperationException("Paperbunkr.sln not found above the test output"), "src");
    }
}
