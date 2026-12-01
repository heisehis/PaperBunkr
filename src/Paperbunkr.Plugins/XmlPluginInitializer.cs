using System.Xml.Serialization;

namespace Paperbunkr.Plugins;

public static class XmlPluginInitializer
{
    private static readonly XmlSerializer Serializer = new(typeof(PluginManifest));

    public static PluginManifest? ReadManifest(string manifestFile)
    {
        try
        {
            using var stream = File.OpenRead(manifestFile);
            return Serializer.Deserialize(stream) as PluginManifest;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static IEnumerable<Command> GetCommands(string manifestFile)
    {
        try
        {
            using var stream = File.OpenRead(manifestFile);
            if (Serializer.Deserialize(stream) is not PluginManifest manifest)
            {
                return Array.Empty<Command>();
            }

            string pluginDir = Path.GetDirectoryName(manifestFile) ?? string.Empty;
            string pluginKey = string.IsNullOrWhiteSpace(manifest.Key)
                ? Path.GetFileName(pluginDir)
                : manifest.Key;
            return manifest.Commands
                .Select(entry => BuildCommand(entry, pluginKey, pluginDir))
                .Where(cmd => cmd is not null)
                .Cast<Command>()
                .ToList();
        }
        catch (Exception)
        {
            return Array.Empty<Command>();
        }
    }

    private static Command? BuildCommand(CommandManifestEntry entry, string pluginKey, string pluginDir)
    {
        switch (Path.GetExtension(entry.Script).ToLowerInvariant())
        {
            case ".csx":
                return new CSharpCommand
                {
                    PluginKey = pluginKey,
                    Hook = entry.Hook,
                    Key = entry.Key,
                    Name = entry.Name,
                    Description = entry.Description,
                    Shortcut = entry.Shortcut,
                    Image = entry.Image,
                    Enabled = entry.Enabled,
                    ConfirmWrites = entry.ConfirmWrites,
                    Menus = entry.Menus,
                    Toolbar = entry.Toolbar,
                    ScriptPath = Path.Combine(pluginDir, entry.Script),
                };
            case ".py":
                return new PythonCommand
                {
                    PluginKey = pluginKey,
                    Hook = entry.Hook,
                    Key = entry.Key,
                    Name = entry.Name,
                    Description = entry.Description,
                    Shortcut = entry.Shortcut,
                    Image = entry.Image,
                    Enabled = entry.Enabled,
                    ConfirmWrites = entry.ConfirmWrites,
                    Menus = entry.Menus,
                    Toolbar = entry.Toolbar,
                    ScriptPath = Path.Combine(pluginDir, entry.Script),
                    Method = entry.Method ?? string.Empty,
                };
            default:
                return null;
        }
    }
}
