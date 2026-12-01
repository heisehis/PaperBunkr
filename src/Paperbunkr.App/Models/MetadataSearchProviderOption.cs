using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Models;

public sealed record MetadataSearchProviderOption(string Label, ExternalMetadataProvider? BuiltIn, Command? PluginCommand, Paperbunkr.App.Plugins.PluginMetadataProvider? PluginProvider = null)
{
    public bool IsPlugin => PluginCommand is not null || PluginProvider is not null;

    public static MetadataSearchProviderOption For(Paperbunkr.App.Plugins.PluginMetadataProvider provider) => new($"{provider.DisplayName} (plugin)", null, null, provider);

    public string? BrandMarkValue => BuiltIn?.ToString();

    public static MetadataSearchProviderOption For(ExternalMetadataProvider provider) => new(provider.ToString(), provider, null);

    public static MetadataSearchProviderOption For(Command command) => new(command.Name, null, command);
}
