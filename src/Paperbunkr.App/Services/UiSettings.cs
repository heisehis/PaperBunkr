using System;
using System.IO;
using System.Text.Json;

namespace Paperbunkr.App.Services;

public sealed record UiSettings
{
    public bool ThemedTitleBar { get; init; } = true;

    public bool NotifyWhenInTray { get; init; } = true;

    public string TileSize { get; init; } = "Theme default";

    public bool HoldToastsWhileReading { get; init; } = true;

    public bool KeepReadyInTray { get; init; } = true;
}

public static class UiSettingsStore
{
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private static UiSettings? _current;
    private static string? _path;

    public static event Action<UiSettings>? Changed;

    public static string DefaultPath =>
        Path.Combine(Path.GetDirectoryName(Paperbunkr.Data.PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".", "ui-settings.json");

    public static string ActivePath => _path ?? DefaultPath;

    public static UiSettings Current
    {
        get
        {
            lock (Gate)
            {
                return _current ??= Load(ActivePath);
            }
        }
    }

    public static void UseFile(string? path)
    {
        lock (Gate)
        {
            _path = path;
            _current = null;
        }
    }

    public static UiSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new UiSettings();
            }

            return JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(path), Options) ?? new UiSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new UiSettings();
        }
    }

    public static void Update(Func<UiSettings, UiSettings> change)
    {
        UiSettings updated;
        lock (Gate)
        {
            updated = change(_current ??= Load(ActivePath));
            if (updated == _current)
            {
                return;
            }

            _current = updated;
            try
            {
                string path = ActivePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllText(path, JsonSerializer.Serialize(updated, Options));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        Changed?.Invoke(updated);
    }
}
