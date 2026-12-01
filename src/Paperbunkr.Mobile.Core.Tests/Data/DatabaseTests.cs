using Microsoft.Data.Sqlite;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Tests.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Data;

public sealed class DatabaseTests : IDisposable
{
    private readonly TempDir dir = new();

    public void Dispose() => dir.Dispose();

    private string DbPath => dir.File("library.db");

    private static long Scalar(Database db, string sql)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Text(Database db, string sql)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!;
    }

    private static string Plan(Database db, string sql)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + sql;
        using var reader = command.ExecuteReader();
        var details = new List<string>();
        while (reader.Read())
            details.Add(reader.GetString(reader.FieldCount - 1));
        return string.Join(" | ", details);
    }

    [Fact]
    public void Migrating_from_empty_creates_every_v1_table_in_wal_mode()
    {
        using var db = Database.Open(DbPath);

        Assert.Equal(Migrations.CurrentVersion, Scalar(db, "PRAGMA user_version;"));
        Assert.Equal(1, Migrations.CurrentVersion);
        Assert.Equal("wal", Text(db, "PRAGMA journal_mode;"));
        Assert.Equal(1, Scalar(db, "PRAGMA foreign_keys;"));
        foreach (var table in new[] { "Comics", "Series", "Folders", "Lists", "ListItems", "ReadingEvents", "Settings" })
            Assert.Equal(1, Scalar(db, $"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='{table}';"));
        Assert.Null(db.RecoveryMessage);
    }

    [Fact]
    public void The_v1_schema_indexes_the_identity_rules_and_matches_the_desktop_reading_event_shape()
    {
        using var db = Database.Open(DbPath);

        foreach (var index in new[] { "IX_Comics_SourceReference", "IX_Comics_Fingerprint", "IX_Comics_SeriesId", "IX_Comics_LastReadTimeUtc" })
            Assert.Equal(1, Scalar(db, $"SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name='{index}';"));

        // Rule 1 (same reference) and rule 2 (same fingerprint) lookups use their index, not a scan of 5,000 rows.
        Assert.Contains("IX_Comics_SourceReference", Plan(db, "SELECT Id FROM Comics WHERE SourceReference='x';"));
        Assert.Contains("IX_Comics_Fingerprint", Plan(db, "SELECT Id FROM Comics WHERE FingerprintSize=1 AND FingerprintSha256='x';"));

        // Desktop ReadingEvent: ItemType is an int enum; PagesRead/ActiveSeconds are int? (null = session not closed yet).
        Assert.Equal("INTEGER", Text(db, "SELECT type FROM pragma_table_info('ReadingEvents') WHERE name='ItemType';"));
        Assert.Equal(0, Scalar(db, "SELECT \"notnull\" FROM pragma_table_info('ReadingEvents') WHERE name='PagesRead';"));
        Assert.Equal(0, Scalar(db, "SELECT \"notnull\" FROM pragma_table_info('ReadingEvents') WHERE name='ActiveSeconds';"));
    }

    [Fact]
    public void Reopening_keeps_the_data_and_runs_no_migration_twice()
    {
        using (var db = Database.Open(DbPath))
            new SettingsRepository(db).Set("k", "v");

        using var again = Database.Open(DbPath);
        Assert.Equal("v", new SettingsRepository(again).Get("k"));
        Assert.Equal(1, Scalar(again, "PRAGMA user_version;"));
        Assert.Null(again.RecoveryMessage);
    }

    [Fact]
    public void A_file_from_a_newer_version_is_preserved_and_a_fresh_library_created()
    {
        using (var db = Database.Open(DbPath))
        {
            new SettingsRepository(db).Set("k", "from the future");
            using var command = db.Connection.CreateCommand();
            command.CommandText = "PRAGMA user_version=99;";
            command.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();

        using var reopened = Database.Open(DbPath);

        Assert.NotNull(reopened.RecoveryMessage);
        Assert.Contains("newer", reopened.RecoveryMessage);
        var preserved = Assert.Single(Directory.GetFiles(dir.Path, "library.corrupt-*.db"));
        Assert.Equal(preserved, reopened.PreservedPath);
        Assert.Matches(@"library\.corrupt-\d{8}-\d{6}\.db$", preserved);
        Assert.Null(new SettingsRepository(reopened).Get("k"));
        Assert.Equal(1, Scalar(reopened, "PRAGMA user_version;"));

        // The preserved file still holds the newer data, untouched.
        using var old = new SqliteConnection($"Data Source={preserved};Mode=ReadOnly;Pooling=False");
        old.Open();
        using var read = old.CreateCommand();
        read.CommandText = "PRAGMA user_version;";
        Assert.Equal(99L, Convert.ToInt64(read.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
        read.CommandText = "SELECT Value FROM Settings WHERE Key='k';";
        Assert.Equal("from the future", read.ExecuteScalar());
    }

    [Fact]
    public void A_corrupt_file_is_preserved_byte_for_byte_and_never_overwritten()
    {
        byte[] garbage = Fixtures.RandomBytes(8192, 42);
        File.WriteAllBytes(DbPath, garbage);

        using var db = Database.Open(DbPath);

        Assert.NotNull(db.RecoveryMessage);
        var preserved = Assert.Single(Directory.GetFiles(dir.Path, "library.corrupt-*.db"));
        Assert.Equal(garbage, File.ReadAllBytes(preserved));
        Assert.Equal(1, Scalar(db, "PRAGMA user_version;"));
    }

    [Fact]
    public void Two_preservations_in_the_same_second_keep_both_files()
    {
        File.WriteAllBytes(DbPath, Fixtures.RandomBytes(4096, 1));
        Database.Open(DbPath).Dispose();
        File.Delete(DbPath);
        foreach (var sidecar in Directory.GetFiles(dir.Path, "library.db-*"))
            File.Delete(sidecar);
        File.WriteAllBytes(DbPath, Fixtures.RandomBytes(4096, 2));

        Database.Open(DbPath).Dispose();

        Assert.Equal(2, Directory.GetFiles(dir.Path, "library.corrupt-*.db").Length);
    }
}
