using System.Text.Json;

namespace Paperbunkr.Sharing;

public enum ShareMode
{
    None,
    All,
    Selected,
}

public sealed class ShareScope
{
    public ShareMode Mode { get; set; } = ShareMode.None;

    public List<int> ReadingListIds { get; set; } = new();

    public List<int> CollectionIds { get; set; } = new();

    public List<int> SmartListIds { get; set; } = new();
}

public sealed class ShareSettings
{
    public bool Enabled { get; set; }

    public int Port { get; set; } = 7614;

    public string DisplayName { get; set; } = Environment.MachineName;

    public string InstanceId { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public ShareScope Scope { get; set; } = new();
}

public sealed class ShareSettingsStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _path;

    public ShareSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
    }

    public ShareSettings Load()
    {
        ShareSettings? settings = null;
        try
        {
            if (File.Exists(_path))
            {
                settings = JsonSerializer.Deserialize<ShareSettings>(File.ReadAllText(_path), Json);
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            settings = null;
        }

        bool created = settings is null;
        settings ??= new ShareSettings();
        settings.Scope ??= new ShareScope();

        if (string.IsNullOrWhiteSpace(settings.InstanceId))
        {
            settings.InstanceId = Guid.NewGuid().ToString("D");
            created = true;
        }

        if (created)
        {
            Save(settings);
        }

        return settings;
    }

    public void Save(ShareSettings settings)
    {
        string? directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Json));
        File.Move(temp, _path, overwrite: true);
    }
}
