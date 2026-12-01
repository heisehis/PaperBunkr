using System.Text;
using Microsoft.Extensions.Time.Testing;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Tests.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Library;

public sealed class LibraryServiceTests : IDisposable
{
    private readonly TempDir dir = new();
    private readonly FakeGrants grants = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 11, 17, 12, 0, 0, TimeSpan.Zero));
    private readonly string files;
    private readonly string cache;
    private readonly string comics;

    public LibraryServiceTests()
    {
        files = Path.Combine(dir.Path, "files");
        cache = Path.Combine(dir.Path, "cache");
        comics = Path.Combine(dir.Path, "Download");
        Directory.CreateDirectory(comics);
    }

    private readonly List<Database> databases = new();

    public void Dispose()
    {
        foreach (var database in databases)
            database.Dispose();
        dir.Dispose();
    }

    /// <summary>A fresh service over the same directories and database file: what a process restart looks like.</summary>
    private LibraryService NewService()
    {
        var paths = new LibraryPaths(files, cache);
        var database = Database.Open(paths.DatabasePath);
        databases.Add(database);
        return new(database, grants, paths, clock);
    }

    private string Comic(string name, int pages = 3, string? manga = null, int seed = 0)
    {
        var entries = new List<(string, byte[])>();
        if (manga is not null)
            entries.Add(("ComicInfo.xml", Encoding.UTF8.GetBytes($"<ComicInfo><Series>S</Series><Number>{seed}</Number><Manga>{manga}</Manga></ComicInfo>")));
        entries.AddRange(Enumerable.Range(1, pages).Select(i => ($"{i:000}.jpg", Fixtures.RandomBytes(2000, seed * 1000 + i))));
        return Fixtures.CreateCbz(Path.Combine(comics, name), entries);
    }

    private static Task<bool> Yes(CatalogEntry _) => Task.FromResult(true);

    private static Task<bool> No(CatalogEntry _) => Task.FromResult(false);

    [Fact]
    public async Task Adding_a_new_comic_creates_an_entry_from_its_contents()
    {
        var path = Comic("Akira 01.cbz", pages: 5, manga: "YesAndRightToLeft", seed: 1);
        using var guard = new SourceGuard(path);
        var library = NewService();

        var result = await library.AddAsync(grants.Pick(path));

        Assert.Equal(AddOutcome.Added, result.Outcome);
        var e = Assert.Single(library.Entries);
        Assert.NotEqual(Guid.Empty, e.Id);
        Assert.Equal(5, e.PageCount);
        Assert.Equal(MangaYesNo.YesAndRightToLeft, e.Manga);
        Assert.Equal(("S", "1"), (e.Series, e.Number));
        Assert.Equal(new FileInfo(path).Length, e.Fingerprint.Size);
        Assert.Equal(ReadingProgress.Start, e.Progress);
        Assert.Equal("Akira 01.cbz", e.Source.DisplayName);
        Assert.Equal(clock.GetUtcNow(), e.AddedTime);
        Assert.Equal(new[] { e.Source.Reference }, grants.Held);
    }

    [Fact]
    public async Task Rule1_same_reference_again_refreshes_metadata_without_a_new_entry()
    {
        var path = Comic("a.cbz", seed: 1);
        var library = NewService();
        var first = (await library.AddAsync(grants.Pick(path))).Entry!;
        library.UpdateProgress(first.Id, 2);

        var again = grants.Pick(path);
        again.DisplayName = "renamed by provider.cbz";
        var result = await library.AddAsync(again);

        Assert.Equal(AddOutcome.AlreadyInLibrary, result.Outcome);
        Assert.Same(first, result.Entry);
        Assert.Single(library.Entries);
        Assert.Equal("renamed by provider.cbz", first.Source.DisplayName);
        Assert.Equal(2, first.Progress.CurrentPage);
        Assert.Empty(grants.Released); // the grant is the entry's own; releasing it would cut the entry off
        Assert.Contains(first.Source.Reference, grants.Held);
    }

    [Fact]
    public async Task Rule2a_same_file_at_a_new_place_reassociates_an_inaccessible_entry()
    {
        var oldPath = Comic("old.cbz", pages: 8, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(oldPath))).Entry!;
        Guid id = entry.Id;
        string oldReference = entry.Source.Reference;
        library.UpdateProgress(id, 6);
        library.UpdateProgress(id, 3);
        library.SetDirectionOverride(id, ReadingDirection.RightToLeft);

        var newPath = Path.Combine(comics, "moved.cbz");
        File.Move(oldPath, newPath); // the user moved it; the old reference now fails
        var result = await library.AddAsync(grants.Pick(newPath));

        Assert.Equal(AddOutcome.Reassociated, result.Outcome);
        var e = Assert.Single(library.Entries);
        Assert.Equal(id, e.Id);
        Assert.Equal(new ReadingProgress(3, 6), e.Progress);
        Assert.Equal(ReadingDirection.RightToLeft, e.DirectionOverride);
        Assert.Null(e.Inaccessible);
        Assert.EndsWith("moved.cbz", e.Source.Reference);
        Assert.Contains(oldReference, grants.Released);
        Assert.DoesNotContain(oldReference, grants.Held);
    }

    [Fact]
    public async Task Rule2b_same_file_while_the_entry_is_still_reachable_is_a_duplicate()
    {
        var path = Comic("a.cbz", seed: 1);
        var copy = Path.Combine(comics, "copy of a.cbz");
        File.Copy(path, copy);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;

        var result = await library.AddAsync(grants.Pick(copy));

        Assert.Equal(AddOutcome.AlreadyInLibrary, result.Outcome);
        Assert.Same(entry, result.Entry);
        Assert.Single(library.Entries);
        var copyReference = grants.Pick(copy).Uri;
        Assert.Contains(copyReference, grants.Released);
        Assert.DoesNotContain(copyReference, grants.Held);
        Assert.Contains(entry.Source.Reference, grants.Held);
        Assert.Equal(grants.Pick(path).Uri, entry.Source.Reference);
    }

    [Fact]
    public async Task Rule3a_relink_to_the_same_file_keeps_everything_else()
    {
        var path = Comic("a.cbz", pages: 10, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        library.UpdateProgress(entry.Id, 7);
        string oldReference = entry.Source.Reference;
        var moved = Path.Combine(comics, "Sub", "a.cbz");
        Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
        File.Move(path, moved);
        Assert.Equal(OpenOutcome.AccessLost, (await library.OpenAsync(entry.Id)).Outcome);
        Assert.NotNull(entry.Inaccessible);

        var picked = new FakeSource(moved, "content://fake.provider/document/Sub%2Fa.cbz") { DisplayName = "a.cbz" };
        var result = await library.RelinkAsync(entry.Id, picked, No);

        Assert.Equal(RelinkOutcome.Relinked, result.Outcome);
        Assert.Equal(picked.Uri, entry.Source.Reference);
        Assert.Null(entry.Inaccessible);
        Assert.Equal(new ReadingProgress(7, 7), entry.Progress);
        Assert.Contains(oldReference, grants.Released);
    }

    [Fact]
    public async Task Rule3b_relink_to_a_different_file_asks_and_on_yes_keeps_progress_clamped()
    {
        var path = Comic("a.cbz", pages: 20, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        Guid id = entry.Id;
        library.UpdateProgress(id, 15);
        library.UpdateProgress(id, 12);
        var oldFingerprint = entry.Fingerprint;
        string oldReference = entry.Source.Reference;
        File.Delete(path);

        var other = Comic("b.cbz", pages: 10, manga: "YesAndRightToLeft", seed: 2);
        CatalogEntry? asked = null;
        var result = await library.RelinkAsync(id, grants.Pick(other), e => { asked = e; return Task.FromResult(true); });

        Assert.Equal(RelinkOutcome.RelinkedDifferentFile, result.Outcome);
        Assert.Same(entry, asked);
        Assert.Equal(id, entry.Id);
        Assert.Equal(10, entry.PageCount);
        Assert.Equal(new ReadingProgress(9, 9), entry.Progress);
        Assert.NotEqual(oldFingerprint, entry.Fingerprint);
        Assert.Equal(new FileInfo(other).Length, entry.Fingerprint.Size);
        Assert.Equal(MangaYesNo.YesAndRightToLeft, entry.Manga);
        Assert.Contains(oldReference, grants.Released);
    }

    [Fact]
    public async Task Rule3b_relink_to_a_different_file_declined_changes_nothing()
    {
        var path = Comic("a.cbz", pages: 20, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        library.UpdateProgress(entry.Id, 15);
        File.Delete(path);
        await library.OpenAsync(entry.Id);
        var before = (entry.Source, entry.Fingerprint, entry.PageCount, entry.Progress, entry.Inaccessible);

        var other = Comic("b.cbz", pages: 10, seed: 2);
        var result = await library.RelinkAsync(entry.Id, grants.Pick(other), No);

        Assert.Equal(RelinkOutcome.Declined, result.Outcome);
        Assert.Equal(before, (entry.Source, entry.Fingerprint, entry.PageCount, entry.Progress, entry.Inaccessible));
        Assert.Contains(grants.Pick(other).Uri, grants.Released);
        // Saved state unchanged too.
        var reloaded = NewService().Find(entry.Id)!;
        Assert.Equal(before.Source, reloaded.Source);
        Assert.Equal(new ReadingProgress(15, 15), reloaded.Progress);
    }

    [Fact]
    public async Task Relink_to_a_file_that_is_another_entry_is_refused_without_releasing_its_grant()
    {
        var a = Comic("a.cbz", seed: 1);
        var b = Comic("b.cbz", seed: 2);
        var library = NewService();
        var entryA = (await library.AddAsync(grants.Pick(a))).Entry!;
        var entryB = (await library.AddAsync(grants.Pick(b))).Entry!;

        var result = await library.RelinkAsync(entryA.Id, grants.Pick(b), Yes);

        Assert.Equal(RelinkOutcome.BelongsToAnotherEntry, result.Outcome);
        Assert.Same(entryB, result.Entry);
        Assert.Empty(grants.Released);
        Assert.EndsWith("a.cbz", entryA.Source.Reference);
    }

    [Fact]
    public async Task Rule4_lost_access_marks_the_entry_and_keeps_its_progress_across_a_restart()
    {
        var path = Comic("a.cbz", pages: 30, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        library.UpdateProgress(entry.Id, 12);
        File.Delete(path);

        var open = await library.OpenAsync(entry.Id);

        Assert.Equal(OpenOutcome.AccessLost, open.Outcome);
        Assert.Equal(ArchiveError.AccessLost, open.Error);
        Assert.NotNull(entry.Inaccessible);
        Assert.Equal(clock.GetUtcNow(), entry.Inaccessible!.Since);

        var restarted = NewService();
        var reloaded = restarted.Find(entry.Id)!;
        Assert.NotNull(reloaded.Inaccessible);
        Assert.Equal(new ReadingProgress(12, 12), reloaded.Progress);
    }

    [Fact]
    public async Task Rule4_a_revoked_grant_is_access_lost_too()
    {
        var path = Comic("a.cbz", seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        grants.Revoke(entry.Source.Reference);

        Assert.Equal(OpenOutcome.AccessLost, (await library.OpenAsync(entry.Id)).Outcome);
        Assert.NotNull(entry.Inaccessible);
    }

    [Fact]
    public async Task Rule5_remove_releases_the_grant_and_deletes_entry_and_thumbnail_but_not_the_file()
    {
        var path = Comic("a.cbz", seed: 1);
        using var guard = new SourceGuard(path);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        var thumb = library.Paths.ThumbnailPath(entry.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(thumb)!);
        File.WriteAllBytes(thumb, new byte[] { 1, 2, 3 });

        Assert.True(await library.RemoveAsync(entry.Id));

        Assert.Empty(library.Entries);
        Assert.Contains(entry.Source.Reference, grants.Released);
        Assert.Empty(grants.Held);
        Assert.False(File.Exists(thumb));
        Assert.True(File.Exists(path));
        Assert.Empty(NewService().Entries);
        Assert.False(await library.RemoveAsync(entry.Id));
    }

    [Theory]
    [InlineData("zero")]
    [InlineData("png")]
    [InlineData("noimages")]
    public async Task Adding_something_that_is_not_a_comic_adds_nothing_and_releases_the_grant(string kind)
    {
        var path = Path.Combine(comics, kind + ".cbz");
        switch (kind)
        {
            case "zero": File.WriteAllBytes(path, Array.Empty<byte>()); break;
            case "png": File.WriteAllBytes(path, Fixtures.PageBytes("x", 500)); break;
            default: Fixtures.CreateCbz(path, new[] { ("readme.txt", "x"u8.ToArray()) }); break;
        }
        var library = NewService();

        var result = await library.AddAsync(grants.Pick(path));

        Assert.Equal(AddOutcome.NotAComic, result.Outcome);
        Assert.Equal(kind == "noimages" ? ArchiveError.Empty : ArchiveError.NotAnArchive, result.Error);
        Assert.Empty(library.Entries);
        Assert.Empty(grants.Held);
    }

    [Fact]
    public async Task A_refused_grant_adds_nothing()
    {
        var path = Comic("a.cbz", seed: 1);
        grants.RefuseTake = true;
        var library = NewService();

        var result = await library.AddAsync(grants.Pick(path));

        Assert.Equal(AddOutcome.CouldNotKeepAccess, result.Outcome);
        Assert.Empty(library.Entries);
    }

    [Fact]
    public async Task A_non_seekable_provider_works_and_leaves_no_temp_files()
    {
        var path = Comic("cloud.cbz", pages: 4, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path, seekable: false))).Entry!;
        Assert.Equal(4, entry.PageCount);

        var open = await library.OpenAsync(entry.Id);
        using (var comic = open.Comic!)
        {
            Assert.Equal(OpenOutcome.Opened, open.Outcome);
            Assert.Equal(Fixtures.RandomBytes(2000, 1001), comic.Archive.ReadPage(0)); // Comic() seeds page i with seed*1000+i
            Assert.Single(Directory.EnumerateFiles(library.Paths.TempDirectory)); // the live copy
        }
        Assert.Empty(Directory.EnumerateFiles(library.Paths.TempDirectory));
    }

    [Fact]
    public void Startup_sweeps_temp_copies_left_by_a_killed_process()
    {
        var tmp = new LibraryPaths(files, cache).TempDirectory;
        Directory.CreateDirectory(tmp);
        File.WriteAllText(Path.Combine(tmp, "leftover.cbz"), "x");

        var library = NewService();

        Assert.Equal(1, library.SweptTempFiles);
        Assert.Empty(Directory.EnumerateFiles(tmp));
    }

    [Fact]
    public async Task Reopening_a_previously_read_comic_after_a_restart_restores_page_and_direction()
    {
        var path = Comic("a.cbz", pages: 40, manga: "No", seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        library.UpdateProgress(entry.Id, 25);
        library.UpdateProgress(entry.Id, 17);
        library.SetDirectionOverride(entry.Id, ReadingDirection.RightToLeft);

        var restarted = NewService();
        var open = await restarted.OpenAsync(entry.Id);
        using var comic = open.Comic!;

        Assert.Equal(new ReadingProgress(17, 25), comic.Entry.Progress);
        Assert.Equal(ReadingDirection.RightToLeft, comic.Direction); // override beats Manga=No
        Assert.Equal(ReadingDirection.RightToLeft, restarted.GetEffectiveDirection(entry.Id));
    }

    [Fact]
    public async Task Direction_follows_metadata_then_carries_over_to_a_comic_that_says_nothing()
    {
        var manga = Comic("manga.cbz", manga: "YesAndRightToLeft", seed: 1);
        var plain = Comic("plain.cbz", seed: 2);
        var western = Comic("western.cbz", manga: "No", seed: 3);
        var library = NewService();
        var m = (await library.AddAsync(grants.Pick(manga))).Entry!;
        var p = (await library.AddAsync(grants.Pick(plain))).Entry!;
        var w = (await library.AddAsync(grants.Pick(western))).Entry!;

        Assert.Null(library.LastUsedDirection);
        Assert.Equal(ReadingDirection.LeftToRight, library.GetEffectiveDirection(p.Id)); // nothing known yet: CE starts LTR

        (await library.OpenAsync(m.Id)).Comic!.Dispose();
        Assert.Equal(ReadingDirection.RightToLeft, library.LastUsedDirection);
        using (var c = (await library.OpenAsync(p.Id)).Comic!)
            Assert.Equal(ReadingDirection.RightToLeft, c.Direction); // Unknown keeps the current direction, as CE's display does

        (await library.OpenAsync(w.Id)).Comic!.Dispose();
        Assert.Equal(ReadingDirection.LeftToRight, library.GetEffectiveDirection(p.Id));

        // A manual choice is stored per comic and becomes the last-used direction (deviation from CE: see DirectionResolver).
        library.SetDirectionOverride(w.Id, ReadingDirection.RightToLeft);
        Assert.Equal(ReadingDirection.RightToLeft, library.LastUsedDirection);
        Assert.Equal(ReadingDirection.RightToLeft, library.GetEffectiveDirection(p.Id));
        Assert.Equal(ReadingDirection.RightToLeft, NewService().GetEffectiveDirection(p.Id)); // persisted
    }

    [Fact]
    public async Task Cover_is_the_first_page_in_CE_order_and_changes_nothing_about_reading()
    {
        var path = Fixtures.CreateCbz(Path.Combine(comics, "c.cbz"),
            new[] { ("10.jpg", Fixtures.RandomBytes(900, 10)), ("2.jpg", Fixtures.RandomBytes(900, 2)), ("1.jpg", Fixtures.RandomBytes(900, 1)) });
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;

        var cover = await library.ReadCoverAsync(entry.Id);

        Assert.Equal(OpenOutcome.Opened, cover.Outcome);
        Assert.Equal(Fixtures.RandomBytes(900, 1), cover.Bytes); // "1.jpg", not "10.jpg" (archive order)
        Assert.Null(library.LastUsedDirection);                   // reading a cover isn't opening the comic
        Assert.Equal(ReadingProgress.Start, entry.Progress);
    }

    [Fact]
    public async Task Cover_of_a_missing_file_marks_the_entry_inaccessible()
    {
        var path = Comic("a.cbz", seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        File.Delete(path);

        var cover = await library.ReadCoverAsync(entry.Id);

        Assert.Equal(OpenOutcome.AccessLost, cover.Outcome);
        Assert.Null(cover.Bytes);
        Assert.NotNull(entry.Inaccessible);
    }

    [Fact]
    public async Task Reconcile_releases_grants_no_entry_uses_and_keeps_the_rest()
    {
        var kept = Comic("kept.cbz", seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(kept))).Entry!;
        // A grant taken but never recorded: the process died between TakeAsync and the catalog save.
        string leaked = await grants.TakeAsync(grants.Pick(Comic("leaked.cbz", seed: 2)));

        var released = await NewService().ReconcileGrantsAsync(); // runs at startup

        Assert.Equal(new[] { leaked }, released);
        Assert.Equal(new[] { entry.Source.Reference }, grants.Held);
        Assert.Empty(await NewService().ReconcileGrantsAsync()); // nothing left to do
    }

    [Fact]
    public async Task Progress_updates_follow_CE_rules_and_persist()
    {
        var path = Comic("a.cbz", pages: 10, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;

        library.UpdateProgress(entry.Id, 8);
        library.UpdateProgress(entry.Id, 2);
        library.UpdateProgress(entry.Id, 99);
        Assert.Equal(new ReadingProgress(9, 9), entry.Progress);
        library.UpdateProgress(entry.Id, 1);
        Assert.Equal(new ReadingProgress(1, 9), NewService().Find(entry.Id)!.Progress);
    }

    [Fact]
    public async Task A_file_replaced_behind_the_same_reference_clamps_progress_on_open()
    {
        var path = Comic("a.cbz", pages: 20, seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        library.UpdateProgress(entry.Id, 18);
        File.Delete(path);
        Comic("a.cbz", pages: 5, seed: 9);

        using var comic = (await library.OpenAsync(entry.Id)).Comic!;
        Assert.Equal(5, entry.PageCount);
        Assert.Equal(new ReadingProgress(4, 4), entry.Progress);
    }

    [Fact]
    public async Task Opening_a_damaged_archive_reports_it_without_marking_access_lost()
    {
        var path = Comic("a.cbz", seed: 1);
        var library = NewService();
        var entry = (await library.AddAsync(grants.Pick(path))).Entry!;
        File.WriteAllBytes(path, File.ReadAllBytes(path).AsSpan(0, 300).ToArray());

        var open = await library.OpenAsync(entry.Id);
        Assert.Equal(OpenOutcome.Unreadable, open.Outcome);
        Assert.Equal(ArchiveError.Corrupt, open.Error);
        Assert.Null(entry.Inaccessible);
    }
}

public class FingerprintTests
{
    [Fact]
    public async Task Same_content_at_another_path_has_the_same_fingerprint()
    {
        using var dir = new TempDir();
        var a = dir.File("a.cbz");
        File.WriteAllBytes(a, Fixtures.RandomBytes(3 * 1024 * 1024, 1));
        var b = dir.File("renamed.cbz");
        File.Copy(a, b);

        await using var sa = File.OpenRead(a);
        await using var sb = File.OpenRead(b);
        Assert.Equal(await Fingerprint.ComputeAsync(sa), await Fingerprint.ComputeAsync(sb));
    }

    [Fact]
    public async Task A_change_in_the_head_or_tail_changes_it_and_the_stream_position_is_restored()
    {
        using var dir = new TempDir();
        var data = Fixtures.RandomBytes(2 * 1024 * 1024, 2);
        var baseline = await Compute(data);

        var head = (byte[])data.Clone();
        head[10] ^= 1;
        var tail = (byte[])data.Clone();
        tail[^10] ^= 1;
        Assert.NotEqual(baseline, await Compute(head));
        Assert.NotEqual(baseline, await Compute(tail));

        using var ms = new MemoryStream(data);
        ms.Position = 1234;
        await Fingerprint.ComputeAsync(ms);
        Assert.Equal(1234, ms.Position);
    }

    [Fact]
    public async Task Small_files_hash_overlapping_ranges_deterministically()
    {
        var small = Fixtures.RandomBytes(5000, 3);
        var f = await Compute(small);
        Assert.Equal(5000, f.Size);
        Assert.Equal(f, await Compute(small));
        Assert.Equal(64, f.Sha256.Length);
    }

    private static Task<FileFingerprint> Compute(byte[] data) => Fingerprint.ComputeAsync(new MemoryStream(data));
}
