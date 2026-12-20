using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Reader;

public enum LibraryLookupOutcome
{
    Found,
    FoundSchemaMismatch,
    NotInLibrary,
    Unavailable,
}

public sealed record LibraryLookupResult(
    LibraryLookupOutcome Outcome,
    int? IssueId,
    int? LastPageRead,
    ReadingMode? Direction,
    AppSettings? Settings);

public static class LibraryLookup
{
    public static LibraryLookupResult Find(string? filePath, string? databasePath = null)
    {
        var watch = Stopwatch.StartNew();
        var result = new LibraryLookupResult(LibraryLookupOutcome.Unavailable, null, null, null, null);
        try
        {
            databasePath ??= PaperbunkrDbContext.GetDefaultDatabasePath();
            if (File.Exists(databasePath))
            {
                result = Query(databasePath, filePath);
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Library lookup failed: {ex.GetType().Name} {ex.Message}");
        }

        DiagnosticsService.LogMilestone($"Library lookup: {result.Outcome} in {watch.ElapsedMilliseconds}ms");
        return result;
    }

    private static LibraryLookupResult Query(string databasePath, string? filePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 1,
        }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        var applied = new List<string>();
        using (var history = Command(connection, "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId"))
        using (var rows = history.ExecuteReader())
        {
            while (rows.Read())
            {
                applied.Add(rows.GetString(0));
            }
        }

        bool current = applied.Count > 0 && applied.SequenceEqual(KnownMigrations(), StringComparer.Ordinal);
        var settings = ReadSettings(connection);

        if (string.IsNullOrEmpty(filePath))
        {
            return new LibraryLookupResult(LibraryLookupOutcome.NotInLibrary, null, null, null, settings);
        }

        using var find = Command(
            connection,
            "SELECT i.Id, i.LastPageRead, i.ReadingModeOverride, s.ReadingMode FROM Issues i LEFT JOIN Series s ON s.Id = i.SeriesId "
            + "WHERE i.FilePath = $path COLLATE NOCASE AND i.RemoteSourceId IS NULL LIMIT 1");
        find.Parameters.AddWithValue("$path", filePath);
        using var match = find.ExecuteReader();
        if (!match.Read())
        {
            return new LibraryLookupResult(LibraryLookupOutcome.NotInLibrary, null, null, null, settings);
        }

        int id = match.GetInt32(0);
        int? page = match.IsDBNull(1) ? null : match.GetInt32(1);
        object? mode = !match.IsDBNull(2) ? match.GetValue(2) : match.IsDBNull(3) ? null : match.GetValue(3);
        var direction = mode is null ? (ReadingMode?)null : (ReadingMode?)Convert(mode, typeof(ReadingMode));
        var outcome = current ? LibraryLookupOutcome.Found : LibraryLookupOutcome.FoundSchemaMismatch;
        return new LibraryLookupResult(outcome, id, page, direction, settings);
    }

    private static SqliteCommand Command(SqliteConnection connection, string text)
    {
        var command = connection.CreateCommand();
        command.CommandText = text;
        return command;
    }

    private static IEnumerable<string> KnownMigrations() =>
        typeof(PaperbunkrDbContext).Assembly.GetTypes()
            .Select(t => t.GetCustomAttribute<MigrationAttribute>()?.Id)
            .Where(id => id is not null)
            .Select(id => id!)
            .OrderBy(id => id, StringComparer.Ordinal);

    private static AppSettings? ReadSettings(SqliteConnection connection)
    {
        try
        {
            using var command = Command(connection, "SELECT * FROM AppSettings WHERE Id = 1");
            using var row = command.ExecuteReader();
            if (!row.Read())
            {
                return null;
            }

            var settings = new AppSettings();
            for (int column = 0; column < row.FieldCount; column++)
            {
                if (row.IsDBNull(column) || typeof(AppSettings).GetProperty(row.GetName(column)) is not { CanWrite: true } property)
                {
                    continue;
                }

                try
                {
                    if (Convert(row.GetValue(column), property.PropertyType) is { } value)
                    {
                        property.SetValue(settings, value);
                    }
                }
                catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException or ArgumentException)
                {
                    DiagnosticsService.LogMilestone($"Setting {property.Name} not readable: {ex.Message}");
                }
            }

            return settings;
        }
        catch (SqliteException ex)
        {
            DiagnosticsService.LogMilestone($"Settings not readable: {ex.Message}");
            return null;
        }
    }

    private static object? Convert(object value, Type target)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;
        var culture = CultureInfo.InvariantCulture;
        if (type.IsEnum)
        {
            return value is string name
                ? Enum.TryParse(type, name, ignoreCase: true, out var parsed) ? parsed : null
                : Enum.ToObject(type, System.Convert.ToInt64(value, culture));
        }

        if (type == typeof(DateTime))
        {
            return DateTime.Parse((string)value, culture);
        }

        return System.Convert.ChangeType(value, type, culture);
    }
}
