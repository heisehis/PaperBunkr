namespace Paperbunkr.Plugins;

public interface IPluginConfig
{
    IEnumerable<string> LibraryPaths { get; }

    string? GetSetting(string key);

    void SetSetting(string key, string value);
}
