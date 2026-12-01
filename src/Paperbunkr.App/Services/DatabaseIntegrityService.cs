using System.IO;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class DatabaseIntegrityService
{
    public static bool CheckIntegrity(out string? detail)
    {
        string dbPath = PaperbunkrDbContext.GetDefaultDatabasePath();
        if (!File.Exists(dbPath))
        {
            detail = null;
            return true;
        }

        try
        {
            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check;";
            string result = (string)cmd.ExecuteScalar()!;
            detail = result;
            return result == "ok";
        }
        catch (Microsoft.Data.Sqlite.SqliteException ex)
        {
            detail = ex.Message;
            return false;
        }
    }
}
