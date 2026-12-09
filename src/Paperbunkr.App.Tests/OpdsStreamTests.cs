using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Opds;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class OpdsStreamTests : IDisposable
{
    private const string KomgaFeed = """
        <?xml version="1.0" encoding="utf-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom" xmlns:pse="http://vaemendis.net/opds-pse/ns">
          <title>Series</title>
          <entry>
            <title>Kilo Station 3</title><id>0A1B2C</id>
            <link rel="http://opds-spec.org/acquisition" type="application/zip" href="/opds/v1.2/books/0A1B2C/file/Kilo%20Station%203.cbz"/>
            <link rel="http://vaemendis.net/opds-pse/stream" type="image/jpeg" href="/opds/v1.2/books/0A1B2C/pages/{pageNumber}?convert=jpeg" pse:count="20" pse:lastRead="6" pse:lastReadDate="2026-12-01T10:00:00Z"/>
          </entry>
          <entry>
            <title>No stream</title><id>X</id>
            <link rel="http://opds-spec.org/acquisition" type="application/zip" href="/get/x.cbz"/>
          </entry>
        </feed>
        """;

    private static readonly Uri Feed = new("http://192.168.1.5:25600/opds/v1.2/series/9");
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_opdss_{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<PaperbunkrDbContext> _options;

    public OpdsStreamTests()
    {
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private PaperbunkrDbContext Db() => new(_options);

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, Uri Url, string? Body)> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            lock (Requests)
            {
                Requests.Add((request.Method, request.RequestUri!, body));
            }

            return respond(request);
        }
    }

    private static OpdsEntry Entry() => OpdsFeedParser.Parse(KomgaFeed, Feed).Entries[0];

    private static OpdsCatalog Catalog() => new() { Id = 5, Name = "Komga", Url = Feed.ToString() };

    private static HttpResponseMessage Page(HttpRequestMessage r) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(r.RequestUri!.AbsolutePath)) };

    [Fact]
    public void Parser_ReadsThePageStreamLinkAndKeepsItOutOfTheOrdinaryLinks()
    {
        var feed = OpdsFeedParser.Parse(KomgaFeed, Feed);
        var stream = feed.Entries[0].Stream!;

        Assert.Equal("http://192.168.1.5:25600/opds/v1.2/books/0A1B2C/pages/{pageNumber}?convert=jpeg", stream.HrefTemplate);
        Assert.Equal(20, stream.Count);
        Assert.Equal(6, stream.LastRead);
        Assert.Equal(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), stream.LastReadDate);
        Assert.Equal("image/jpeg", stream.Type);
        Assert.Equal(new Uri("http://192.168.1.5:25600/opds/v1.2/books/0A1B2C/pages/0?convert=jpeg"), stream.PageUrl(0));
        Assert.DoesNotContain(feed.Entries[0].Links, l => l.Rel == OpdsStream.Rel);
        Assert.True(OpdsStreamSession.CanStream(feed.Entries[0]));
        Assert.False(OpdsStreamSession.CanStream(feed.Entries[1]));
    }

    [Fact]
    public void Stream_FillsAMaxWidthPlaceholderAndSurvivesTheQueueSnapshot()
    {
        var stream = new OpdsStream("https://k.example/p/{pageNumber}?w={maxWidth}", "image/jpeg", 3, null, null);
        Assert.Equal(new Uri("https://k.example/p/2?w=800"), stream.PageUrl(2, 800));

        var copy = JsonSerializer.Deserialize<OpdsEntry>(JsonSerializer.Serialize(Entry()))!;
        Assert.Equal(Entry().Stream, copy.Stream);
    }

    [Fact]
    public void StartPage_TakesTheFurtherOfLocalAndServerProgress()
    {
        using var session = new OpdsStreamSession(Catalog(), Entry(), new OpdsClient(() => new HttpClient(new Handler(Page))), contextFactory: () => Db());
        Assert.Equal(5, session.StartPage());

        using (var db = Db())
        {
            db.OpdsStreamProgresses.Add(new OpdsStreamProgress { CatalogId = 5, EntryId = "0A1B2C", LastPage = 11, PageCount = 20, UpdatedUtc = DateTime.UtcNow });
            db.SaveChanges();
        }

        Assert.Equal(11, session.StartPage());
    }

    [Fact]
    public async Task GetPage_FetchesPrefetchesTheNextTwoAndDropsFarPages()
    {
        var handler = new Handler(Page);
        using var session = new OpdsStreamSession(Catalog(), Entry(), new OpdsClient(() => new HttpClient(handler)), contextFactory: () => Db());

        byte[] first = await session.GetPageAsync(0);
        Assert.Equal("/opds/v1.2/books/0A1B2C/pages/0", Encoding.UTF8.GetString(first));
        Assert.Equal([0, 1, 2], session.CachedPages);

        await session.GetPageAsync(1);
        await session.GetPageAsync(2);
        await session.GetPageAsync(9);
        Assert.Equal([9, 10, 11], session.CachedPages);
        await Task.WhenAll(Enumerable.Range(9, 3).Select(i => session.GetPageAsync(i)));

        var fetched = handler.Requests.Select(r => r.Url.AbsolutePath).ToList();
        Assert.Equal(fetched.Distinct().Count(), fetched.Count);
        Assert.Contains("/opds/v1.2/books/0A1B2C/pages/4", fetched);
        Assert.All(handler.Requests, r => Assert.Equal("convert=jpeg", r.Url.Query.TrimStart('?')));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => session.GetPageAsync(20));
    }

    [Fact]
    public async Task GetPage_RetriesAPageWhoseFetchFailed()
    {
        int calls = 0;
        var handler = new Handler(r => r.RequestUri!.AbsolutePath.EndsWith("/0", StringComparison.Ordinal) && ++calls == 1 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Page(r));
        using var session = new OpdsStreamSession(Catalog(), Entry(), new OpdsClient(() => new HttpClient(handler)), contextFactory: () => Db());

        await Assert.ThrowsAsync<HttpRequestException>(() => session.GetPageAsync(0));
        Assert.Equal("/opds/v1.2/books/0A1B2C/pages/0", Encoding.UTF8.GetString(await session.GetPageAsync(0)));
    }

    [Fact]
    public async Task SaveProgress_StoresItLocallyAndSendsItToKomgaCountingFromOne()
    {
        var handler = new Handler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new OpdsClient(() => new HttpClient(handler));
        var credentials = new OpdsCredentials("192.168.1.5", "me", "pw");
        using var session = new OpdsStreamSession(Catalog(), Entry(), client, credentials, () => Db());
        Assert.True(session.SyncsProgressToServer);

        await session.SaveProgressAsync(7);
        await session.SaveProgressAsync(19);

        var row = Db().OpdsStreamProgresses.Single();
        Assert.Equal((5, "0A1B2C", 19, 20, "Kilo Station 3"), (row.CatalogId, row.EntryId, row.LastPage, row.PageCount, row.Title));
        Assert.Equal(2, handler.Requests.Count);
        Assert.All(handler.Requests, r =>
        {
            Assert.Equal(HttpMethod.Patch, r.Method);
            Assert.Equal(new Uri("http://192.168.1.5:25600/api/v1/books/0A1B2C/read-progress"), r.Url);
        });
        Assert.Equal("{\"page\":8,\"completed\":false}", handler.Requests[0].Body);
        Assert.Equal("{\"completed\":true}", handler.Requests[1].Body);
    }

    [Fact]
    public async Task SaveProgress_KeepsTheLocalValueWhenTheServerRefuses()
    {
        var handler = new Handler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var session = new OpdsStreamSession(Catalog(), Entry(), new OpdsClient(() => new HttpClient(handler)), contextFactory: () => Db());

        await session.SaveProgressAsync(3);

        Assert.Equal(3, Db().OpdsStreamProgresses.Single().LastPage);
    }

    [Fact]
    public async Task SaveProgress_SendsNothingToAServerThatIsNotKomga()
    {
        var entry = Entry() with { Stream = new OpdsStream("https://kavita.example/api/opds/key/image?pageNumber={pageNumber}", "image/jpeg", 10, null, null) };
        var handler = new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var session = new OpdsStreamSession(Catalog(), entry, new OpdsClient(() => new HttpClient(handler)), contextFactory: () => Db());

        Assert.False(session.SyncsProgressToServer);
        await session.SaveProgressAsync(4);

        Assert.Empty(handler.Requests);
        Assert.Equal(4, Db().OpdsStreamProgresses.Single().LastPage);
    }
}
