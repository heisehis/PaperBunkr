using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Core.Tests.Data;

public static class DataFixtures
{
    /// <summary>An entry with every field set (including the slice-1 columns), so a round trip checks each column.</summary>
    public static CatalogEntry Full(int i) => new()
    {
        Id = Guid.NewGuid(),
        Source = new ComicSourceRef($"content://com.android.providers.downloads.documents/document/msf%3A{1000 + i}",
            $"Some Series #{i:000} (2024).cbz", 48_000_000 + i, new DateTimeOffset(2026, 11, 17, 9, 30, i % 60, TimeSpan.Zero)),
        Fingerprint = new FileFingerprint(48_000_000 + i, Convert.ToHexStringLower(Guid.NewGuid().ToByteArray()) + Convert.ToHexStringLower(Guid.NewGuid().ToByteArray())),
        PageCount = 20 + i,
        Manga = MangaYesNo.YesAndRightToLeft,
        Series = "Some Series “quoted” ' and; semicolons",
        Number = i.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Title = $"Title {i} — ünïcode",
        Progress = new ReadingProgress(i % 7, i % 9 + 7),
        DirectionOverride = ReadingDirection.RightToLeft,
        Inaccessible = new AccessProblem("The file is no longer there.", new DateTimeOffset(2026, 11, 17, 10, 0, 0, TimeSpan.Zero)),
        AddedTime = new DateTimeOffset(2026, 11, 1, 12, 0, i % 60, TimeSpan.Zero),
        SeriesId = Guid.NewGuid(),
        FolderId = Guid.NewGuid(),
        Volume = 2019,
        Year = 2024,
        Publisher = "Publisher",
        Format = "Main Series",
        FitOverride = FitMode.Original,
        LastReadTime = new DateTimeOffset(2026, 11, 18, 8, 15, 0, TimeSpan.Zero),
    };

    /// <summary>What a foundation-era (v1) entry looks like: none of the slice-1 fields, no override, reachable.</summary>
    public static CatalogEntry Foundation(int i) => new()
    {
        Id = Guid.NewGuid(),
        Source = new ComicSourceRef($"content://com.android.externalstorage.documents/document/primary%3ADownload%2Fc{i}.cbz",
            $"c{i}.cbz", i == 0 ? null : 1000 + i, i == 0 ? null : new DateTimeOffset(2026, 11, 17, 9, 30, 0, TimeSpan.FromHours(1))),
        Fingerprint = new FileFingerprint(1000 + i, new string('a', 64)),
        PageCount = 10 + i,
        Series = i % 2 == 0 ? string.Empty : "S",
        Number = string.Empty,
        Title = string.Empty,
        Progress = new ReadingProgress(i % 5, i % 5 + 1),
        AddedTime = new DateTimeOffset(2026, 11, 17, 12, 0, 0, TimeSpan.Zero).AddMinutes(i),
    };

    /// <summary>Inserts the Series and Folders rows a <see cref="Full"/> entry points at (the foreign keys are enforced).</summary>
    public static CatalogEntry WithParents(this CatalogEntry entry, Paperbunkr.Mobile.Core.Data.Database db)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Series(Id, Name, NormalizedKey, Publisher, Year) VALUES($s, 'Some Series', $key, 'Publisher', 2024);
            INSERT INTO Folders(Id, Bookmark, DisplayName) VALUES($f, 'content://tree', 'Comics');
            """;
        command.Parameters.AddWithValue("$s", entry.SeriesId!.Value.ToString("D"));
        command.Parameters.AddWithValue("$key", entry.SeriesId!.Value.ToString("N"));
        command.Parameters.AddWithValue("$f", entry.FolderId!.Value.ToString("D"));
        command.ExecuteNonQuery();
        return entry;
    }

    public static void AssertSame(CatalogEntry expected, CatalogEntry actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Source.Reference, actual.Source.Reference);
        Assert.Equal(expected.Source.DisplayName, actual.Source.DisplayName);
        Assert.Equal(expected.Source.Size, actual.Source.Size);
        Assert.Equal(expected.Source.LastModified, actual.Source.LastModified); // DateTimeOffset equality = same instant
        Assert.Equal(expected.Fingerprint, actual.Fingerprint);
        Assert.Equal(expected.PageCount, actual.PageCount);
        Assert.Equal(expected.Manga, actual.Manga);
        Assert.Equal(expected.Series, actual.Series);
        Assert.Equal(expected.Number, actual.Number);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Progress, actual.Progress);
        Assert.Equal(expected.DirectionOverride, actual.DirectionOverride);
        Assert.Equal(expected.Inaccessible, actual.Inaccessible);
        Assert.Equal(expected.AddedTime, actual.AddedTime);
        Assert.Equal(expected.SeriesId, actual.SeriesId);
        Assert.Equal(expected.FolderId, actual.FolderId);
        Assert.Equal(expected.Volume, actual.Volume);
        Assert.Equal(expected.Year, actual.Year);
        Assert.Equal(expected.Publisher, actual.Publisher);
        Assert.Equal(expected.Format, actual.Format);
        Assert.Equal(expected.FitOverride, actual.FitOverride);
        Assert.Equal(expected.LastReadTime, actual.LastReadTime);
    }
}
