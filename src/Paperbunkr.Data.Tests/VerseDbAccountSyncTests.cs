using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class VerseDbAccountSyncTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_versedb_sync_{Guid.NewGuid():N}.db");

    private DbContextOptions<PaperbunkrDbContext> Options =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;

    public VerseDbAccountSyncTests()
    {
        using var context = new PaperbunkrDbContext(Options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    private sealed class FakeApi : IVerseDbAccountApi
    {
        public List<(int IssueId, DateOnly? ReadAt)> Reads { get; } = new();
        public List<(int IssueId, float? Rating, Guid Key)> Copies { get; } = new();
        public List<(int IssueId, long CopyId, float Rating)> RatingUpdates { get; } = new();
        public List<int> Wishlist { get; } = new();
        public Func<int, DateOnly?, HttpStatusCode> ReadStatus { get; set; } = (_, _) => HttpStatusCode.Created;
        public HttpStatusCode CopyStatus { get; set; } = HttpStatusCode.Created;
        public HttpStatusCode WishlistStatus { get; set; } = HttpStatusCode.Created;
        public List<VerseDbReadStatusEntry> RemoteReads { get; } = new();
        public List<VerseDbCopyEntry> RemoteCopies { get; } = new();
        public long NextCopyId { get; set; } = 7000;

        private static VerseDbWriteResult Result(HttpStatusCode status, JsonObject? body = null) => new(status, null, body, null);

        public Task<VerseDbWriteResult> MarkReadAsync(int issueId, DateOnly? readAt, int? variantId, CancellationToken cancellationToken)
        {
            Reads.Add((issueId, readAt));
            return Task.FromResult(Result(ReadStatus(issueId, readAt)));
        }

        public Task<VerseDbWriteResult> AddCopyAsync(int issueId, float? personalRating, int? variantId, Guid idempotencyKey, CancellationToken cancellationToken)
        {
            Copies.Add((issueId, personalRating, idempotencyKey));
            var body = new JsonObject { ["data"] = new JsonObject { ["id"] = NextCopyId++ } };
            return Task.FromResult(Result(CopyStatus, CopyStatus == HttpStatusCode.Created ? body : null));
        }

        public Task<VerseDbWriteResult> UpdateCopyRatingAsync(int issueId, long copyId, float personalRating, CancellationToken cancellationToken)
        {
            RatingUpdates.Add((issueId, copyId, personalRating));
            return Task.FromResult(Result(HttpStatusCode.OK));
        }

        public Task<VerseDbWriteResult> AddToWishListAsync(int issueId, int? variantId, CancellationToken cancellationToken)
        {
            Wishlist.Add(issueId);
            return Task.FromResult(Result(WishlistStatus));
        }

        public Task<VerseDbPage<VerseDbReadStatusEntry>> ListReadStatusAsync(int page, CancellationToken cancellationToken) =>
            Task.FromResult(new VerseDbPage<VerseDbReadStatusEntry>(page == 1 ? RemoteReads : new List<VerseDbReadStatusEntry>(), false, Result(HttpStatusCode.OK)));

        public Task<VerseDbPage<VerseDbCopyEntry>> ListCollectionAsync(int page, CancellationToken cancellationToken) =>
            Task.FromResult(new VerseDbPage<VerseDbCopyEntry>(page == 1 ? RemoteCopies : new List<VerseDbCopyEntry>(), false, Result(HttpStatusCode.OK)));
    }

    private void Settings(bool enabled = true, bool reading = true, bool collection = false, bool wishlist = false)
    {
        using var context = new PaperbunkrDbContext(Options);
        var settings = context.GetOrCreateAppSettings();
        settings.VerseDbSyncEnabled = enabled;
        settings.VerseDbSyncReading = reading;
        settings.VerseDbSyncCollection = collection;
        settings.VerseDbSyncWishList = wishlist;
        context.SaveChanges();
    }

    private int Seed(int verseDbId, bool read = true, bool placeholder = false, float? rating = null, DateTime? finishedAt = null, bool linked = true)
    {
        using var context = new PaperbunkrDbContext(Options);
        var series = new Series { Name = "Series " + verseDbId };
        var issue = new Issue
        {
            Number = verseDbId.ToString(),
            FilePath = placeholder ? null : $"C:\\comics\\{verseDbId}.cbz",
            IsPlaceholder = placeholder,
            PageCount = 20,
            LastPageRead = read ? 19 : 0,
            Rating = rating,
        };
        series.Issues.Add(issue);
        context.Series.Add(series);
        context.SaveChanges();
        if (linked)
        {
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Issue, EntityId = issue.Id, Provider = ComicProvider.VerseDB, ExternalId = verseDbId.ToString(),
            });
        }

        if (finishedAt is { } at)
        {
            context.ReadingEvents.Add(new ReadingEvent { ItemType = ReadingItemType.Comic, ItemId = issue.Id, Kind = ReadingEventKind.Finished, TimestampUtc = at });
        }

        context.SaveChanges();
        return issue.Id;
    }

    private VerseDbAccountSync Sync(FakeApi api, DateTime? now = null) =>
        new(() => new PaperbunkrDbContext(Options), api, () => now ?? new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task SwitchedOff_DoesNothing()
    {
        Settings(enabled: false);
        Seed(101);
        var api = new FakeApi();

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.True(report.SwitchedOff);
        Assert.Empty(api.Reads);
    }

    [Fact]
    public async Task Reading_SendsEligibleReadsWithTheirDate_AndNeverRepeats()
    {
        Settings();
        Seed(101, finishedAt: new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc));
        Seed(102);
        Seed(103, read: false);
        Seed(104, placeholder: true);
        Seed(105, linked: false);
        var api = new FakeApi();

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(2, report.ReadsSent);
        Assert.Contains(api.Reads, r => r.IssueId == 101 && r.ReadAt == new DateOnly(2026, 12, 1));
        Assert.Contains(api.Reads, r => r.IssueId == 102 && r.ReadAt is null);
        Assert.DoesNotContain(api.Reads, r => r.IssueId is 103 or 104 or 105);

        var second = await Sync(new FakeApi()).RunAsync(CancellationToken.None);
        Assert.Equal(0, second.ReadsSent);
    }

    [Fact]
    public async Task Reading_ClampsAFutureDate_AndRetriesUndatedWhenRejected()
    {
        Settings();
        Seed(101, finishedAt: new DateTime(2027, 1, 5, 8, 0, 0, DateTimeKind.Utc));
        var api = new FakeApi { ReadStatus = (_, date) => date is null ? HttpStatusCode.Created : HttpStatusCode.UnprocessableEntity };

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 12, 19), api.Reads[0].ReadAt);
        Assert.Null(api.Reads[1].ReadAt);
        Assert.Equal(1, report.ReadsSent);
    }

    [Fact]
    public async Task Reading_StopsAtTheWriteBudget_AndResumesNextRun()
    {
        Settings();
        for (int id = 1; id <= 130; id++) Seed(1000 + id);
        var api = new FakeApi();

        var first = await Sync(api).RunAsync(CancellationToken.None);
        Assert.Equal(VerseDbAccountSync.WriteBudget, first.ReadsSent);

        var second = await Sync(api).RunAsync(CancellationToken.None);
        Assert.Equal(10, second.ReadsSent);
        Assert.Equal(130, api.Reads.Select(r => r.IssueId).Distinct().Count());
    }

    [Fact]
    public async Task Reading_ForbiddenReportsTheScopeAndLetsOtherAreasRun()
    {
        Settings(collection: true);
        Seed(101);
        var api = new FakeApi { ReadStatus = (_, _) => HttpStatusCode.Forbidden };

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Contains("write:read-status", report.MissingScopes);
        Assert.Equal(0, report.ReadsSent);
        Assert.Single(api.Copies);
    }

    [Fact]
    public async Task RateLimitOrUnauthorized_StopsTheRun()
    {
        Settings();
        Seed(101);
        Seed(102);
        var limited = new FakeApi { ReadStatus = (_, _) => HttpStatusCode.TooManyRequests };
        var report = await Sync(limited).RunAsync(CancellationToken.None);
        Assert.True(report.RateLimited);
        Assert.Single(limited.Reads);

        var unauthorized = new FakeApi { ReadStatus = (_, _) => HttpStatusCode.Unauthorized };
        var failed = await Sync(unauthorized).RunAsync(CancellationToken.None);
        Assert.True(failed.Unauthorized);
        Assert.True(failed.Failed);
    }

    [Fact]
    public async Task Reading_RejectedIssueIsRememberedAndNotRetried()
    {
        Settings();
        Seed(101);
        var api = new FakeApi { ReadStatus = (_, _) => HttpStatusCode.NotFound };

        var report = await Sync(api).RunAsync(CancellationToken.None);
        Assert.Equal(1, report.Rejected);

        var again = new FakeApi();
        await Sync(again).RunAsync(CancellationToken.None);
        Assert.Empty(again.Reads);
    }

    [Fact]
    public async Task Collection_AddsMissingCopiesWithRoundedRating_AndAdoptsExistingOnes()
    {
        Settings(reading: false, collection: true);
        int fresh = Seed(201, rating: 3.7f);
        Seed(202);
        var api = new FakeApi();
        api.RemoteCopies.Add(new VerseDbCopyEntry(900, 202, null, 4f));

        var report = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(1, report.CopiesAdded);
        var added = Assert.Single(api.Copies);
        Assert.Equal(201, added.IssueId);
        Assert.Equal(3.5f, added.Rating);
        Assert.Equal(VerseDbAccountSync.CopyKey(fresh), added.Key);

        using var context = new PaperbunkrDbContext(Options);
        Assert.Equal(2, context.AccountSyncLinks.Count(l => l.Kind == AccountSyncKind.CollectionCopy && l.State == AccountSyncState.Synced));
        Assert.Contains(context.AccountSyncLinks, l => l.RemoteId == "900");
    }

    [Fact]
    public async Task Collection_PushesAChangedRatingOnce_AndNeverSendsOneWithoutCollection()
    {
        Settings(reading: false, collection: true);
        int id = Seed(201, rating: 3f);
        var api = new FakeApi();
        await Sync(api).RunAsync(CancellationToken.None);

        using (var context = new PaperbunkrDbContext(Options))
        {
            context.Issues.Single(i => i.Id == id).Rating = 4.4f;
            context.SaveChanges();
        }

        var second = await Sync(api).RunAsync(CancellationToken.None);
        Assert.Equal(1, second.RatingsUpdated);
        Assert.Equal(4.5f, Assert.Single(api.RatingUpdates).Rating);

        var third = await Sync(api).RunAsync(CancellationToken.None);
        Assert.Equal(0, third.RatingsUpdated);

        Settings(reading: true, collection: false);
        var readOnly = new FakeApi();
        await Sync(readOnly).RunAsync(CancellationToken.None);
        Assert.Empty(readOnly.Copies);
        Assert.Empty(readOnly.RatingUpdates);
    }

    [Fact]
    public async Task WishList_PushesOpenVerseDbWantedItemsOnce()
    {
        Settings(reading: false, wishlist: true);
        using (var context = new PaperbunkrDbContext(Options))
        {
            var series = new WatchedSeries { Provider = ComicProvider.VerseDB, ExternalVolumeId = 5 };
            context.WatchedSeries.Add(series);
            context.SaveChanges();
            context.WantedIssues.Add(new WantedIssue { WatchedSeriesId = series.Id, Provider = ComicProvider.VerseDB, ExternalIssueId = 777, Status = WantedIssueStatus.Wanted });
            context.WantedIssues.Add(new WantedIssue { WatchedSeriesId = series.Id, Provider = ComicProvider.Metron, ExternalIssueId = 888, Status = WantedIssueStatus.Wanted });
            context.SaveChanges();
        }

        var api = new FakeApi();
        var first = await Sync(api).RunAsync(CancellationToken.None);
        var second = await Sync(api).RunAsync(CancellationToken.None);

        Assert.Equal(1, first.WishListAdded);
        Assert.Equal(0, second.WishListAdded);
        Assert.Equal(new[] { 777 }, api.Wishlist);
    }

    [Fact]
    public async Task Import_MarksReadWithDate_NeverUnreads_AndFillsOnlyEmptyRatings()
    {
        int unread = Seed(301, read: false);
        int alreadyRead = Seed(302, rating: 2f);
        int undated = Seed(303, read: false);
        var api = new FakeApi();
        api.RemoteReads.Add(new VerseDbReadStatusEntry(301, null, new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc)));
        api.RemoteReads.Add(new VerseDbReadStatusEntry(302, null, new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc)));
        api.RemoteReads.Add(new VerseDbReadStatusEntry(303, null, null));
        api.RemoteReads.Add(new VerseDbReadStatusEntry(9999, null, null));
        api.RemoteCopies.Add(new VerseDbCopyEntry(1, 301, null, 4.5f));
        api.RemoteCopies.Add(new VerseDbCopyEntry(2, 302, null, 5f));

        var report = await Sync(api).ImportAsync(CancellationToken.None);

        Assert.Equal(2, report.ReadsImported);
        Assert.Equal(1, report.RatingsImported);
        using var context = new PaperbunkrDbContext(Options);
        Assert.True(context.Issues.Single(i => i.Id == unread).HasBeenRead());
        Assert.True(context.Issues.Single(i => i.Id == undated).HasBeenRead());
        Assert.Equal(2f, context.Issues.Single(i => i.Id == alreadyRead).Rating);
        Assert.Equal(4.5f, context.Issues.Single(i => i.Id == unread).Rating);
        var events = context.ReadingEvents.Where(e => e.Kind == ReadingEventKind.Finished).ToList();
        var dated = Assert.Single(events);
        Assert.Equal(unread, dated.ItemId);
        Assert.Equal(new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc), dated.TimestampUtc);
    }

    [Fact]
    public async Task Import_DoesNotEchoPulledReadsBackToVerseDb()
    {
        Settings();
        Seed(301, read: false);
        var api = new FakeApi();
        api.RemoteReads.Add(new VerseDbReadStatusEntry(301, null, new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc)));
        await Sync(api).ImportAsync(CancellationToken.None);

        var push = new FakeApi();
        await Sync(push).RunAsync(CancellationToken.None);

        Assert.Empty(push.Reads);
    }
}
