namespace Paperbunkr.Data.Entities;

public class PluginCommandState
{
    public int Id { get; set; }

    public string PluginKey { get; set; } = string.Empty;

    public string CommandKey { get; set; } = string.Empty;

    public bool Enabled { get; set; }
}
