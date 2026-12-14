using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Paperbunkr.App.Theming;

public enum ThemeVariantKind
{
    Light,
    Dark,
    Oled,
    HighContrast,
}

public readonly record struct ThemeRawEntry(JsonNode Node, string JsonPath)
{
    public string? RefTarget =>
        Node is JsonObject { Count: 1 } obj && obj.TryGetPropertyValue("ref", out var target) && target is JsonValue value && value.TryGetValue(out string? path)
            ? ThemeTokenPaths.Normalize(path)
            : null;
}

public static class ThemeTokenPaths
{
    public const string ComponentPrefix = "component:";

    public static string Normalize(string? path)
    {
        string trimmed = (path ?? string.Empty).Trim();
        return trimmed.StartsWith("semantic.", StringComparison.Ordinal) ? trimmed["semantic.".Length..] : trimmed;
    }

    public static string Component(string role, string state, string property) => $"{ComponentPrefix}{role}:{state}:{property}";

    public static bool IsComponent(string path) => path.StartsWith(ComponentPrefix, StringComparison.Ordinal);

    public static bool TryParseComponent(string path, out string role, out string state, out string property)
    {
        role = state = property = string.Empty;
        if (!IsComponent(path))
        {
            return false;
        }

        string[] parts = path[ComponentPrefix.Length..].Split(':');
        if (parts.Length != 3 || parts.Any(string.IsNullOrWhiteSpace))
        {
            return false;
        }

        (role, state, property) = (parts[0], parts[1], parts[2]);
        return true;
    }
}

public sealed class ThemeLayer
{
    public Dictionary<string, ThemeRawEntry> Tokens { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, JsonObject> Materials { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, JsonObject> Motion { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, JsonObject> Layouts { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ThemeVariantDefinition
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Mode { get; init; }

    public required ThemeVariantKind Kind { get; init; }

    public ThemeLayer Layer { get; init; } = new();

    public bool IsLight => string.Equals(Mode, "Light", StringComparison.OrdinalIgnoreCase);
}

public sealed class ThemeDocument
{
    public const int CurrentSchemaVersion = 3;

    public const int MinimumSchemaVersion = 2;

    public const string DefaultVariantId = "default";

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public required string Id { get; init; }

    public required string Key { get; init; }

    public required string Name { get; init; }

    public string? Category { get; init; }

    public bool IsLegacy { get; init; }

    public ThemeLayer Base { get; init; } = new();

    public List<ThemeVariantDefinition> Variants { get; init; } = new();

    public ThemeVariantDefinition? FindVariant(string? id) =>
        string.IsNullOrEmpty(id) ? Variants.FirstOrDefault() : Variants.FirstOrDefault(v => string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase));

    public ThemeVariantDefinition DefaultVariant => Variants[0];

    public bool HasMultipleVariants => Variants.Count > 1;

    public string ThemeKeyFor(ThemeVariantDefinition variant) => HasMultipleVariants ? ComposeKey(Key, variant.Id) : Key;

    public static string ComposeKey(string familyKey, string variantId) => $"{familyKey}:{variantId}";

    public static (string FamilyKey, string? VariantId) SplitKey(string themeKey)
    {
        int colon = themeKey.IndexOf(':');
        return colon < 0 ? (themeKey, null) : (themeKey[..colon], themeKey[(colon + 1)..]);
    }
}

public static class ThemeDocumentParser
{
    public const int MaxTokens = 4000;
    public const int MaxDepth = 16;
    public const int MaxVariants = 8;

    private static readonly JsonDocumentOptions DocumentOptions = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 64 };

    private static readonly JsonSerializerOptions LegacyOptions = new() { PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip };

    private static readonly string[] TokenSections = { "palette", "semantic", "metrics", "settings", "typography", "icons", "surfaces", "personality" };

    public static ThemeDocument? Parse(string json, string key, List<ThemeDiagnostic> diagnostics, Func<string, string?>? readPackageFile = null)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json, documentOptions: DocumentOptions);
        }
        catch (JsonException ex)
        {
            diagnostics.Add(new ThemeDiagnostic(ThemeDiagnosticSeverity.Error, ThemeDiagnosticCodes.InvalidJson, $"theme.json is not valid JSON: {ex.Message}", ThemeId: key));
            return null;
        }

        if (root is not JsonObject obj)
        {
            diagnostics.Add(new ThemeDiagnostic(ThemeDiagnosticSeverity.Error, ThemeDiagnosticCodes.InvalidJson, "theme.json must be a JSON object.", ThemeId: key));
            return null;
        }

        if (!obj.TryGetPropertyValue("schemaVersion", out var versionNode) || versionNode is null)
        {
            return ParseLegacy(json, key, diagnostics);
        }

        int version = versionNode is JsonValue v && v.TryGetValue(out int parsed) ? parsed : -1;
        if (version == 1)
        {
            return ParseLegacy(json, key, diagnostics);
        }

        if (version < ThemeDocument.MinimumSchemaVersion || version > ThemeDocument.CurrentSchemaVersion)
        {
            diagnostics.Add(new ThemeDiagnostic(
                ThemeDiagnosticSeverity.Error, ThemeDiagnosticCodes.UnsupportedSchema,
                $"This theme uses schema version {versionNode.ToJsonString()}, and this version of Paperbunkr understands up to {ThemeDocument.CurrentSchemaVersion}.",
                "schemaVersion", ThemeId: key));
            return null;
        }

        return ParseV2(obj, key, diagnostics, readPackageFile, version);
    }

    private static ThemeDocument? ParseLegacy(string json, string key, List<ThemeDiagnostic> diagnostics)
    {
        try
        {
            var legacy = JsonSerializer.Deserialize<Models.ThemeDefinition>(json, LegacyOptions);
            if (legacy is null)
            {
                diagnostics.Add(new ThemeDiagnostic(ThemeDiagnosticSeverity.Error, ThemeDiagnosticCodes.InvalidJson, "theme.json is empty.", ThemeId: key));
                return null;
            }

            return LegacyThemeAdapter.ToDocument(key, legacy);
        }
        catch (JsonException ex)
        {
            diagnostics.Add(new ThemeDiagnostic(ThemeDiagnosticSeverity.Error, ThemeDiagnosticCodes.InvalidJson, $"theme.json could not be read: {ex.Message}", ThemeId: key));
            return null;
        }
    }

    private static ThemeDocument? ParseV2(JsonObject root, string key, List<ThemeDiagnostic> diagnostics, Func<string, string?>? readPackageFile, int schemaVersion)
    {
        string id = ReadString(root, "id") ?? $"local.{key}";
        string name = ReadString(root, "name") ?? key;
        var context = new ParseContext(id, diagnostics, readPackageFile);

        var document = new ThemeDocument
        {
            SchemaVersion = schemaVersion,
            Id = id,
            Key = key,
            Name = name,
            Category = ReadString(root, "category"),
        };

        if (root["base"] is JsonObject baseObject)
        {
            ReadLayer(baseObject, "base", document.Base, context);
        }

        if (root["variants"] is JsonObject variants)
        {
            foreach (var (variantId, node) in variants)
            {
                if (document.Variants.Count >= MaxVariants)
                {
                    context.Error(ThemeDiagnosticCodes.LimitExceeded, $"A theme may declare at most {MaxVariants} variants; the rest are ignored.", "variants");
                    break;
                }

                if (node is not JsonObject variantObject || string.IsNullOrWhiteSpace(variantId) || variantId.Contains(':'))
                {
                    context.Error(ThemeDiagnosticCodes.InvalidValue, $"Variant '{variantId}' must be an object and its id may not contain ':'.", $"variants.{variantId}");
                    continue;
                }

                string mode = NormalizeMode(ReadString(variantObject, "mode"), variantId);
                var variant = new ThemeVariantDefinition
                {
                    Id = variantId,
                    Name = ReadString(variantObject, "name") ?? DefaultVariantName(variantId),
                    Mode = mode,
                    Kind = ReadKind(ReadString(variantObject, "kind"), variantId, mode),
                };
                ReadLayer(variantObject, $"variants.{variantId}", variant.Layer, context);
                document.Variants.Add(variant);
            }
        }

        if (document.Variants.Count == 0)
        {
            string mode = NormalizeMode(ReadString(root, "mode"), ThemeDocument.DefaultVariantId);
            document.Variants.Add(new ThemeVariantDefinition
            {
                Id = ThemeDocument.DefaultVariantId,
                Name = name,
                Mode = mode,
                Kind = ReadKind(null, ThemeDocument.DefaultVariantId, mode),
            });
        }

        int tokenCount = document.Base.Tokens.Count + document.Variants.Sum(v => v.Layer.Tokens.Count);
        if (tokenCount > MaxTokens)
        {
            context.Error(ThemeDiagnosticCodes.LimitExceeded, $"The theme declares {tokenCount} values; the limit is {MaxTokens}.", null);
            return null;
        }

        return document;
    }

    private static void ReadLayer(JsonObject source, string jsonPath, ThemeLayer layer, ParseContext context)
    {
        foreach (string section in TokenSections)
        {
            if (source[section] is JsonObject sectionObject)
            {
                string prefix = section == "semantic" ? string.Empty : section + ".";
                Flatten(sectionObject, prefix, $"{jsonPath}.{section}", layer, context, depth: 0);
            }
        }

        if (source["components"] is JsonObject components)
        {
            foreach (var (role, node) in components)
            {
                if (node is JsonObject component)
                {
                    ReadComponent(role, component, $"{jsonPath}.components.{role}", layer, context);
                }
            }
        }

        ReadNamedObjects(source, "materials", jsonPath, layer.Materials, context);
        ReadNamedObjects(source, "motion", jsonPath, layer.Motion, context);
        ReadLayouts(source, jsonPath, layer, context);
    }

    private static void Flatten(JsonObject source, string prefix, string jsonPath, ThemeLayer layer, ParseContext context, int depth)
    {
        if (depth > MaxDepth)
        {
            context.Error(ThemeDiagnosticCodes.LimitExceeded, $"Values are nested more than {MaxDepth} levels deep.", jsonPath);
            return;
        }

        foreach (var (name, node) in source)
        {
            if (node is null)
            {
                continue;
            }

            string path = prefix + name;
            string childJsonPath = $"{jsonPath}.{name}";
            bool isRef = node is JsonObject { Count: 1 } single && single.ContainsKey("ref");
            if (node is JsonObject child && !isRef)
            {
                Flatten(child, path + ".", childJsonPath, layer, context, depth + 1);
            }
            else
            {
                layer.Tokens[path] = new ThemeRawEntry(node.DeepClone(), childJsonPath);
            }
        }
    }

    private static void ReadComponent(string role, JsonObject component, string jsonPath, ThemeLayer layer, ParseContext context)
    {
        if (role.Contains(':'))
        {
            context.Error(ThemeDiagnosticCodes.InvalidValue, $"Component role '{role}' may not contain ':'.", jsonPath);
            return;
        }

        foreach (var (property, node) in component)
        {
            if (node is null)
            {
                continue;
            }

            if (property == "states" && node is JsonObject states)
            {
                foreach (var (state, stateNode) in states)
                {
                    if (stateNode is JsonObject stateObject)
                    {
                        foreach (var (stateProperty, value) in stateObject)
                        {
                            if (value is not null)
                            {
                                layer.Tokens[ThemeTokenPaths.Component(role, state, stateProperty)] = new ThemeRawEntry(value.DeepClone(), $"{jsonPath}.states.{state}.{stateProperty}");
                            }
                        }
                    }
                }

                continue;
            }

            layer.Tokens[ThemeTokenPaths.Component(role, "normal", property)] = new ThemeRawEntry(node.DeepClone(), $"{jsonPath}.{property}");
        }
    }

    private static void ReadNamedObjects(JsonObject source, string section, string jsonPath, Dictionary<string, JsonObject> target, ParseContext context)
    {
        if (source[section] is not JsonObject sectionObject)
        {
            return;
        }

        foreach (var (name, node) in sectionObject)
        {
            if (node is JsonObject item)
            {
                target[name] = (JsonObject)item.DeepClone();
            }
            else
            {
                context.Error(ThemeDiagnosticCodes.InvalidValue, $"'{name}' must be an object.", $"{jsonPath}.{section}.{name}");
            }
        }
    }

    private static void ReadLayouts(JsonObject source, string jsonPath, ThemeLayer layer, ParseContext context)
    {
        if (source["layouts"] is not JsonObject layouts)
        {
            return;
        }

        foreach (var (screen, node) in layouts)
        {
            string layoutJsonPath = $"{jsonPath}.layouts.{screen}";
            JsonObject? tree = node as JsonObject;

            if (tree is null && node is JsonValue value && value.TryGetValue(out string? file) && file is not null)
            {
                if (!ThemePackagePaths.TryNormalize(file, out string normalized))
                {
                    context.Error(ThemeDiagnosticCodes.UnsafePackage, $"'{file}' is not a path inside the theme package.", layoutJsonPath);
                    continue;
                }

                string? text = context.ReadPackageFile?.Invoke(normalized);
                if (text is null)
                {
                    context.Error(ThemeDiagnosticCodes.InvalidAsset, $"The layout file '{normalized}' is missing from the package.", layoutJsonPath);
                    continue;
                }

                try
                {
                    tree = JsonNode.Parse(text, documentOptions: DocumentOptions) as JsonObject;
                }
                catch (JsonException ex)
                {
                    context.Error(ThemeDiagnosticCodes.InvalidJson, $"The layout file '{normalized}' is not valid JSON: {ex.Message}", layoutJsonPath);
                    continue;
                }
            }

            if (tree is null)
            {
                context.Error(ThemeDiagnosticCodes.InvalidLayout, "A layout must be an object or the path of a JSON file in the package.", layoutJsonPath);
                continue;
            }

            layer.Layouts[screen] = (JsonObject)tree.DeepClone();
        }
    }

    private static string? ReadString(JsonObject source, string name) =>
        source.TryGetPropertyValue(name, out var node) && node is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    private static string NormalizeMode(string? mode, string variantId)
    {
        if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase))
        {
            return "Light";
        }

        if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase))
        {
            return "Dark";
        }

        return variantId.Contains("light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";
    }

    private static ThemeVariantKind ReadKind(string? kind, string variantId, string mode)
    {
        string probe = (kind ?? variantId).Replace("-", string.Empty).Replace("_", string.Empty);
        if (probe.Contains("oled", StringComparison.OrdinalIgnoreCase) || probe.Contains("trueblack", StringComparison.OrdinalIgnoreCase))
        {
            return ThemeVariantKind.Oled;
        }

        if (probe.Contains("contrast", StringComparison.OrdinalIgnoreCase))
        {
            return ThemeVariantKind.HighContrast;
        }

        return mode == "Light" ? ThemeVariantKind.Light : ThemeVariantKind.Dark;
    }

    private static string DefaultVariantName(string id) => id.Length == 0 ? id : char.ToUpperInvariant(id[0]) + id[1..].Replace('_', ' ').Replace('-', ' ');

    private sealed class ParseContext
    {
        private readonly List<ThemeDiagnostic> _diagnostics;
        private readonly string _themeId;

        public ParseContext(string themeId, List<ThemeDiagnostic> diagnostics, Func<string, string?>? readPackageFile)
        {
            _themeId = themeId;
            _diagnostics = diagnostics;
            ReadPackageFile = readPackageFile;
        }

        public Func<string, string?>? ReadPackageFile { get; }

        public void Error(string code, string message, string? path) =>
            _diagnostics.Add(new ThemeDiagnostic(ThemeDiagnosticSeverity.Error, code, message, path, ThemeId: _themeId));
    }
}

public static class ThemePackagePaths
{
    public static bool TryNormalize(string? path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string candidate = path.Trim().Replace('\\', '/');
        if (candidate.StartsWith('/') || candidate.Contains(':') || candidate.Contains('\0'))
        {
            return false;
        }

        string[] segments = candidate.Split('/');
        if (segments.Any(s => s.Length == 0 || s == "." || s == ".." || s.EndsWith(' ') || s.EndsWith('.')))
        {
            return false;
        }

        normalized = string.Join('/', segments);
        return true;
    }
}
