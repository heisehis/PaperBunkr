using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public sealed class ConnectionStatusStore
{
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    private readonly string _path;

    public ConnectionStatusStore(string path) => _path = path;

    public string FilePath => _path;

    public static string DefaultPath() =>
        Path.Combine(Path.GetDirectoryName(Paperbunkr.Data.PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".", "connection-status.json");

    public IReadOnlyDictionary<string, ConnectionCheck> Load()
    {
        var result = new Dictionary<string, ConnectionCheck>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(_path))
            {
                return result;
            }

            var file = JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(_path), JsonOptions);
            if (file?.Checks is null || file.Version != CurrentVersion)
            {
                return result;
            }

            foreach (var (id, entry) in file.Checks)
            {
                if (entry is not null && Enum.TryParse<ConnectionFailure>(entry.Failure, out var failure))
                {
                    result[id] = new ConnectionCheck(entry.Ok, failure, entry.CheckedUtc, entry.Detail);
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            result.Clear();
        }

        return result;
    }

    public void Record(string providerId, ConnectionCheck check)
    {
        var all = new Dictionary<string, StoreEntry?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, existing) in Load())
        {
            all[id] = new StoreEntry { Ok = existing.Ok, Failure = existing.Failure.ToString(), CheckedUtc = existing.CheckedUtc, Detail = existing.Detail };
        }

        all[providerId] = new StoreEntry { Ok = check.Ok, Failure = check.Failure.ToString(), CheckedUtc = check.CheckedUtc, Detail = check.Detail };
        Write(all);
    }

    public void Remove(string providerId)
    {
        var existing = Load();
        if (!existing.ContainsKey(providerId))
        {
            return;
        }

        var all = new Dictionary<string, StoreEntry?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, check) in existing)
        {
            if (!string.Equals(id, providerId, StringComparison.OrdinalIgnoreCase))
            {
                all[id] = new StoreEntry { Ok = check.Ok, Failure = check.Failure.ToString(), CheckedUtc = check.CheckedUtc, Detail = check.Detail };
            }
        }

        Write(all);
    }

    private void Write(Dictionary<string, StoreEntry?> all)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new StoreFile { Version = CurrentVersion, Checks = all }, JsonOptions));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    private sealed class StoreFile
    {
        public int Version { get; set; }

        public Dictionary<string, StoreEntry?>? Checks { get; set; }
    }

    private sealed class StoreEntry
    {
        public bool Ok { get; set; }

        public string? Failure { get; set; }

        public DateTimeOffset CheckedUtc { get; set; }

        public string? Detail { get; set; }
    }
}
