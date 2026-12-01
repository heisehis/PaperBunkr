using System.Globalization;
using Microsoft.Data.Sqlite;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Core.Data;

/// <summary>Parameterised persistence for mobile comic catalog entries.</summary>
public sealed class ComicRepository(Database database)
{
    private SqliteConnection connection => database.Connection;

    private const string Columns = "Id, SourceReference, SourceDisplayName, SourceSize, SourceModifiedUtc, FingerprintSize, FingerprintSha256, PageCount, Manga, Series, Number, Title, CurrentPage, LastPageRead, DirectionOverride, InaccessibleReason, InaccessibleSinceUtc, AddedTimeUtc, SeriesId, FolderId, Volume, Year, Publisher, Format, FitOverride, LastReadTimeUtc";

    /// <summary>Inserts or replaces one comic. Pass the transaction when called inside one (the importer).</summary>
    public void Save(CatalogEntry entry, SqliteTransaction? transaction = null)
    {
        lock (database.SyncRoot)
            SaveCore(entry, transaction);
    }

    /// <summary>Saves several comics in one transaction (one fsync instead of one per row).</summary>
    public void SaveAll(IEnumerable<CatalogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        lock (database.SyncRoot)
        {
            using var transaction = connection.BeginTransaction();
            foreach (var entry in entries)
                SaveCore(entry, transaction);
            transaction.Commit();
        }
    }

    public CatalogEntry? Get(Guid id)
    {
        lock (database.SyncRoot)
            return GetCore(id);
    }

    public int Count()
    {
        lock (database.SyncRoot)
            return CountCore();
    }

    public IReadOnlyList<CatalogEntry> GetAll()
    {
        lock (database.SyncRoot)
            return GetAllCore();
    }

    public bool Delete(Guid id)
    {
        lock (database.SyncRoot)
            return DeleteCore(id);
    }

    private void SaveCore(CatalogEntry entry, SqliteTransaction? transaction)
    {
        ArgumentNullException.ThrowIfNull(entry);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Comics (Id, SourceReference, SourceDisplayName, SourceSize, SourceModifiedUtc, FingerprintSize, FingerprintSha256,
                PageCount, Manga, Series, Number, Title, CurrentPage, LastPageRead, DirectionOverride, InaccessibleReason,
                InaccessibleSinceUtc, AddedTimeUtc, SeriesId, FolderId, Volume, Year, Publisher, Format, FitOverride, LastReadTimeUtc)
            VALUES ($id, $source, $display, $sourceSize, $modified, $fingerprintSize, $fingerprint, $pages, $manga, $series, $number,
                $title, $current, $last, $direction, $problem, $problemSince, $added, $seriesId, $folderId, $volume, $year,
                $publisher, $format, $fit, $lastRead)
            ON CONFLICT(Id) DO UPDATE SET
                SourceReference=excluded.SourceReference, SourceDisplayName=excluded.SourceDisplayName, SourceSize=excluded.SourceSize,
                SourceModifiedUtc=excluded.SourceModifiedUtc, FingerprintSize=excluded.FingerprintSize, FingerprintSha256=excluded.FingerprintSha256,
                PageCount=excluded.PageCount, Manga=excluded.Manga, Series=excluded.Series, Number=excluded.Number, Title=excluded.Title,
                CurrentPage=excluded.CurrentPage, LastPageRead=excluded.LastPageRead, DirectionOverride=excluded.DirectionOverride,
                InaccessibleReason=excluded.InaccessibleReason, InaccessibleSinceUtc=excluded.InaccessibleSinceUtc, AddedTimeUtc=excluded.AddedTimeUtc,
                SeriesId=excluded.SeriesId, FolderId=excluded.FolderId, Volume=excluded.Volume, Year=excluded.Year,
                Publisher=excluded.Publisher, Format=excluded.Format, FitOverride=excluded.FitOverride, LastReadTimeUtc=excluded.LastReadTimeUtc;
            """;
        Add(command, "$id", entry.Id.ToString("D"));
        Add(command, "$source", entry.Source.Reference);
        Add(command, "$display", entry.Source.DisplayName);
        Add(command, "$sourceSize", entry.Source.Size);
        Add(command, "$modified", Utc(entry.Source.LastModified));
        Add(command, "$fingerprintSize", entry.Fingerprint.Size);
        Add(command, "$fingerprint", entry.Fingerprint.Sha256);
        Add(command, "$pages", entry.PageCount);
        Add(command, "$manga", (int)entry.Manga);
        Add(command, "$series", entry.Series);
        Add(command, "$number", entry.Number);
        Add(command, "$title", entry.Title);
        Add(command, "$current", entry.Progress.CurrentPage);
        Add(command, "$last", entry.Progress.LastPageRead);
        Add(command, "$direction", entry.DirectionOverride is null ? null : (int)entry.DirectionOverride.Value);
        Add(command, "$problem", entry.Inaccessible?.Reason);
        Add(command, "$problemSince", Utc(entry.Inaccessible?.Since));
        Add(command, "$added", Utc(entry.AddedTime));
        Add(command, "$seriesId", entry.SeriesId?.ToString("D"));
        Add(command, "$folderId", entry.FolderId?.ToString("D"));
        Add(command, "$volume", entry.Volume);
        Add(command, "$year", entry.Year);
        Add(command, "$publisher", entry.Publisher);
        Add(command, "$format", entry.Format);
        Add(command, "$fit", entry.FitOverride is null ? null : (int)entry.FitOverride.Value);
        Add(command, "$lastRead", Utc(entry.LastReadTime));
        command.ExecuteNonQuery();
    }

    private CatalogEntry? GetCore(Guid id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM Comics WHERE Id=$id;";
        Add(command, "$id", id.ToString("D"));
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    private int CountCore()
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Comics;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private IReadOnlyList<CatalogEntry> GetAllCore()
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM Comics ORDER BY AddedTimeUtc, Id;";
        using var reader = command.ExecuteReader();
        var entries = new List<CatalogEntry>();
        while (reader.Read())
            entries.Add(Read(reader));
        return entries;
    }

    private bool DeleteCore(Guid id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Comics WHERE Id=$id;";
        Add(command, "$id", id.ToString("D"));
        return command.ExecuteNonQuery() != 0;
    }

    private static CatalogEntry Read(SqliteDataReader reader)
    {
        string? problem = Text(reader, 15);
        DateTimeOffset? problemSince = Date(reader, 16);
        return new CatalogEntry
        {
            Id = Guid.Parse(reader.GetString(0)),
            Source = new ComicSourceRef(reader.GetString(1), reader.GetString(2), NullableInt64(reader, 3), Date(reader, 4)),
            Fingerprint = new FileFingerprint(reader.GetInt64(5), reader.GetString(6)),
            PageCount = reader.GetInt32(7),
            Manga = (MangaYesNo)reader.GetInt32(8),
            Series = reader.GetString(9), Number = reader.GetString(10), Title = reader.GetString(11),
            Progress = new ReadingProgress(reader.GetInt32(12), reader.GetInt32(13)),
            DirectionOverride = reader.IsDBNull(14) ? null : (ReadingDirection)reader.GetInt32(14),
            Inaccessible = problem is null ? null : new AccessProblem(problem, problemSince ?? DateTimeOffset.UnixEpoch),
            AddedTime = Date(reader, 17) ?? DateTimeOffset.UnixEpoch,
            SeriesId = NullableGuid(reader, 18), FolderId = NullableGuid(reader, 19),
            Volume = NullableInt32(reader, 20), Year = NullableInt32(reader, 21), Publisher = Text(reader, 22),
            Format = Text(reader, 23), FitOverride = reader.IsDBNull(24) ? null : (FitMode)reader.GetInt32(24), LastReadTime = Date(reader, 25),
        };
    }

    private static void Add(SqliteCommand command, string name, object? value) => command.Parameters.AddWithValue(name, value ?? DBNull.Value);
    private static string? Utc(DateTimeOffset? value) => value?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    private static DateTimeOffset? Date(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : DateTimeOffset.Parse(reader.GetString(ordinal), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    private static string? Text(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    private static long? NullableInt64(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    private static int? NullableInt32(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    private static Guid? NullableGuid(SqliteDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : Guid.Parse(reader.GetString(ordinal));
}
