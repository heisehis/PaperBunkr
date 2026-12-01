using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Paperbunkr.App.Services.Input;

public interface IKeymapStore
{
    KeymapConfig Load();

    void Save(KeymapConfig config);
}

public interface IKeymapMigration
{
    int FromVersion { get; }

    void Apply(JsonObject root);
}

public static class KeymapMigrations
{
    public static IReadOnlyList<IKeymapMigration> Default { get; } = [];

    public static bool TryUpgrade(JsonObject root, IReadOnlyList<IKeymapMigration> steps, int currentVersion)
    {
        int version = root["SchemaVersion"] is JsonValue v && v.TryGetValue(out int parsed) ? parsed : 1;
        if (version > currentVersion || version < 1)
        {
            return false;
        }

        while (version < currentVersion)
        {
            var step = steps.FirstOrDefault(s => s.FromVersion == version);
            if (step is null)
            {
                return false;
            }

            step.Apply(root);
            version++;
            root["SchemaVersion"] = version;
        }

        return true;
    }
}

public sealed class JsonKeymapStore : IKeymapStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _path;
    private readonly IReadOnlyList<IKeymapMigration> _migrations;
    private readonly Action<string>? _log;
    private readonly int _currentSchemaVersion;

    public JsonKeymapStore(
        string path,
        IReadOnlyList<IKeymapMigration>? migrations = null,
        Action<string>? log = null,
        int currentSchemaVersion = KeymapConfig.CurrentSchemaVersion)
    {
        _path = path;
        _migrations = migrations ?? KeymapMigrations.Default;
        _log = log;
        _currentSchemaVersion = currentSchemaVersion;
    }

    public static string DefaultPath() =>
        Path.Combine(Path.GetDirectoryName(Paperbunkr.Data.PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".", "keymap.json");

    public string FilePath => _path;

    public KeymapConfig Load()
    {
        if (!File.Exists(_path))
        {
            return new KeymapConfig();
        }

        try
        {
            var root = JsonNode.Parse(File.ReadAllText(_path)) as JsonObject;
            if (root is null || !KeymapMigrations.TryUpgrade(root, _migrations, _currentSchemaVersion))
            {
                return SetAside("it is not a keymap this version understands");
            }

            return root.Deserialize<KeymapConfig>(JsonOptions) is { } config ? Normalise(config) : SetAside("it is empty");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            return SetAside(ex.Message);
        }
    }

    public void Save(KeymapConfig config)
    {
        string? directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(config, JsonOptions));
        if (File.Exists(_path))
        {
            File.Replace(temp, _path, destinationBackupFileName: null);
        }
        else
        {
            File.Move(temp, _path);
        }
    }

    private static KeymapConfig Normalise(KeymapConfig config)
    {
        config.Overrides ??= [];
        config.Tuning ??= new InputTuning();
        foreach (string key in config.Overrides.Where(p => p.Value is null).Select(p => p.Key).ToList())
        {
            config.Overrides[key] = [];
        }

        return config;
    }

    private KeymapConfig SetAside(string reason)
    {
        try
        {
            string bad = _path + ".bad";
            File.Move(_path, bad, overwrite: true);
            _log?.Invoke($"keymap.json was set aside as keymap.json.bad ({reason}); defaults are in use.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Invoke($"keymap.json could not be used ({reason}) and could not be renamed: {ex.Message}");
        }

        return new KeymapConfig();
    }
}

public sealed class MemoryKeymapStore : IKeymapStore
{
    private KeymapConfig _saved;

    public MemoryKeymapStore(KeymapConfig? initial = null)
    {
        _saved = initial ?? new KeymapConfig();
    }

    public int SaveCount { get; private set; }

    public KeymapConfig Load() => Clone(_saved);

    public void Save(KeymapConfig config)
    {
        _saved = Clone(config);
        SaveCount++;
    }

    private static KeymapConfig Clone(KeymapConfig config) =>
        JsonSerializer.Deserialize<KeymapConfig>(JsonSerializer.Serialize(config))!;
}
