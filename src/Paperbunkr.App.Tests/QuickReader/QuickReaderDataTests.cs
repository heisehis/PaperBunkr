using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Services.Reader.Store;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.QuickReader;

public sealed class QuickReaderDataTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"paperbunkr_quick_{Guid.NewGuid():N}");

    private string Db => Path.Combine(_folder, "library.db");

    private string RecentFile => Path.Combine(_folder, "reader-recent.json");

    public QuickReaderDataTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string Comic(string name, int pages = 3)
    {
        string path = Path.Combine(_folder, name);
        CbzFixture.Create(path, pageCount: pages);
        return path;
    }

    private PaperbunkrDbContext CreateDatabase()
    {
        var context = new PaperbunkrDbContext(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={Db};Pooling=False").Options);
        context.Database.Migrate();
        return context;
    }

    [Fact]
    public void RecentFiles_RoundTripAndMatchPathWithoutCaseButNotSize()
    {
        var recent = new RecentReaderFiles(RecentFile);
        recent.Save(new RecentReaderFile(@"C:\Comics\A.cbz", 10, 4, ReadingMode.RightToLeft, null, null, DateTime.UtcNow));

        Assert.Equal(4, recent.Find(@"c:\comics\a.CBZ", 10)!.Page);
        Assert.Null(recent.Find(@"C:\Comics\A.cbz", 11));
    }

    [Fact]
    public void RecentFiles_KeepOnlyTheNewest()
    {
        var recent = new RecentReaderFiles(RecentFile);
        for (int i = 0; i <= RecentReaderFiles.Capacity; i++)
        {
            recent.Save(new RecentReaderFile($"{i}.cbz", 1, i, null, null, null, DateTime.UtcNow));
        }

        Assert.Equal(RecentReaderFiles.Capacity, recent.Load().Count);
        Assert.Null(recent.Find("0.cbz", 1));
    }

    [Fact]
    public void RecentFiles_ACorruptFileReadsAsEmpty()
    {
        File.WriteAllText(RecentFile, "{ not json");

        Assert.Empty(new RecentReaderFiles(RecentFile).Load());
    }

    [Fact]
    public void Lookup_WithNoDatabase_IsUnavailableAndCreatesNothing()
    {
        var result = LibraryLookup.Find(Comic("a.cbz"), Db);

        Assert.Equal(LibraryLookupOutcome.Unavailable, result.Outcome);
        Assert.False(File.Exists(Db));
    }

    [Fact]
    public void Lookup_FindsALibraryFileByPathWithoutCase()
    {
        string path = Comic("Found.cbz");
        int id;
        using (var context = CreateDatabase())
        {
            var issue = new Issue { Series = new Series { Name = "S", ReadingMode = ReadingMode.RightToLeft }, FilePath = path, LastPageRead = 2 };
            context.Issues.Add(issue);
            var settings = context.GetOrCreateAppSettings();
            settings.ThemeAutoMode = ThemeAutoMode.Scheduled;
            settings.OpenLastPage = !new AppSettings().OpenLastPage;
            settings.DefaultBrightness = 0.25;
            settings.ReaderMemoryLimitMb = 321;
            settings.ActiveThemeKey = "daylight";
            context.SaveChanges();
            id = issue.Id;
        }

        var result = LibraryLookup.Find(path.ToUpperInvariant(), Db);

        Assert.Equal(LibraryLookupOutcome.Found, result.Outcome);
        Assert.Equal(id, result.IssueId);
        Assert.Equal(2, result.LastPageRead);
        Assert.Equal(ReadingMode.RightToLeft, result.Direction);
        Assert.Equal(ThemeAutoMode.Scheduled, result.Settings!.ThemeAutoMode);
        Assert.Equal(!new AppSettings().OpenLastPage, result.Settings.OpenLastPage);
        Assert.Equal(0.25, result.Settings.DefaultBrightness);
        Assert.Equal(321, result.Settings.ReaderMemoryLimitMb);
        Assert.Equal("daylight", result.Settings.ActiveThemeKey);
    }

    [Fact]
    public void Lookup_AFileNotInTheLibraryStillReturnsSettings()
    {
        using (var context = CreateDatabase())
        {
            context.GetOrCreateAppSettings();
        }

        var result = LibraryLookup.Find(Comic("other.cbz"), Db);

        Assert.Equal(LibraryLookupOutcome.NotInLibrary, result.Outcome);
        Assert.NotNull(result.Settings);
    }

    [Fact]
    public void Lookup_ADatabaseFromAnotherVersionIsNotWrittenTo()
    {
        string path = Comic("old.cbz");
        using (var context = CreateDatabase())
        {
            context.Issues.Add(new Issue { Series = new Series { Name = "S" }, FilePath = path, LastPageRead = 1 });
            context.SaveChanges();
            context.Database.ExecuteSqlRaw("INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('99999999999999_Future', '10.0.0')");
        }

        var result = LibraryLookup.Find(path, Db);

        Assert.Equal(LibraryLookupOutcome.FoundSchemaMismatch, result.Outcome);
        Assert.Equal(1, result.LastPageRead);
    }

    [Fact]
    public void Lookup_AnUnreadableDatabaseIsUnavailable()
    {
        File.WriteAllText(Db, "this is not a database");

        Assert.Equal(LibraryLookupOutcome.Unavailable, LibraryLookup.Find(Comic("a.cbz"), Db).Outcome);
    }

    [Fact]
    public void FileStore_ListsSiblingsInNaturalOrderAndSkipsOtherFiles()
    {
        Comic("Book 10.cbz");
        string second = Comic("Book 2.cbz");
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "x");
        var store = new FileReaderStore(second, recent: new RecentReaderFiles(RecentFile));

        var step = store.ResolveNeighbour(store.OpenedId, null, null, forward: true, null, null);

        Assert.EndsWith("Book 10.cbz", step!.To.FilePath);
        Assert.Equal(2, step.Total);
        Assert.Null(store.ResolveNeighbour(store.OpenedId, null, null, forward: false, null, null));
    }

    [Fact]
    public void FileStore_RemembersThePageAndDirectionWithoutADatabase()
    {
        string path = Comic("remember.cbz", pages: 5);
        var recent = new RecentReaderFiles(RecentFile);
        var store = new FileReaderStore(path, recent: recent);

        store.UpdateIssue(store.OpenedId, i => i.LastPageRead = 3);
        store.UpdateSeries(store.OpenedId, s => s.ReadingMode = ReadingMode.RightToLeft);
        using var session = new FileReaderStore(path, recent: recent).OpenFirstBook()!;

        Assert.Equal(3, session.Issue.LastPageRead);
        Assert.Equal(ReadingMode.RightToLeft, session.Series.ReadingMode);
        Assert.False(File.Exists(Db));
    }

    [Theory]
    [InlineData("a.cbz", true)]
    [InlineData("a.CB7", true)]
    [InlineData("a.pdf", false)]
    [InlineData("a.epub", false)]
    public void StartupMode_PicksTheQuickReaderForComicArchivesOnly(string name, bool expected)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, "x");

        Assert.Equal(expected, StartupMode.TryGetReaderPath([path], out _));
    }

    [Fact]
    public void StartupMode_NeedsExactlyOneExistingFile()
    {
        Assert.False(StartupMode.TryGetReaderPath([], out _));
        Assert.False(StartupMode.TryGetReaderPath([Path.Combine(_folder, "missing.cbz")], out _));
        Assert.False(StartupMode.TryGetReaderPath(["--open", "issue:1"], out _));
    }
}
