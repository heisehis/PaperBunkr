using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Tests.Archive;
using Xunit.Abstractions;

namespace Paperbunkr.Mobile.Core.Tests.Library;

public class CatalogStoreTests
{
    private readonly ITestOutputHelper output;

    public CatalogStoreTests(ITestOutputHelper output) => this.output = output;

    private static CatalogEntry SampleEntry(int i) => new()
    {
        Id = Guid.NewGuid(),
        Source = new ComicSourceRef(
            $"content://com.android.externalstorage.documents/document/primary%3ADownload%2FComics%2FSome%20Series%20Name%20v{i:000}%20%282024%29%20%28Digital%29.cbz",
            $"Some Series Name v{i:000} (2024) (Digital).cbz", 48_000_000 + i, new DateTimeOffset(2026, 11, 17, 9, 30, 0, TimeSpan.Zero)),
        Fingerprint = new FileFingerprint(48_000_000 + i, Convert.ToHexStringLower(Guid.NewGuid().ToByteArray()) + Convert.ToHexStringLower(Guid.NewGuid().ToByteArray())),
        PageCount = 180 + i % 40,
        Manga = i % 3 == 0 ? MangaYesNo.YesAndRightToLeft : MangaYesNo.Unknown,
        Series = "Some Series Name",
        Number = i.ToString(),
        Title = $"Chapter title number {i}",
        Progress = new ReadingProgress(i % 50, i % 60),
        DirectionOverride = i % 7 == 0 ? ReadingDirection.LeftToRight : null,
        Inaccessible = i % 25 == 0 ? new AccessProblem("The file is no longer there.", new DateTimeOffset(2026, 11, 17, 10, 0, 0, TimeSpan.Zero)) : null,
        AddedTime = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
    };

    [Fact]
    public void Missing_file_loads_as_an_empty_catalog()
    {
        using var dir = new TempDir();
        var result = new CatalogStore(dir.Path).Load();
        Assert.Empty(result.Catalog.Entries);
        Assert.Null(result.Problem);
        Assert.Equal(Catalog.CurrentVersion, result.Catalog.Version);
    }

    [Fact]
    public void Round_trip_across_a_new_store_instance()
    {
        using var dir = new TempDir();
        var catalog = new Catalog { LastUsedDirection = ReadingDirection.RightToLeft };
        catalog.Entries.AddRange(Enumerable.Range(1, 30).Select(SampleEntry));
        new CatalogStore(dir.Path).Save(catalog);

        var loaded = new CatalogStore(dir.Path).Load(); // simulated restart
        Assert.Null(loaded.Problem);
        Assert.Equal(ReadingDirection.RightToLeft, loaded.Catalog.LastUsedDirection);
        Assert.Equal(
            JsonSerializer.Serialize(catalog, CatalogJsonContext.Default.Catalog),
            JsonSerializer.Serialize(loaded.Catalog, CatalogJsonContext.Default.Catalog));
        var e = loaded.Catalog.Entries[6]; // i = 7: has an override
        Assert.Equal(ReadingDirection.LeftToRight, e.DirectionOverride);
        Assert.Equal(new ReadingProgress(7, 7), e.Progress);
    }

    [Fact]
    public void Enums_are_written_as_names_and_a_version_is_present()
    {
        using var dir = new TempDir();
        var catalog = new Catalog { LastUsedDirection = ReadingDirection.RightToLeft };
        catalog.Entries.Add(SampleEntry(3));
        var store = new CatalogStore(dir.Path);
        store.Save(catalog);
        string json = File.ReadAllText(store.FilePath);
        Assert.Contains("\"version\":1", json);
        Assert.Contains("\"RightToLeft\"", json);
        Assert.Contains("\"YesAndRightToLeft\"", json);
    }

    [Fact]
    public void A_failed_write_leaves_the_previous_file_intact()
    {
        using var dir = new TempDir();
        var store = new CatalogStore(dir.Path);
        var first = new Catalog();
        first.Entries.Add(SampleEntry(1));
        store.Save(first);
        byte[] before = File.ReadAllBytes(store.FilePath);

        var second = new Catalog();
        second.Entries.AddRange(Enumerable.Range(1, 10).Select(SampleEntry));
        store.BeforeCommit = _ => throw new IOException("Simulated power loss before the rename.");
        Assert.Throws<IOException>(() => store.Save(second));

        Assert.Equal(before, File.ReadAllBytes(store.FilePath));
        Assert.False(File.Exists(store.FilePath + ".tmp"));
        Assert.Single(new CatalogStore(dir.Path).Load().Catalog.Entries);
    }

    [Fact]
    public void A_leftover_temp_file_from_an_interrupted_save_is_ignored()
    {
        using var dir = new TempDir();
        var store = new CatalogStore(dir.Path);
        var catalog = new Catalog();
        catalog.Entries.Add(SampleEntry(1));
        store.Save(catalog);
        File.WriteAllText(store.FilePath + ".tmp", "{ half writ");

        var loaded = store.Load();
        Assert.Null(loaded.Problem);
        Assert.Single(loaded.Catalog.Entries);
        Assert.False(File.Exists(store.FilePath + ".tmp"));
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("null")]
    [InlineData("{\"version\":1,\"entries\":[{\"id\":\"6f9619ff-8b86-d011-b42d-00c04fc964ff\"}]}")] // required members missing
    [InlineData("{\"version\":1,\"entries\":[null]}")]
    public void A_corrupt_file_is_preserved_and_reported_not_replaced(string content)
    {
        using var dir = new TempDir();
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 17, 14, 5, 9, TimeSpan.Zero));
        var store = new CatalogStore(dir.Path, clock);
        File.WriteAllText(store.FilePath, content);

        var result = store.Load();
        Assert.NotNull(result.Problem);
        Assert.Empty(result.Catalog.Entries);
        Assert.Equal(Path.Combine(dir.Path, "catalog.corrupt-20261117-140509.json"), result.Problem!.PreservedPath);
        Assert.Equal(content, File.ReadAllText(result.Problem.PreservedPath));
        Assert.False(File.Exists(store.FilePath));

        // A second corrupt file in the same second doesn't overwrite the first preserved copy.
        File.WriteAllText(store.FilePath, "{ also bad");
        var again = store.Load();
        Assert.EndsWith("catalog.corrupt-20261117-140509-1.json", again.Problem!.PreservedPath);
        Assert.Equal(content, File.ReadAllText(result.Problem.PreservedPath));
    }

    [Fact]
    public void A_file_from_a_newer_schema_is_preserved_not_downgraded()
    {
        using var dir = new TempDir();
        var store = new CatalogStore(dir.Path);
        File.WriteAllText(store.FilePath, "{\"version\":99,\"entries\":[]}");
        var result = store.Load();
        Assert.Contains("newer version", result.Problem!.Reason);
        Assert.True(File.Exists(result.Problem.PreservedPath));
    }

    [Fact]
    public void Size_at_500_entries_is_recorded()
    {
        using var dir = new TempDir();
        var catalog = new Catalog { LastUsedDirection = ReadingDirection.LeftToRight };
        catalog.Entries.AddRange(Enumerable.Range(1, 500).Select(SampleEntry));
        var store = new CatalogStore(dir.Path);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        store.Save(catalog);
        double saveMs = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        var loaded = store.Load();
        double loadMs = sw.Elapsed.TotalMilliseconds;

        long bytes = new FileInfo(store.FilePath).Length;
        output.WriteLine($"catalog.json with 500 entries: {bytes:N0} bytes ({bytes / 1024.0:F1} KiB); save {saveMs:F1} ms, load {loadMs:F1} ms (Windows host, Debug, first call includes JIT).");
        Assert.Equal(500, loaded.Catalog.Entries.Count);
        Assert.InRange(bytes, 1, 1024 * 1024); // well under 1 MiB: JSON is fine at this scale
    }
}
