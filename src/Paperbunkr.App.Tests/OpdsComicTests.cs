using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Opds;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class OpdsComicTests : IDisposable
{
    private const string ComicFeed = """
        <?xml version="1.0" encoding="utf-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom" xmlns:dc="http://purl.org/dc/terms/" xmlns:calibre="http://calibre.kovidgoyal.net/2009/metadata">
          <title>Comics</title>
          <entry>
            <title>The Spirit 12</title><id>urn:komga:book:12</id>
            <author><name>Will Eisner</name></author>
            <summary>Central City.</summary>
            <calibre:series>The Spirit</calibre:series><calibre:series_index>12</calibre:series_index>
            <dc:language>en</dc:language>
            <published>1941-08-03T00:00:00Z</published>
            <link rel="http://opds-spec.org/acquisition" type="application/pdf" href="/get/12.pdf"/>
            <link rel="http://opds-spec.org/acquisition" type="application/vnd.comicbook+zip" href="/get/12"/>
          </entry>
        </feed>
        """;

    private static readonly Uri Feed = new("https://comics.example/opds");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"paperbunkr_opdsc_{Guid.NewGuid():N}");
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_opdsc_{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<PaperbunkrDbContext> _options;

    public OpdsComicTests()
    {
        Directory.CreateDirectory(_dir);
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_options);
        context.Database.EnsureCreated();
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

    private static OpdsLink L(string type, string href = "/x") => new("http://opds-spec.org/acquisition", "https://h" + href, type, null);

    private static OpdsEntry Entry() => OpdsFeedParser.Parse(ComicFeed, Feed).Entries[0];

    [Fact]
    public void ExtensionFor_RecognisesComicTypesAndPaths()
    {
        Assert.Equal(".cbz", OpdsClient.ExtensionFor(L("application/vnd.comicbook+zip")));
        Assert.Equal(".cbz", OpdsClient.ExtensionFor(L("application/x-cbz")));
        Assert.Equal(".cbr", OpdsClient.ExtensionFor(L("application/vnd.comicbook-rar")));
        Assert.Equal(".cb7", OpdsClient.ExtensionFor(L("application/x-cb7")));
        Assert.Equal(".cbr", OpdsClient.ExtensionFor(L("application/octet-stream", "/dl/issue.cbr")));
        Assert.Equal(".cbz", OpdsClient.ExtensionFor(L("application/zip", "/api/v1/books/7/file")));
        Assert.Equal(".epub", OpdsClient.ExtensionFor(L("application/zip", "/dl/book.epub")));
        Assert.Null(OpdsClient.ExtensionFor(L("text/html", "/page")));
    }

    [Fact]
    public void ChooseAcquisition_ForComicsPrefersCbzThenCb7ThenCbrThenPdf()
    {
        Assert.Equal("application/x-cbz", OpdsClient.ChooseAcquisition([L("application/pdf"), L("application/x-cbr"), L("application/x-cbz")], OpdsTarget.Comics)!.Type);
        Assert.Equal("application/x-cb7", OpdsClient.ChooseAcquisition([L("application/x-cbr"), L("application/x-cb7")], OpdsTarget.Comics)!.Type);
        Assert.Equal("application/pdf", OpdsClient.ChooseAcquisition([L("application/epub+zip"), L("application/pdf")], OpdsTarget.Comics)!.Type);
        Assert.Null(OpdsClient.ChooseAcquisition([L("application/x-cbz")], OpdsTarget.Books));
    }

    [Fact]
    public void TargetFor_SendsComicArchivesToComicsAndEverythingElseToBooks()
    {
        static OpdsEntry With(params OpdsLink[] links) => new("id", "t", [], null, null, null, [], null, null, links);

        Assert.Equal(OpdsTarget.Comics, OpdsClient.TargetFor(Entry()));
        Assert.Equal(OpdsTarget.Books, OpdsClient.TargetFor(With(L("application/pdf"))));
        Assert.Equal(OpdsTarget.Books, OpdsClient.TargetFor(With(L("application/epub+zip"))));
        Assert.Equal(OpdsTarget.Comics, OpdsClient.TargetFor(With(L("application/epub+zip"), L("application/x-cbr"))));
    }

    [Fact]
    public void ComicFolderFor_UsesTheSettingElseTheFirstWatchedFolderAndASeriesSubfolder()
    {
        var entry = Entry();
        using (var db = Db())
        {
            db.WatchedFolders.Add(new WatchedFolder { Path = Path.Combine(_dir, "Comics") });
            db.SaveChanges();
            Assert.Equal(Path.Combine(_dir, "Comics", "Paperbunkr Downloads", "The Spirit"), OpdsDownloadService.ComicFolderFor(db, entry));

            db.GetOrCreateAppSettings().OpdsComicDownloadFolder = Path.Combine(_dir, "Mine");
            db.SaveChanges();
            Assert.Equal(Path.Combine(_dir, "Mine", "The Spirit"), OpdsDownloadService.ComicFolderFor(db, entry));
            Assert.Equal(Path.Combine(_dir, "Mine"), OpdsDownloadService.ComicFolderFor(db, entry with { Series = null }));
        }
    }

    private int AddIssue(string path, Action<Issue>? edit = null)
    {
        using var db = Db();
        var series = db.Series.FirstOrDefault() ?? new Series { Name = "The Spirit" };
        var issue = new Issue { Series = series, FilePath = path, AddedTime = DateTime.UtcNow };
        edit?.Invoke(issue);
        db.Issues.Add(issue);
        db.SaveChanges();
        return issue.Id;
    }

    [Fact]
    public async Task ImportAndRecord_ComicFillsOnlyEmptyFieldsAndRecordsTheIssue()
    {
        string path = Path.Combine(_dir, "The Spirit 12.cbz");
        File.WriteAllBytes(path, [1]);
        bool bookImporterCalled = false;
        var service = new OpdsDownloadService(() => Db(), new OpdsClient(),
            importFile: _ => { bookImporterCalled = true; return Task.FromResult<int?>(null); },
            importComic: p => Task.FromResult<int?>(AddIssue(p, i => i.Writer = "From ComicInfo")));

        var (bookId, issueId) = await service.ImportAndRecordAsync(3, Entry(), path, OpdsTarget.Comics);

        Assert.False(bookImporterCalled);
        Assert.Null(bookId);
        using var check = Db();
        var issue = check.Issues.Single(i => i.Id == issueId);
        Assert.Equal("From ComicInfo", issue.Writer);
        Assert.Equal("The Spirit 12", issue.Title);
        Assert.Equal("12", issue.Number);
        Assert.Equal("Central City.", issue.Summary);
        Assert.Equal("en", issue.LanguageISO);
        Assert.Equal((1941, 8, 3), (issue.Year, issue.Month, issue.Day));
        var download = check.OpdsDownloads.Single();
        Assert.Equal(issueId, download.IssueId);
        Assert.Null(download.BookId);
        Assert.Equal(["urn:komga:book:12"], service.InLibrary(3, [Entry()]));
        Assert.Empty(service.InLibrary(4, [Entry()]));
    }

    [Fact]
    public async Task ImportAndRecord_CarriesStreamedProgressIntoTheNewIssue()
    {
        using (var db = Db())
        {
            db.OpdsStreamProgresses.Add(new OpdsStreamProgress { CatalogId = 3, EntryId = "urn:komga:book:12", LastPage = 9, PageCount = 20, UpdatedUtc = DateTime.UtcNow });
            db.SaveChanges();
        }

        string path = Path.Combine(_dir, "a.cbz");
        var service = new OpdsDownloadService(() => Db(), new OpdsClient(), importComic: p => Task.FromResult<int?>(AddIssue(p)));
        var (_, issueId) = await service.ImportAndRecordAsync(3, Entry(), path, OpdsTarget.Comics);

        using var check = Db();
        var issue = check.Issues.Single(i => i.Id == issueId);
        Assert.Equal(9, issue.LastPageRead);
        Assert.NotNull(issue.OpenedTime);
    }

    [Fact]
    public async Task ImportAndRecord_BooksTargetStillUsesTheBookImporter()
    {
        bool comicImporterCalled = false;
        var service = new OpdsDownloadService(() => Db(), new OpdsClient(),
            importFile: _ => Task.FromResult<int?>(null),
            importComic: _ => { comicImporterCalled = true; return Task.FromResult<int?>(null); });

        await service.ImportAndRecordAsync(3, Entry(), Path.Combine(_dir, "a.pdf"), OpdsTarget.Books);

        Assert.False(comicImporterCalled);
    }

    [Fact]
    public async Task ImportAndRecord_RealCbzLandsInTheComicLibrary()
    {
        byte[] bytes = TinyCbz();
        var client = new OpdsClient(() => new HttpClient(new StubHandler(bytes)));
        var entry = Entry();
        string folder = Path.Combine(_dir, "Downloads", "The Spirit");
        string part = OpdsClient.NewPartPath(folder, entry.Title, ".cbz");
        await client.ResumeDownloadAsync(new Uri("https://comics.example/get/12"), part, null);
        string path = OpdsClient.FinalPathFor(part);
        File.Move(part, path);

        var scanner = new LibraryFolderScanner(() => Db());
        var service = new OpdsDownloadService(() => Db(), client, importComic: async p =>
        {
            var result = await scanner.ImportNewFilesAsync([p], new Progress<(int Done, int Total)>());
            return result.AddedIssueIds.Count > 0 ? result.AddedIssueIds[0] : null;
        });

        var (_, issueId) = await service.ImportAndRecordAsync(1, entry, path, OpdsTarget.Comics);

        Assert.NotNull(issueId);
        using var check = Db();
        var issue = check.Issues.Single(i => i.Id == issueId);
        Assert.Equal(path, issue.FilePath);
        Assert.Equal(Path.Combine(folder, "The Spirit 12.cbz"), path);
    }

    private static byte[] TinyCbz()
    {
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        using var stream = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (string name in new[] { "001.png", "002.png" })
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(png);
            }
        }

        return stream.ToArray();
    }

    private sealed class StubHandler(byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
    }
}
