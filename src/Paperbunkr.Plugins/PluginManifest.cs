using System.Xml.Serialization;

namespace Paperbunkr.Plugins;

[XmlRoot("Plugin")]
public sealed class PluginManifest
{
    [XmlAttribute("key")]
    public string Key { get; set; } = string.Empty;

    [XmlAttribute("name")]
    public string Name { get; set; } = string.Empty;

    [XmlAttribute("tier")]
    public string Tier { get; set; } = "Script";

    [XmlAttribute("assembly")]
    public string? Assembly { get; set; }

    [XmlAttribute("requiresApi")]
    public string? RequiresApi { get; set; }

    [XmlElement("Command")]
    public List<CommandManifestEntry> Commands { get; set; } = new();

    [XmlArray("Settings")]
    [XmlArrayItem("Setting")]
    public List<SettingManifestEntry>? Settings { get; set; }

    [XmlArray("Fields")]
    [XmlArrayItem("Field")]
    public List<FieldManifestEntry>? Fields { get; set; }

    [XmlArray("Network")]
    [XmlArrayItem("Host")]
    public List<NetworkHostManifestEntry>? Network { get; set; }
}

public sealed class FieldManifestEntry
{
    [XmlAttribute("key")]
    public string? Key { get; set; }

    [XmlAttribute("label")]
    public string? Label { get; set; }

    [XmlAttribute("type")]
    public string? Type { get; set; }
}

public sealed class NetworkHostManifestEntry
{
    [XmlAttribute("name")]
    public string? Name { get; set; }
}

public sealed class SettingManifestEntry
{
    [XmlAttribute("key")]
    public string? Key { get; set; }

    [XmlAttribute("label")]
    public string? Label { get; set; }

    [XmlAttribute("type")]
    public string? Type { get; set; }

    [XmlAttribute("default")]
    public string? Default { get; set; }

    [XmlAttribute("description")]
    public string? Description { get; set; }

    [XmlAttribute("min")]
    public string? Min { get; set; }

    [XmlAttribute("max")]
    public string? Max { get; set; }

    [XmlAttribute("locked")]
    public string? Locked { get; set; }

    [XmlElement("Choice")]
    public List<ChoiceManifestEntry> Choices { get; set; } = new();
}

public sealed class ChoiceManifestEntry
{
    [XmlAttribute("value")]
    public string? Value { get; set; }

    [XmlAttribute("label")]
    public string? Label { get; set; }
}

public sealed class CommandManifestEntry
{
    [XmlAttribute("hook")]
    public string Hook { get; set; } = string.Empty;

    [XmlAttribute("key")]
    public string Key { get; set; } = string.Empty;

    [XmlAttribute("name")]
    public string Name { get; set; } = string.Empty;

    [XmlAttribute("description")]
    public string? Description { get; set; }

    [XmlAttribute("image")]
    public string? Image { get; set; }

    [XmlAttribute("enabled")]
    public bool Enabled { get; set; } = true;

    [XmlAttribute("shortcut")]
    public string? Shortcut { get; set; }

    [XmlAttribute("menus")]
    public string? Menus { get; set; }

    [XmlAttribute("toolbar")]
    public bool Toolbar { get; set; }

    [XmlAttribute("confirmWrites")]
    public bool ConfirmWrites { get; set; }

    [XmlAttribute("script")]
    public string Script { get; set; } = string.Empty;

    [XmlAttribute("method")]
    public string? Method { get; set; }
}
