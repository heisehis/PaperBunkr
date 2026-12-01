using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public class BackupService
{
    private const string FilePrefix = "paperbunkr_backup_";

    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public BackupService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal BackupService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public string GetBackupLocation()
    {
        try
        {
            using var context = _contextFactory();
            string? configured = context.GetOrCreateAppSettings().BackupLocation;
            return string.IsNullOrWhiteSpace(configured) ? DefaultBackupLocation() : configured;
        }
        catch (Exception)
        {
            return DefaultBackupLocation();
        }
    }

    public void SetBackupLocation(string location)
    {
        using var context = _contextFactory();
        context.GetOrCreateAppSettings().BackupLocation = location;
        context.SaveChanges();
    }

    public int GetBackupsToKeep()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().BackupsToKeep;
    }

    public void SetBackupsToKeep(int count)
    {
        using var context = _contextFactory();
        context.GetOrCreateAppSettings().BackupsToKeep = Math.Max(count, 0);
        context.SaveChanges();
    }

    public bool GetAutoBackupEnabled()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().AutoBackupEnabled;
    }

    public void SetAutoBackupEnabled(bool enabled)
    {
        using var context = _contextFactory();
        context.GetOrCreateAppSettings().AutoBackupEnabled = enabled;
        context.SaveChanges();
    }

    public int GetAutoBackupMinIntervalHours()
    {
        using var context = _contextFactory();
        return context.GetOrCreateAppSettings().AutoBackupMinIntervalHours;
    }

    public void SetAutoBackupMinIntervalHours(int hours)
    {
        using var context = _contextFactory();
        context.GetOrCreateAppSettings().AutoBackupMinIntervalHours = Math.Max(hours, 1);
        context.SaveChanges();
    }

    private static string DefaultBackupLocation() =>
        Paperbunkr.Data.AppDataPaths.Combine("backups");

    public string BackupNow()
    {
        string location = GetBackupLocation();
        Directory.CreateDirectory(location);

        string dbPath = PaperbunkrDbContext.GetDefaultDatabasePath();
        CheckpointWal(dbPath);

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        string backupPath = Path.Combine(location, $"{FilePrefix}{DateTime.UtcNow:yyyyMMdd_HHmmss}.db");
        File.Copy(dbPath, backupPath, overwrite: false);

        PruneOldBackups(location);
        return backupPath;
    }

    private static void CheckpointWal(string dbPath)
    {
        if (!File.Exists(dbPath))
        {
            return;
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        cmd.ExecuteNonQuery();
    }

    public void RunAutoBackupIfDue()
    {
        try
        {
            if (!GetAutoBackupEnabled())
            {
                return;
            }

            var newest = GetAvailableBackups().FirstOrDefault();
            if (newest is not null && TryParseBackupTimestamp(newest, out DateTime newestUtc))
            {
                double ageHours = (DateTime.UtcNow - newestUtc).TotalHours;
                if (ageHours < GetAutoBackupMinIntervalHours())
                {
                    return;
                }
            }

            BackupNow();
        }
        catch (Exception)
        {
        }
    }

    private static bool TryParseBackupTimestamp(string backupPath, out DateTime utc)
    {
        string name = Path.GetFileNameWithoutExtension(backupPath);
        string stamp = name.StartsWith(FilePrefix, StringComparison.Ordinal) ? name[FilePrefix.Length..] : name;
        return DateTime.TryParseExact(
            stamp, "yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
            out utc);
    }

    private void PruneOldBackups(string location)
    {
        int keep = GetBackupsToKeep();
        var files = Directory.GetFiles(location, $"{FilePrefix}*.db").OrderByDescending(f => f).ToList();

        foreach (string old in files.Skip(keep))
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException)
            {
            }
        }
    }

    public IReadOnlyList<string> GetAvailableBackups()
    {
        string location = GetBackupLocation();
        return Directory.Exists(location)
            ? Directory.GetFiles(location, $"{FilePrefix}*.db").OrderByDescending(f => f).ToList()
            : Array.Empty<string>();
    }

    public void RestoreBackup(string backupFilePath)
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Copy(backupFilePath, PaperbunkrDbContext.GetDefaultDatabasePath(), overwrite: true);
    }
}
