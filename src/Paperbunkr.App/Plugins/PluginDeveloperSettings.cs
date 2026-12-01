using System;
using System.IO;
using System.Text.Json;
using Paperbunkr.Data;

namespace Paperbunkr.App.Plugins;

public static class PluginDeveloperSettings
{
    internal static string FilePath { get; set; } = AppDataPaths.Combine("plugin-developer.json");

    public static bool LoadDeveloperMode()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return false;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
            return document.RootElement.TryGetProperty("developerMode", out JsonElement value) && value.ValueKind == JsonValueKind.True;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void SaveDeveloperMode(bool enabled)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new { developerMode = enabled }));
        }
        catch (Exception)
        {
        }
    }
}
