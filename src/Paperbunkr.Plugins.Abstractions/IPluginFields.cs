using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins;

public interface IPluginFields
{
    bool Set(Issue issue, string field, string? value);

    string? Get(Issue issue, string field);

    int Clear(string field);
}

public sealed class UnavailablePluginFields : IPluginFields
{
    public static UnavailablePluginFields Instance { get; } = new();

    public bool Set(Issue issue, string field, string? value) => false;

    public string? Get(Issue issue, string field) => null;

    public int Clear(string field) => 0;
}
