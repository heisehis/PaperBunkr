using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Tests.Archive;
using Paperbunkr.Mobile.Core.Tests.Library;

namespace Paperbunkr.Mobile.Core.Tests.Data;

public sealed class CatalogJsonImporterTests : IDisposable
{
    private readonly TempDir dir = new();
    private readonly List<Database> databases = new();

    public void Dispose()
    {
        foreach (var db in databases)
            db.Dispose();
        dir.Dispose();
    }

    private string Files => dir.Path;
    private string CatalogPath => Path.Combine(Files, "catalog.json");
    private string ImportedPath => Path.Combine(Files, CatalogJsonImporter.ImportedFileName);

    private Database OpenDb()
    {
        var db = Database.Open(Path.Combine(Files, "library.db"));
        databases.Add(db);
        return db;
    }

    /// <summary>A v1 file written by the foundation's own store, exactly as the phone has it.</summary>
    private Catalog WriteV1(int count, ReadingDirection? lastUsed = ReadingDirection.RightToLeft)
    {
        var catalog = new Catalog { LastUsedDirection = lastUsed, Entries = Enumerable.Range(0, count).Select(DataFixtures.Foundation).ToList() };
        catalog.Entries[0].DirectionOverride = ReadingDirection.LeftToRight;
        catalog.Entries[^1].Inaccessible = new AccessProblem("gone", new DateTimeOffset(2026, 11, 17, 1, 2, 3, TimeSpan.Zero));
        new CatalogStore(Files).Save(catalog);
        return catalog;
    }

    [Fact]
    public void A_v1_file_is_imported_whole_and_renamed()
    {
        var catalog = WriteV1(7);
        var db = OpenDb();

        var result = new CatalogJsonImporter(db).ImportIfNeeded(Files);

        Assert.Equal(CatalogImportOutcome.Imported, result.Outcome);
        Assert.Equal(7, result.ImportedCount);
        Assert.False(File.Exists(CatalogPath));
        Assert.True(File.Exists(ImportedPath));
        var stored = new ComicRepository(db).GetAll().ToDictionary(e => e.Id);
        Assert.Equal(7, stored.Count);
        foreach (var entry in catalog.Entries)
            DataFixtures.AssertSame(entry, stored[entry.Id]); // progress, overrides and lost-access flags included
        var settings = new SettingsRepository(db);
        Assert.Equal("RightToLeft", settings.Get(SettingKeys.LastUsedDirection));
        Assert.Equal("true", settings.Get(SettingKeys.HasEverAdded));
    }

    [Fact]
    public void The_library_service_sees_the_imported_entries_and_last_used_direction()
    {
        var catalog = WriteV1(3);
        var db = OpenDb();
        var grants = new FakeGrants();

        var library = new LibraryService(db, grants, new LibraryPaths(Files, Path.Combine(dir.Path, "cache")));

        Assert.Equal(CatalogImportOutcome.Imported, library.ImportResult.Outcome);
        Assert.Equal(3, library.ImportResult.ImportedCount);
        Assert.Equal(catalog.Entries.Select(e => (e.Id, e.Progress)), library.Entries.Select(e => (e.Id, e.Progress)));
        Assert.Equal(ReadingDirection.RightToLeft, library.LastUsedDirection);
        Assert.True(library.HasEverAdded);
        Assert.Null(library.StartupMessage);
    }

    [Fact]
    public void Running_again_after_a_successful_import_does_nothing()
    {
        WriteV1(2);
        var db = OpenDb();
        new CatalogJsonImporter(db).ImportIfNeeded(Files);

        var second = new CatalogJsonImporter(db).ImportIfNeeded(Files);

        Assert.Equal(CatalogImportOutcome.NothingToImport, second.Outcome);
        Assert.Equal(2, new ComicRepository(db).Count());
    }

    [Fact]
    public void No_file_means_nothing_to_import()
    {
        var result = new CatalogJsonImporter(OpenDb()).ImportIfNeeded(Files);
        Assert.Equal(CatalogImportOutcome.NothingToImport, result.Outcome);
    }

    [Fact]
    public void An_empty_v1_library_imports_without_marking_it_as_ever_added()
    {
        new CatalogStore(Files).Save(new Catalog());
        var db = OpenDb();

        var result = new CatalogJsonImporter(db).ImportIfNeeded(Files);

        Assert.Equal(CatalogImportOutcome.Imported, result.Outcome);
        Assert.Equal(0, result.ImportedCount);
        Assert.Null(new SettingsRepository(db).Get(SettingKeys.HasEverAdded));
        Assert.Null(new SettingsRepository(db).Get(SettingKeys.LastUsedDirection));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("{\"version\":2,\"entries\":[]}")]
    [InlineData("{\"version\":1,\"entries\":[{\"id\":\"00000000-0000-0000-0000-000000000000\"}]}")]
    [InlineData("{\"version\":1,\"entries\":[null]}")]
    public void A_bad_file_is_reported_and_left_exactly_as_it_was(string content)
    {
        File.WriteAllText(CatalogPath, content);
        byte[] before = File.ReadAllBytes(CatalogPath);
        var db = OpenDb();

        var result = new CatalogJsonImporter(db).ImportIfNeeded(Files);

        Assert.Equal(CatalogImportOutcome.Failed, result.Outcome);
        Assert.NotNull(result.Message);
        Assert.Equal(before, File.ReadAllBytes(CatalogPath));
        Assert.Empty(Directory.GetFiles(Files, "catalog.corrupt-*"));
        Assert.False(File.Exists(ImportedPath));
        Assert.Equal(0, new ComicRepository(db).Count());
        Assert.Null(new SettingsRepository(db).Get(SettingKeys.CatalogV1Imported));
    }

    [Fact]
    public void A_crash_mid_import_leaves_no_half_state_and_the_next_start_imports_everything()
    {
        WriteV1(5);
        byte[] before = File.ReadAllBytes(CatalogPath);
        var db = OpenDb();
        var crashing = new CatalogJsonImporter(db) { AfterEntrySaved = i => { if (i == 2) throw new SimulatedCrash(); } };

        Assert.Throws<SimulatedCrash>(() => crashing.ImportIfNeeded(Files));

        Assert.Equal(0, new ComicRepository(db).Count());
        Assert.Null(new SettingsRepository(db).Get(SettingKeys.CatalogV1Imported));
        Assert.Equal(before, File.ReadAllBytes(CatalogPath));

        // Next start (a new process: a new connection to the same file).
        var next = OpenDb();
        var result = new CatalogJsonImporter(next).ImportIfNeeded(Files);
        Assert.Equal(CatalogImportOutcome.Imported, result.Outcome);
        Assert.Equal(5, new ComicRepository(next).Count());
    }

    [Fact]
    public void A_crash_between_commit_and_rename_only_finishes_the_rename()
    {
        WriteV1(4);
        var db = OpenDb();
        new CatalogJsonImporter(db).ImportIfNeeded(Files);
        // Put the file back as if the rename never happened.
        File.Move(ImportedPath, CatalogPath);

        var result = new CatalogJsonImporter(db).ImportIfNeeded(Files);

        Assert.Equal(CatalogImportOutcome.AlreadyImported, result.Outcome);
        Assert.Equal(4, new ComicRepository(db).Count()); // no duplicates
        Assert.False(File.Exists(CatalogPath));
        Assert.True(File.Exists(ImportedPath));
    }

    [Fact]
    public void An_existing_imported_copy_is_never_overwritten()
    {
        File.WriteAllText(ImportedPath, "earlier copy");
        WriteV1(1);

        new CatalogJsonImporter(OpenDb()).ImportIfNeeded(Files);

        Assert.Equal("earlier copy", File.ReadAllText(ImportedPath));
        Assert.True(File.Exists(Path.Combine(Files, "catalog.v1.imported-1.json")));
        Assert.False(File.Exists(CatalogPath));
    }

    [Fact]
    public void A_database_that_already_has_comics_is_not_merged_into()
    {
        WriteV1(2);
        var db = OpenDb();
        new ComicRepository(db).Save(DataFixtures.Full(9).WithParents(db));

        var result = new CatalogJsonImporter(db).ImportIfNeeded(Files);

        Assert.Equal(CatalogImportOutcome.Failed, result.Outcome);
        Assert.True(File.Exists(CatalogPath));
        Assert.Equal(1, new ComicRepository(db).Count());
    }

    private sealed class SimulatedCrash : Exception;
}
