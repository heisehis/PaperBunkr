using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Opds;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class OpdsDownloadQueueTests : IDisposable
{
    private static readonly Uri Feed = new("https://comics.example/opds");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"paperbunkr_opdsq_{Guid.NewGuid():N}");
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_opdsq_{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<PaperbunkrDbContext> _options;
    private readonly List<TimeSpan> _delays = new();
    private DateTime _now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    public OpdsDownloadQueueTests()
    {
        Directory.CreateDirectory(_dir);
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_options);
        context.Database.EnsureCreated();
        context.GetOrCreateAppSettings().OpdsComicDownloadFolder = Path.Combine(_dir, "Comics");
        context.GetOrCreateAppSettings().OpdsDownloadFolder = Path.Combine(_dir, "Books");
        context.SaveChanges();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dir, recursive: true);
            File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private PaperbunkrDbContext Db() => new(_options);

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Bytes(byte[] body, HttpStatusCode code = HttpStatusCode.OK) => new(code) { Content = new ByteArrayContent(body) };

    private static OpdsLink Acq(string type, string href) => new("http://opds-spec.org/acquisition", href, type, null);

    private static OpdsEntry Comic(int n, string? series = "Kilo Station") =>
        new($"urn:c:{n}", $"Kilo Station {n}", ["A. Writer"], "Summary", series, n, ["Sci-Fi"], "en", null,
            [Acq("application/vnd.comicbook+zip", $"https://comics.example/get/{n}")]);

    private OpdsCatalog Catalog() => new OpdsCatalogStore(() => Db()).Save(null, "Home", Feed.ToString(), null, null);

    private int? AddIssue(string path)
    {
        using var db = Db();
        var issue = new Issue { Series = new Series { Name = $"S{Guid.NewGuid():N}" }, FilePath = path };
        db.Issues.Add(issue);
        db.SaveChanges();
        return issue.Id;
    }

    private int? AddBook(string path)
    {
        using var db = Db();
        var book = new Book { Title = Path.GetFileNameWithoutExtension(path), FilePath = path };
        db.Books.Add(book);
        db.SaveChanges();
        return book.Id;
    }

    private (OpdsDownloadQueue Queue, Handler Handler, List<string> Imported) Build(Func<HttpRequestMessage, HttpResponseMessage> respond, Func<string, int?>? importComic = null)
    {
        var handler = new Handler(respond);
        var client = new OpdsClient(() => new HttpClient(handler));
        var imported = new List<string>();
        var downloads = new OpdsDownloadService(() => Db(), client,
            importFile: p => { imported.Add(p); return Task.FromResult(AddBook(p)); },
            importComic: p => { imported.Add(p); return Task.FromResult(importComic is null ? AddIssue(p) : importComic(p)); });
        var queue = new OpdsDownloadQueue(() => Db(), client, downloads,
            clock: () => _now,
            delay: (d, _) => { _delays.Add(d); _now += d; return Task.CompletedTask; },
            credentials: _ => null,
            useHeavyLane: false);
        return (queue, handler, imported);
    }

    [Fact]
    public async Task RunPending_DownloadsEveryJobInOrderAndImportsIt()
    {
        var (queue, handler, imported) = Build(r => Bytes(Encoding.UTF8.GetBytes(r.RequestUri!.AbsolutePath)));
        var catalog = Catalog();
        int first = queue.Enqueue(catalog, Comic(1))!.Value;
        int second = queue.Enqueue(catalog, Comic(2))!.Value;

        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Equal(["/get/1", "/get/2"], handler.Requests.Select(r => r.RequestUri!.AbsolutePath));
        var jobs = queue.List();
        Assert.All(jobs, j => Assert.Equal(OpdsDownloadJobStatus.Done, j.Status));
        Assert.Equal(Path.Combine(_dir, "Comics", "Kilo Station", "Kilo Station 1.cbz"), jobs.Single(j => j.Id == first).FilePath);
        Assert.Equal("/get/2", File.ReadAllText(jobs.Single(j => j.Id == second).FilePath!));
        Assert.Equal(2, imported.Count);
        Assert.Equal(2, Db().OpdsDownloads.Count());
        Assert.Empty(Directory.GetFiles(_dir, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public void Enqueue_SkipsDuplicatesPastDownloadsAndEntriesWithNothingReadable()
    {
        var (queue, _, _) = Build(_ => Bytes([1]));
        var catalog = Catalog();

        Assert.NotNull(queue.Enqueue(catalog, Comic(1)));
        Assert.Null(queue.Enqueue(catalog, Comic(1)));
        Assert.Null(queue.Enqueue(catalog, Comic(3) with { Links = [Acq("text/html", "https://comics.example/p")] }));
        using (var db = Db())
        {
            db.OpdsDownloads.Add(new OpdsDownload { CatalogId = catalog.Id, EntryId = "urn:c:2", Title = "x", FilePath = "x", DownloadedUtc = DateTime.UtcNow, IssueId = AddIssue("x") });
            db.SaveChanges();
        }

        Assert.Null(queue.Enqueue(catalog, Comic(2)));
        Assert.Single(queue.List());
    }

    [Fact]
    public void Enqueue_StoresAnEntrySnapshotThatReadsBack()
    {
        var (queue, _, _) = Build(_ => Bytes([1]));
        queue.Enqueue(Catalog(), Comic(7));

        var job = queue.List().Single();
        var entry = JsonSerializer.Deserialize<OpdsEntry>(job.EntryJson)!;
        Assert.Equal("urn:c:7", entry.Id);
        Assert.Equal("Kilo Station", entry.Series);
        Assert.Equal(7f, entry.SeriesIndex);
        Assert.Equal(["A. Writer"], entry.Authors);
        Assert.Single(entry.Acquisitions);
        Assert.Equal(OpdsTarget.Comics, job.Target);
    }

    [Fact]
    public async Task RunPending_ResumesAPartialFileWithARangeRequest()
    {
        byte[] whole = Enumerable.Range(0, 100).Select(i => (byte)i).ToArray();
        var (queue, handler, _) = Build(r => r.Headers.Range?.Ranges.Single().From is long from
            ? Bytes(whole[(int)from..], HttpStatusCode.PartialContent)
            : Bytes(whole));
        queue.Enqueue(Catalog(), Comic(1));
        string part = Path.Combine(_dir, "Comics", "Kilo Station", "Kilo Station 1.cbz.part");
        Directory.CreateDirectory(Path.GetDirectoryName(part)!);
        File.WriteAllBytes(part, whole[..40]);
        using (var db = Db())
        {
            db.OpdsDownloadJobs.Single().PartPath = part;
            db.SaveChanges();
        }

        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Equal(40, handler.Requests.Single().Headers.Range!.Ranges.Single().From);
        Assert.Equal(whole, File.ReadAllBytes(queue.List().Single().FilePath!));
    }

    [Fact]
    public async Task RunPending_StartsOverWhenTheServerIgnoresTheRange()
    {
        byte[] whole = Enumerable.Range(0, 100).Select(i => (byte)i).ToArray();
        var (queue, _, _) = Build(_ => Bytes(whole));
        queue.Enqueue(Catalog(), Comic(1));
        string part = Path.Combine(_dir, "partial.part");
        File.WriteAllBytes(part, whole[..40]);
        using (var db = Db())
        {
            db.OpdsDownloadJobs.Single().PartPath = part;
            db.SaveChanges();
        }

        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Equal(whole, File.ReadAllBytes(queue.List().Single().FilePath!));
    }

    [Fact]
    public async Task RunPending_RetriesThreeTimesWithBackoffThenFails()
    {
        var (queue, handler, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        queue.Enqueue(Catalog(), Comic(1));

        await queue.RunPendingAsync(CancellationToken.None);

        var job = queue.List().Single();
        Assert.Equal(OpdsDownloadJobStatus.Failed, job.Status);
        Assert.Equal(4, job.Attempts);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal(OpdsDownloadQueue.RetryDelays, _delays);
        Assert.NotNull(job.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task RunPending_FailsAtOnceOnAPermanentError(HttpStatusCode code)
    {
        var (queue, handler, _) = Build(_ => new HttpResponseMessage(code));
        queue.Enqueue(Catalog(), Comic(1));

        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Single(handler.Requests);
        Assert.Equal(OpdsDownloadJobStatus.Failed, queue.List().Single().Status);
        Assert.Empty(_delays);
    }

    [Fact]
    public async Task Retry_ReimportsAFileThatDownloadedButFailedToImportWithoutDownloadingAgain()
    {
        int calls = 0;
        var (queue, handler, _) = Build(_ => Bytes([1, 2, 3]), importComic: _ => ++calls == 1 ? throw new InvalidDataException("broken") : 42);
        int id = queue.Enqueue(Catalog(), Comic(1))!.Value;

        await queue.RunPendingAsync(CancellationToken.None);
        var failed = queue.List().Single();
        Assert.Equal(OpdsDownloadJobStatus.Failed, failed.Status);
        Assert.StartsWith("Downloaded, but", failed.Error);
        Assert.True(File.Exists(failed.FilePath));

        Assert.True(queue.Retry(id));
        await queue.RunPendingAsync(CancellationToken.None);

        var done = queue.List().Single();
        Assert.Equal(OpdsDownloadJobStatus.Done, done.Status);
        Assert.Equal(42, done.IssueId);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task PauseResumeAndCancelChangeQueuedJobs()
    {
        var (queue, handler, _) = Build(_ => Bytes([1]));
        var catalog = Catalog();
        int a = queue.Enqueue(catalog, Comic(1))!.Value;
        int b = queue.Enqueue(catalog, Comic(2))!.Value;
        string part = Path.Combine(_dir, "b.part");
        File.WriteAllBytes(part, [9]);
        using (var db = Db())
        {
            db.OpdsDownloadJobs.Single(j => j.Id == b).PartPath = part;
            db.SaveChanges();
        }

        Assert.True(queue.Pause(a));
        Assert.True(queue.Cancel(b));
        Assert.False(File.Exists(part));
        Assert.False(queue.Resume(b));

        await queue.RunPendingAsync(CancellationToken.None);
        Assert.Empty(handler.Requests);

        Assert.True(queue.Resume(a));
        await queue.RunPendingAsync(CancellationToken.None);
        Assert.Equal(OpdsDownloadJobStatus.Done, queue.List().Single(j => j.Id == a).Status);
        Assert.Equal(OpdsDownloadJobStatus.Cancelled, queue.List().Single(j => j.Id == b).Status);
        Assert.NotNull(queue.Enqueue(catalog, Comic(2)));
    }

    [Fact]
    public void ResetInterrupted_PutsRunningJobsBackInTheQueue()
    {
        var (queue, _, _) = Build(_ => Bytes([1]));
        queue.Enqueue(Catalog(), Comic(1));
        using (var db = Db())
        {
            db.OpdsDownloadJobs.Single().Status = OpdsDownloadJobStatus.Running;
            db.SaveChanges();
        }

        Assert.Equal(1, queue.ResetInterrupted());
        Assert.Equal(OpdsDownloadJobStatus.Queued, queue.List().Single().Status);
    }

    [Fact]
    public async Task EnqueueFeed_FollowsNextPagesAndStopsAtTheCap()
    {
        static string Page(int from, int to, string? next) => $"""
            <feed xmlns="http://www.w3.org/2005/Atom"><title>p</title>
            {(next is null ? "" : $"<link rel=\"next\" href=\"{next}\" type=\"application/atom+xml\"/>")}
            {string.Concat(Enumerable.Range(from, to - from + 1).Select(n => $"<entry><title>Issue {n}</title><id>urn:c:{n}</id><link rel=\"http://opds-spec.org/acquisition\" type=\"application/x-cbz\" href=\"/get/{n}\"/></entry>"))}
            <entry><title>Folder</title><id>urn:nav</id><link type="application/atom+xml" href="/opds/nav"/></entry>
            </feed>
            """;
        var (queue, handler, _) = Build(r => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(r.RequestUri!.AbsolutePath == "/opds/2" ? Page(4, 6, "/opds/2") : Page(1, 3, "/opds/2"), Encoding.UTF8, "application/atom+xml"),
        });
        var catalog = Catalog();

        Assert.Equal(6, await queue.EnqueueFeedAsync(catalog, new Uri("https://comics.example/opds/1")));
        Assert.Equal(["/opds/1", "/opds/2"], handler.Requests.Select(r => r.RequestUri!.AbsolutePath));

        using (var db = Db())
        {
            db.OpdsDownloadJobs.RemoveRange(db.OpdsDownloadJobs);
            db.SaveChanges();
        }

        Assert.Equal(4, await queue.EnqueueFeedAsync(catalog, new Uri("https://comics.example/opds/1"), cap: 4));
    }

    private sealed class StallingContent(byte[] first, TaskCompletionSource started) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new NotSupportedException();

        protected override bool TryComputeLength(out long length)
        {
            length = 1000;
            return true;
        }

        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new StallingStream(first, started));
    }

    private sealed class StallingStream(byte[] first, TaskCompletionSource started) : Stream
    {
        private bool _sent;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sent)
            {
                _sent = true;
                first.CopyTo(buffer);
                return first.Length;
            }

            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Pause_StopsARunningDownloadKeepsThePartAndResumeFinishesItWithARange()
    {
        byte[] whole = Enumerable.Range(0, 1000).Select(i => (byte)(i % 251)).ToArray();
        var stalled = new TaskCompletionSource();
        var (queue, handler, _) = Build(r => r.Headers.Range?.Ranges.Single().From is long from
            ? Bytes(whole[(int)from..], HttpStatusCode.PartialContent)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StallingContent(whole[..300], stalled) });
        int id = queue.Enqueue(Catalog(), Comic(1))!.Value;

        var run = queue.RunPendingAsync(CancellationToken.None);
        await stalled.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(queue.Pause(id));
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        var paused = queue.List().Single();
        Assert.Equal(OpdsDownloadJobStatus.Paused, paused.Status);
        Assert.Equal(300, new FileInfo(paused.PartPath!).Length);
        Assert.Equal(300, paused.BytesDone);

        Assert.True(queue.Resume(id));
        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Equal(300, handler.Requests[1].Headers.Range!.Ranges.Single().From);
        Assert.Equal(whole, File.ReadAllBytes(queue.List().Single().FilePath!));
    }

    [Fact]
    public async Task Start_RunsJobsInTheBackgroundAsTheyAreAdded()
    {
        var handler = new Handler(_ => Bytes([1, 2]));
        var client = new OpdsClient(() => new HttpClient(handler));
        var downloads = new OpdsDownloadService(() => Db(), client, importComic: p => Task.FromResult(AddIssue(p)));
        var queue = new OpdsDownloadQueue(() => Db(), client, downloads, credentials: _ => null, useHeavyLane: false);
        var catalog = Catalog();
        queue.Start();

        queue.Enqueue(catalog, Comic(1));
        await WaitUntil(() => queue.List().All(j => j.Status == OpdsDownloadJobStatus.Done));
        queue.Enqueue(catalog, Comic(2));
        await WaitUntil(() => queue.List().Count == 2 && queue.List().All(j => j.Status == OpdsDownloadJobStatus.Done));

        Assert.Equal(2, handler.Requests.Count);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the queue.");
            await Task.Delay(50);
        }
    }


    [Fact]
    public async Task RunPending_FinishesAPartFileThatIsAlreadyComplete()
    {
        var (queue, _, _) = Build(r => r.Headers.Range is not null ? Bytes([], HttpStatusCode.RequestedRangeNotSatisfiable) : Bytes([1, 2, 3]));
        var catalog = Catalog();
        int id = queue.Enqueue(catalog, Comic(1))!.Value;
        string part = Path.Combine(_dir, "done.cbz.part");
        File.WriteAllBytes(part, [1, 2, 3]);
        using (var db = Db())
        {
            db.OpdsDownloadJobs.Single(j => j.Id == id).PartPath = part;
            db.SaveChanges();
        }

        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Equal(OpdsDownloadJobStatus.Done, queue.List().Single().Status);
    }

    [Fact]
    public async Task Enqueue_AllowsADownloadAgainAfterTheComicLeftTheLibrary()
    {
        var (queue, _, _) = Build(_ => Bytes([1]));
        var catalog = Catalog();
        queue.Enqueue(catalog, Comic(1));
        await queue.RunPendingAsync(CancellationToken.None);
        Assert.Null(queue.Enqueue(catalog, Comic(1)));
        using (var db = Db())
        {
            db.Issues.RemoveRange(db.Issues);
            db.SaveChanges();
        }

        Assert.NotNull(queue.Enqueue(catalog, Comic(1)));
        await queue.RunPendingAsync(CancellationToken.None);

        Assert.Equal(OpdsDownloadJobStatus.Done, queue.List().Single().Status);
        Assert.Single(Db().Issues);
    }

    [Fact]
    public async Task RunPending_FailsAJobWhoseFileTheLibraryCannotRead()
    {
        var (queue, _, _) = Build(_ => Bytes([1]), importComic: _ => null);
        queue.Enqueue(Catalog(), Comic(1));

        await queue.RunPendingAsync(CancellationToken.None);

        var job = queue.List().Single();
        Assert.Equal(OpdsDownloadJobStatus.Failed, job.Status);
        Assert.Contains("could not be added", job.Error);
        Assert.Empty(Db().OpdsDownloads);
    }

    [Fact]
    public async Task Resume_StartsAgainWhenTheServerCannotContinueTheFile()
    {
        var handler = new Handler(r => r.Headers.Range is not null ? Bytes([], HttpStatusCode.RequestedRangeNotSatisfiable) : Bytes([4, 5]));
        var client = new OpdsClient(() => new HttpClient(handler));
        string part = Path.Combine(_dir, "long.cbz.part");
        File.WriteAllBytes(part, [1, 2, 3]);

        long done = await client.ResumeDownloadAsync(new Uri("https://comics.example/get/1"), part, null);

        Assert.Equal(2, done);
        Assert.Equal(new byte[] { 4, 5 }, File.ReadAllBytes(part));
    }

    [Fact]
    public async Task Resume_GivesUpOnAServerThatStopsSending()
    {
        var handler = new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new SilentStream()) });
        var client = new OpdsClient(() => new HttpClient(handler)) { StallTimeout = TimeSpan.FromMilliseconds(100) };

        await Assert.ThrowsAsync<IOException>(() => client.ResumeDownloadAsync(new Uri("https://comics.example/get/1"), Path.Combine(_dir, "stall.cbz.part"), null));
    }

    [Fact]
    public void FileNameFor_UsesTheSeriesAndNumberRatherThanAStoryTitle()
    {
        var entry = Comic(2) with { Title = "The Long Night" };

        Assert.Equal("Kilo Station 2", OpdsDownloadQueue.FileNameFor(entry, OpdsTarget.Comics));
        Assert.Equal("The Long Night", OpdsDownloadQueue.FileNameFor(entry with { Series = null }, OpdsTarget.Comics));
    }

    private sealed class SilentStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
