using System.Globalization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins;

public sealed record PluginFieldDefinition(string PluginKey, string Key, string Label, SmartListDataType Type)
{
    public string StorageName => PluginFieldSchema.StorageName(PluginKey, Key);
}

public sealed class PluginFieldSchema
{
    private readonly Dictionary<string, PluginFieldDefinition> _byKey;

    private PluginFieldSchema(IReadOnlyList<PluginFieldDefinition> fields)
    {
        Fields = fields;
        _byKey = fields.ToDictionary(f => f.Key, StringComparer.Ordinal);
    }

    public IReadOnlyList<PluginFieldDefinition> Fields { get; }

    public PluginFieldDefinition? Find(string key) => _byKey.GetValueOrDefault(key);

    public static string StorageName(string pluginKey, string fieldKey) => $"{pluginKey}.{fieldKey}";

    public static PluginFieldSchema? Parse(string pluginKey, PluginManifest manifest, out string? error)
    {
        error = null;
        if (manifest.Fields is not { Count: > 0 } entries)
        {
            return null;
        }

        var fields = new List<PluginFieldDefinition>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (FieldManifestEntry entry in entries)
        {
            string key = entry.Key?.Trim() ?? string.Empty;
            if (key.Length == 0)
            {
                error = "a <Field> has no key";
                return null;
            }

            if (!seen.Add(key))
            {
                error = $"field '{key}' is declared more than once";
                return null;
            }

            SmartListDataType? type = entry.Type?.Trim().ToLowerInvariant() switch
            {
                "number" => SmartListDataType.Number,
                "text" => SmartListDataType.Text,
                "date" => SmartListDataType.Date,
                "toggle" => SmartListDataType.Toggle,
                _ => null,
            };
            if (type is null)
            {
                error = $"field '{key}': unknown type '{entry.Type}' (expected number, text, date or toggle)";
                return null;
            }

            string label = string.IsNullOrWhiteSpace(entry.Label) ? key : entry.Label!.Trim();
            fields.Add(new PluginFieldDefinition(pluginKey, key, label, type.Value));
        }

        return new PluginFieldSchema(fields);
    }

    public static string? Normalize(SmartListDataType type, string value)
    {
        string trimmed = value.Trim();
        return type switch
        {
            SmartListDataType.Number => decimal.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal n)
                ? n.ToString("0.##########", CultureInfo.InvariantCulture)
                : null,
            SmartListDataType.Date => DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime d)
                ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : null,
            SmartListDataType.Toggle => bool.TryParse(trimmed, out bool b) ? (b ? "true" : "false") : null,
            _ => value,
        };
    }
}
