namespace Paperbunkr.Data.Entities;

public class PluginSettingState
{
    public int Id { get; set; }

    public string PluginKey { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
}
