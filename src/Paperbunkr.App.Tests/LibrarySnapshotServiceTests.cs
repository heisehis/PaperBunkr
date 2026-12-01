using System;
using System.Linq;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class LibrarySnapshotServiceTests : IDisposable
{
    private readonly string? _originalOverride;
    private readonly string _dbPath;

    public LibrarySnapshotServiceTests()
    {
        _originalOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_libsnap_svc_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        using var ctx = PaperbunkrDb.CreateContext();
        ctx.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private static Series SeedSeries(PaperbunkrDbContext ctx)
    {
        var s = new Series { Name = "S" };
        ctx.Series.Add(s);
        ctx.SaveChanges();
        return s;
    }

    private static Issue SeedIssue(PaperbunkrDbContext ctx, int seriesId, int pageCount, int lastPageRead, int? remoteSourceId = null)
    {
        var i = new Issue { SeriesId = seriesId, PageCount = pageCount, LastPageRead = lastPageRead, RemoteSourceId = remoteSourceId };
        ctx.Issues.Add(i);
        ctx.SaveChanges();
        return i;
    }

    [Fact]
    public void Capture_CountsBooks_AndUnstartedBooksAsBacklog()
    {
        using (var ctx = PaperbunkrDb.CreateContext())
        {
            ctx.Books.AddRange(
                new Book { Title = "Unread", FilePath = "a.epub", Format = BookFormat.Epub, AddedTime = DateTime.UtcNow },
                new Book { Title = "Wanted", FilePath = "b.epub", Format = BookFormat.Epub, AddedTime = DateTime.UtcNow, Status = BookReadingStatus.WantToRead },
                new Book { Title = "Started", FilePath = "c.epub", Format = BookFormat.Epub, AddedTime = DateTime.UtcNow, Status = BookReadingStatus.Reading, LastProgressionFraction = 0.3 },
                new Book { Title = "Done", FilePath = "d.epub", Format = BookFormat.Epub, AddedTime = DateTime.UtcNow, Status = BookReadingStatus.Finished, LastProgressionFraction = 1 });
            ctx.SaveChanges();
        }

        using var context = PaperbunkrDb.CreateContext();
        new LibrarySnapshotService().Capture(context);

        var row = context.LibrarySnapshots.Single();
        Assert.Equal(4, row.TotalOwnedBooks);
        Assert.Equal(2, row.BacklogBooks);
    }

    [Fact]
    public void Capture_OnEmptyLibrary_WritesAZeroedRow_WithoutThrowing()
    {
        using var ctx = PaperbunkrDb.CreateContext();
        var (total, backlog) = new LibrarySnapshotService().Capture(ctx);

        Assert.Equal(0, total);
        Assert.Equal(0, backlog);
        Assert.Single(ctx.LibrarySnapshots);
    }

    [Fact]
    public void Capture_CountsUnreadIssuesAsBacklog_ExcludesInProgressAndFinished()
    {
        using var ctx = PaperbunkrDb.CreateContext();
        var s = SeedSeries(ctx);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 0);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 10);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 19);

        var (total, backlog) = new LibrarySnapshotService().Capture(ctx);

        Assert.Equal(3, total);
        Assert.Equal(1, backlog);
    }

    [Fact]
    public void Capture_ExcludesRemoteIssues_FromBothTotalsAndBacklog()
    {
        using var ctx = PaperbunkrDb.CreateContext();
        var source = new RemoteSource { InstanceId = "h", DisplayName = "Remote", Host = "h", CertFingerprint = "x" };
        ctx.RemoteSources.Add(source);
        ctx.SaveChanges();

        var s = SeedSeries(ctx);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 0);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 0, remoteSourceId: source.Id);

        var (total, backlog) = new LibrarySnapshotService().Capture(ctx);

        Assert.Equal(1, total);
        Assert.Equal(1, backlog);
    }

    [Fact]
    public void Capture_TwiceInOneDay_UpsertsRatherThanDuplicating()
    {
        using var ctx = PaperbunkrDb.CreateContext();
        var s = SeedSeries(ctx);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 0);

        var service = new LibrarySnapshotService();
        service.Capture(ctx);
        SeedIssue(ctx, s.Id, pageCount: 20, lastPageRead: 0);
        var (total, backlog) = service.Capture(ctx);

        Assert.Single(ctx.LibrarySnapshots);
        Assert.Equal(2, total);
        Assert.Equal(2, backlog);
        Assert.Equal(2, ctx.LibrarySnapshots.Single().BacklogComics);
    }
}
