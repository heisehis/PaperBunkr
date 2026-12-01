using System.Text.Json;

namespace Paperbunkr.Data.Metadata.ScanCredits;

public sealed record ScanCreditSettings(IReadOnlyList<string> Scanners, IReadOnlyList<string> Ignored)
{
    public static ScanCreditSettings Empty { get; } = new(Array.Empty<string>(), Array.Empty<string>());

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public static string DefaultPath() =>
        Path.Combine(Path.GetDirectoryName(PaperbunkrDbContext.DatabasePathOverride ?? PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".", "scan-credits.json");

    public static ScanCreditSettings Load(string? path = null)
    {
        path ??= DefaultPath();
        try
        {
            if (!File.Exists(path))
            {
                return Empty;
            }

            var read = JsonSerializer.Deserialize<ScanCreditSettings>(File.ReadAllText(path), JsonOptions);
            return read is null ? Empty : new ScanCreditSettings(Clean(read.Scanners), Clean(read.Ignored));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return Empty;
        }
    }

    public static void Save(ScanCreditSettings settings, string? path = null)
    {
        path ??= DefaultPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var clean = new ScanCreditSettings(Clean(settings.Scanners), Clean(settings.Ignored));
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(clean, JsonOptions));
        File.Move(temp, path, overwrite: true);
    }

    private static IReadOnlyList<string> Clean(IReadOnlyList<string>? entries) =>
        (entries ?? Array.Empty<string>()).Select(e => e?.Trim() ?? string.Empty).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
