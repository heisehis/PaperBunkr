using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Tests.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Data;

public sealed class RepositoryTests : IDisposable
{
    private readonly TempDir dir = new();
    private readonly Database db;

    public RepositoryTests() => db = Database.Open(dir.File("library.db"));

    public void Dispose()
    {
        db.Dispose();
        dir.Dispose();
    }

    [Fact]
    public void Every_comic_column_round_trips()
    {
        var comics = new ComicRepository(db);
        var entry = DataFixtures.Full(3).WithParents(db);

        comics.Save(entry);

        DataFixtures.AssertSame(entry, comics.Get(entry.Id)!);
    }

    [Fact]
    public void Null_and_empty_columns_round_trip()
    {
        var comics = new ComicRepository(db);
        var entry = DataFixtures.Foundation(0); // null size and modified time, empty strings, no override

        comics.Save(entry);

        var back = comics.Get(entry.Id)!;
        DataFixtures.AssertSame(entry, back);
        Assert.Null(back.Source.Size);
        Assert.Null(back.Inaccessible);
        Assert.Null(back.SeriesId);
    }

    [Fact]
    public void Saving_again_updates_in_place_and_delete_removes()
    {
        var comics = new ComicRepository(db);
        var entry = DataFixtures.Full(1).WithParents(db);
        comics.Save(entry);
        entry.Progress = new ReadingProgress(4, 9);
        entry.Inaccessible = null;
        entry.FitOverride = null;

        comics.SaveAll(new[] { entry, DataFixtures.Full(2).WithParents(db) });

        Assert.Equal(2, comics.Count());
        DataFixtures.AssertSame(entry, comics.Get(entry.Id)!);
        Assert.True(comics.Delete(entry.Id));
        Assert.False(comics.Delete(entry.Id));
        Assert.Equal(1, comics.Count());
    }

    [Fact]
    public void A_comic_pointing_at_a_missing_series_is_rejected_and_deleting_a_series_clears_the_link()
    {
        var comics = new ComicRepository(db);
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => comics.Save(DataFixtures.Full(5)));

        var entry = DataFixtures.Full(6).WithParents(db);
        comics.Save(entry);
        using (var command = db.Connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM Series; DELETE FROM Folders;";
            command.ExecuteNonQuery();
        }
        var back = comics.Get(entry.Id)!;
        Assert.Null(back.SeriesId);
        Assert.Null(back.FolderId);
        Assert.Equal(entry.Progress, back.Progress);
    }

    [Fact]
    public void GetAll_returns_comics_in_the_order_they_were_added()
    {
        var comics = new ComicRepository(db);
        var entries = Enumerable.Range(0, 5).Select(DataFixtures.Foundation).Reverse().ToList();
        comics.SaveAll(entries);

        Assert.Equal(entries.OrderBy(e => e.AddedTime).Select(e => e.Id), comics.GetAll().Select(e => e.Id));
    }

    [Fact]
    public void Settings_set_overwrite_remove_and_typed_reads()
    {
        var settings = new SettingsRepository(db);
        Assert.Null(settings.Get("a"));
        settings.Set("a", "1");
        settings.Set("a", "2");
        Assert.Equal("2", settings.Get("a"));
        Assert.True(settings.Remove("a"));
        Assert.Null(settings.Get("a"));

        Assert.True(settings.GetBool("b", fallback: true));
        settings.SetBool("b", false);
        Assert.False(settings.GetBool("b", fallback: true));

        Assert.Equal(ReadingDirection.LeftToRight, settings.GetEnum("c", ReadingDirection.LeftToRight));
        settings.SetEnum("c", ReadingDirection.RightToLeft);
        Assert.Equal(ReadingDirection.RightToLeft, settings.GetEnum("c", ReadingDirection.LeftToRight));
        settings.Set("c", "Sideways");
        Assert.Equal(ReadingDirection.LeftToRight, settings.GetEnum("c", ReadingDirection.LeftToRight));
    }

    [Fact]
    public async Task Concurrent_writes_from_several_threads_do_not_fail()
    {
        var comics = new ComicRepository(db);
        var settings = new SettingsRepository(db);
        var entries = Enumerable.Range(0, 200).Select(DataFixtures.Foundation).ToList();

        await Task.WhenAll(
            Task.Run(() => { foreach (var e in entries.Take(100)) comics.Save(e); }),
            Task.Run(() => { foreach (var e in entries.Skip(100)) comics.Save(e); }),
            Task.Run(() => { for (int i = 0; i < 200; i++) settings.Set("k", i.ToString(System.Globalization.CultureInfo.InvariantCulture)); }));

        Assert.Equal(200, comics.Count());
    }
}
