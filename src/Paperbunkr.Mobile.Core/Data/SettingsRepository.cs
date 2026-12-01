using Microsoft.Data.Sqlite;

namespace Paperbunkr.Mobile.Core.Data;

/// <summary>String key/value settings stored in the mobile library database (<c>Settings</c> table).</summary>
public sealed class SettingsRepository(Database database)
{
    public string? Get(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (database.SyncRoot)
        {
            using var command = database.Connection.CreateCommand();
            command.CommandText = "SELECT Value FROM Settings WHERE Key=$key;";
            command.Parameters.AddWithValue("$key", key);
            return command.ExecuteScalar() as string;
        }
    }

    public void Set(string key, string value, SqliteTransaction? transaction = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        lock (database.SyncRoot)
        {
            using var command = database.Connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "INSERT INTO Settings(Key, Value) VALUES($key, $value) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value;";
            command.Parameters.AddWithValue("$key", key);
            command.Parameters.AddWithValue("$value", value);
            command.ExecuteNonQuery();
        }
    }

    public bool Remove(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (database.SyncRoot)
        {
            using var command = database.Connection.CreateCommand();
            command.CommandText = "DELETE FROM Settings WHERE Key=$key;";
            command.Parameters.AddWithValue("$key", key);
            return command.ExecuteNonQuery() != 0;
        }
    }

    public bool GetBool(string key, bool fallback) =>
        Get(key) switch { "true" => true, "false" => false, _ => fallback };

    public void SetBool(string key, bool value) => Set(key, value ? "true" : "false");

    public TEnum GetEnum<TEnum>(string key, TEnum fallback) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(Get(key), out var value) && Enum.IsDefined(value) ? value : fallback;

    public void SetEnum<TEnum>(string key, TEnum value) where TEnum : struct, Enum => Set(key, value.ToString());
}
