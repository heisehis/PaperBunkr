using Microsoft.Data.Sqlite;

namespace Paperbunkr.Mobile.Core.Data;

/// <summary>
/// Owns the mobile library database (<c>library.db</c>, WAL, schema version in <c>PRAGMA user_version</c>) and applies the
/// forward-only migrations in <see cref="Migrations"/>. One connection for the process; every repository call takes
/// <see cref="SyncRoot"/>, because a <see cref="SqliteConnection"/> is not thread-safe and the library service, the reader's
/// progress writes and the settings screen reach it from different threads. A file that won't open, or that reports a newer
/// <c>user_version</c>, is renamed <c>library.corrupt-&lt;timestamp&gt;.db</c> and reported (design §7), never overwritten.
/// </summary>
public sealed class Database : IDisposable
{
    private readonly SqliteConnection connection;

    private Database(SqliteConnection connection, string? recoveryMessage)
    {
        this.connection = connection;
        RecoveryMessage = recoveryMessage;
    }

    /// <summary>Explains any preserved database that was recovered from.</summary>
    public string? RecoveryMessage { get; }

    public SqliteConnection Connection => connection;

    /// <summary>Held around every statement (and around a whole transaction). Re-entrant on the owning thread.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>Where a preserved file was moved to, when <see cref="RecoveryMessage"/> is set.</summary>
    public string? PreservedPath { get; private init; }

    public static Database Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        SQLitePCL.Batteries_V2.Init();

        string? recovery = null;
        string? preservedPath = null;
        try
        {
            var conn = OpenConnection(path);
            try
            {
                Configure(conn);
                int version = ReadVersion(conn);
                if (version > Migrations.CurrentVersion)
                    throw new NewerDatabaseVersionException(version);
                Migrations.Apply(conn, version);
                return new Database(conn, null);
            }
            catch
            {
                conn.Dispose();
                throw;
            }
        }
        catch (Exception ex) when (ex is SqliteException or InvalidDataException or NewerDatabaseVersionException)
        {
            string preserved = PreserveDatabase(path);
            preservedPath = preserved;
            recovery = ex is NewerDatabaseVersionException newer
                ? $"This library database uses a newer format (version {newer.Version}). It was preserved as '{preserved}', and a fresh library was created."
                : $"The library database could not be opened and was preserved as '{preserved}'. A fresh library was created. Details: {ex.Message}";
        }

        var fresh = OpenConnection(path);
        Configure(fresh);
        Migrations.Apply(fresh, 0);
        return new Database(fresh, recovery) { PreservedPath = preservedPath };
    }

    public void Dispose() => connection.Dispose();

    private static SqliteConnection OpenConnection(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void Configure(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
        command.ExecuteNonQuery();
    }

    private static int ReadVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string PreserveDatabase(string path)
    {
        if (!File.Exists(path))
            return path;
        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string stem = Path.GetFileNameWithoutExtension(path);
        string extension = Path.GetExtension(path);
        string preserved = Path.Combine(directory, $"{stem}.corrupt-{stamp}{extension}");
        for (int i = 1; File.Exists(preserved); i++)
            preserved = Path.Combine(directory, $"{stem}.corrupt-{stamp}-{i}{extension}");
        File.Move(path, preserved);
        foreach (string suffix in new[] { "-wal", "-shm" })
        {
            string sidecar = path + suffix;
            if (File.Exists(sidecar))
                File.Move(sidecar, preserved + suffix);
        }
        return preserved;
    }

    private sealed class NewerDatabaseVersionException(int version) : Exception($"Database version {version} is newer than supported version {Migrations.CurrentVersion}.")
    {
        public int Version { get; } = version;
    }
}
