using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Platform;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Theming.Runtime;

public sealed class ThemeCatalog
{
    public const string DefaultThemeKey = "default";

    public static readonly IReadOnlyList<string> BuiltInKeys = new[]
    {
        DefaultThemeKey, "windows_11", "daylight", "maximum_contrast", "colorblind_safe", "matrix",

        "nordic_frost", "tokyo_midnight", "reading_room", "canopy", "crimson_ink",
        "abyss", "sunset_boulevard", "newsprint", "arcade", "graphite",

        "golden_age", "screentone", "risograph", "blueprint", "dune", "kraft",
    };


    private static readonly ConcurrentDictionary<string, ThemeDocument?> BuiltInCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (DateTime Stamp, ThemeDocument? Document)> _installedCache = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsBuiltIn(string familyKey) => BuiltInKeys.Contains(familyKey, StringComparer.OrdinalIgnoreCase);

    private static string BuiltInRoot(string key) => $"avares://Paperbunkr.App/Assets/Skins/{key}/";

    public ThemeDocument? Load(string familyKey, List<ThemeDiagnostic>? diagnostics = null)
    {
        if (string.IsNullOrWhiteSpace(familyKey) || familyKey.Contains("..") || familyKey.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return null;
        }

        if (IsBuiltIn(familyKey))
        {
            if (diagnostics is null && BuiltInCache.TryGetValue(familyKey, out var cached))
            {
                return cached;
            }

            var document = Parse(familyKey, ReadBuiltInText(familyKey, "theme.json"), diagnostics, path => ReadBuiltInText(familyKey, path));

            if (document is not null)
            {
                BuiltInCache[familyKey] = document;
            }

            return document;
        }

        string themePath = Path.Combine(ThemePaths.ExtractedDirectory, familyKey, "theme.json");
        try
        {
            if (!File.Exists(themePath))
            {
                return null;
            }

            var stamp = File.GetLastWriteTimeUtc(themePath);
            if (diagnostics is null && _installedCache.TryGetValue(familyKey, out var entry) && entry.Stamp == stamp)
            {
                return entry.Document;
            }

            var document = Parse(familyKey, File.ReadAllText(themePath), diagnostics, path => ReadInstalledText(familyKey, path));
            _installedCache[familyKey] = (stamp, document);
            return document;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public IReadOnlyList<ThemeDocument> LoadAll()
    {
        var result = new List<ThemeDocument>();
        foreach (string key in BuiltInKeys)
        {
            if (Load(key) is { } document)
            {
                result.Add(document);
            }
        }

        foreach (string key in InstalledKeys())
        {
            if (Load(key) is { } document)
            {
                result.Add(document);
            }
        }

        return result;
    }

    public IReadOnlyList<string> InstalledKeys()
    {
        try
        {
            if (!Directory.Exists(ThemePaths.ExtractedDirectory))
            {
                return Array.Empty<string>();
            }

            return Directory.GetDirectories(ThemePaths.ExtractedDirectory)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrEmpty(name) && !name.StartsWith('.') && !IsBuiltIn(name))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList()!;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    public bool TryFind(string? themeKey, out ThemeDocument document, out ThemeVariantDefinition variant)
    {
        document = null!;
        variant = null!;
        if (string.IsNullOrWhiteSpace(themeKey))
        {
            return false;
        }

        var (familyKey, variantId) = ThemeDocument.SplitKey(themeKey);
        if (Load(familyKey) is not { } found)
        {
            return false;
        }

        document = found;
        variant = found.FindVariant(variantId) ?? found.DefaultVariant;
        return true;
    }

    public Stream? OpenAsset(string familyKey, string relativePath)
    {
        if (!ThemePackagePaths.TryNormalize(relativePath, out string normalized))
        {
            return null;
        }

        try
        {
            if (IsBuiltIn(familyKey))
            {
                var uri = new Uri(BuiltInRoot(familyKey) + normalized);
                return AssetLoader.Exists(uri) ? AssetLoader.Open(uri) : null;
            }

            string path = Path.Combine(ThemePaths.ExtractedDirectory, familyKey, normalized.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(path) ? File.OpenRead(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    public string? ReadThemeJson(string familyKey)
    {
        using var stream = OpenAsset(familyKey, "theme.json");
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public IReadOnlyList<string> ListFiles(string familyKey)
    {
        try
        {
            if (IsBuiltIn(familyKey))
            {
                string root = BuiltInRoot(familyKey);
                return AssetLoader.GetAssets(new Uri(root), null)
                    .Select(uri => Uri.UnescapeDataString(uri.AbsolutePath))
                    .Select(path => path[(path.IndexOf("/Assets/Skins/" + familyKey + "/", StringComparison.OrdinalIgnoreCase) + ("/Assets/Skins/" + familyKey + "/").Length)..])
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .ToList();
            }

            string folder = Path.Combine(ThemePaths.ExtractedDirectory, familyKey);
            if (!Directory.Exists(folder))
            {
                return Array.Empty<string>();
            }

            return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return Array.Empty<string>();
        }
    }

    public string? InstalledFolder(string familyKey) => IsBuiltIn(familyKey) ? null : Path.Combine(ThemePaths.ExtractedDirectory, familyKey);

    public void Invalidate() => _installedCache.Clear();

    private static ThemeDocument? Parse(string key, string? json, List<ThemeDiagnostic>? diagnostics, Func<string, string?> readPackageFile)
    {
        if (json is null)
        {
            return null;
        }

        return ThemeDocumentParser.Parse(json, key, diagnostics ?? new List<ThemeDiagnostic>(), readPackageFile);
    }

    private static string? ReadBuiltInText(string key, string relativePath)
    {
        try
        {
            var uri = new Uri(BuiltInRoot(key) + relativePath);
            if (!AssetLoader.Exists(uri))
            {
                return null;
            }

            using var stream = AssetLoader.Open(uri);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or FileNotFoundException)
        {
            return null;
        }
    }

    private static string? ReadInstalledText(string key, string relativePath)
    {
        try
        {
            string path = Path.Combine(ThemePaths.ExtractedDirectory, key, relativePath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
