using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record GraphicsConfig(RenderBackend Backend, bool PreferNativeOpenGl)
{
    public static GraphicsConfig Default { get; } = new(RenderBackend.Auto, false);
}

public static class GraphicsBootstrap
{
    internal const string EnvVarName = "PAPERBUNKR_RENDER";

    internal static string? CachePathOverride { get; set; }

    internal static Func<string, string?>? EnvReaderOverride { get; set; }

    public static string CachePath => CachePathOverride ?? Paperbunkr.Data.AppDataPaths.Combine("graphics.json");

    public static (GraphicsConfig Config, string Source) Resolve()
    {
        var (fileConfig, fileSource) = ReadCache();

        RenderBackend? envBackend = ParseBackend(ReadEnv(EnvVarName));
        if (envBackend is { } backend)
        {
            string source = fileSource is "graphics.json" ? "graphics.json + env" : "env";
            return (fileConfig with { Backend = backend }, source);
        }

        return (fileConfig, fileSource);
    }

    public static Win32RenderingMode[] ToRenderingModes(GraphicsConfig config) => config.Backend switch
    {
        RenderBackend.Software => new[] { Win32RenderingMode.Software },
        RenderBackend.Gpu => config.PreferNativeOpenGl
            ? new[] { Win32RenderingMode.Wgl, Win32RenderingMode.AngleEgl }
            : new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Wgl },
        _ => config.PreferNativeOpenGl
            ? new[] { Win32RenderingMode.Wgl, Win32RenderingMode.AngleEgl, Win32RenderingMode.Software }
            : new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Wgl, Win32RenderingMode.Software },
    };

    public static bool SyncCache(RenderBackend backend, bool preferNativeOpenGl)
    {
        var desired = new GraphicsConfig(backend, preferNativeOpenGl);
        var (current, source) = ReadCache();
        if (source is "graphics.json" && current == desired)
        {
            return false;
        }

        try
        {
            string? dir = Path.GetDirectoryName(CachePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(
                new CacheDto
                {
                    Backend = backend.ToString().ToLowerInvariant(),
                    PreferNativeOpenGl = preferNativeOpenGl,
                },
                SerializerOptions);
            File.WriteAllText(CachePath, json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static (GraphicsConfig Config, string Source) ReadCache()
    {
        string path = CachePath;
        if (!File.Exists(path))
        {
            return (GraphicsConfig.Default, "default (no cache)");
        }

        try
        {
            CacheDto? dto = JsonSerializer.Deserialize<CacheDto>(File.ReadAllText(path), SerializerOptions);
            if (dto is null)
            {
                return (GraphicsConfig.Default, "default (graphics.json unreadable)");
            }

            bool preferWgl = dto.PreferNativeOpenGl;
            RenderBackend? parsed = ParseBackend(dto.Backend);
            return (new GraphicsConfig(parsed ?? RenderBackend.Auto, preferWgl), "graphics.json");
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return (GraphicsConfig.Default, "default (graphics.json unreadable)");
        }
    }

    private static string? ReadEnv(string name) =>
        (EnvReaderOverride ?? Environment.GetEnvironmentVariable)(name);

    private static RenderBackend? ParseBackend(string? value) =>
        Enum.TryParse(value, ignoreCase: true, out RenderBackend parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed class CacheDto
    {
        [JsonPropertyName("backend")]
        public string? Backend { get; set; }

        [JsonPropertyName("preferNativeOpenGl")]
        public bool PreferNativeOpenGl { get; set; }
    }
}
