using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Automation;
using Paperbunkr.Plugins.Theme;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrPluginEnvironment : IPluginEnvironment
{
    public required IPluginHostWindow MainWindow { get; init; }

    public required IApplication App { get; init; }

    public required IOpenBooksManager OpenBooks { get; init; }

    public required IBrowser Browser { get; init; }

    public required IComicDisplay ComicDisplay { get; init; }

    public required IMetadataGraph Metadata { get; init; }

    public required IRulesEngine Rules { get; init; }

    public required IMetadataWriter Writer { get; init; }

    public required IThemePlugin ThemePlugin { get; init; }

    public required IActivityService ActivityService { get; init; }

    public Func<string, string> ResolvePluginName { get; init; } = key => key;

    public IPluginActivity Activity => new PluginActivityAdapter(ActivityService, PluginKey, ResolvePluginName(PluginKey));

    public PluginLogFiles LogFiles { get; init; } = PluginLogFiles.Default;

    public IPluginLogger Log => new PluginLogger(LogFiles, PluginKey);

    public Func<string, PluginFieldSchema?> FieldSchemaFor { get; init; } = _ => null;

    public Func<string, IReadOnlyList<string>> NetworkHostsFor { get; init; } = _ => Array.Empty<string>();

    public PluginProviderRegistry ProviderRegistry { get; init; } = PluginProviderRegistry.Shared;

    public Func<Paperbunkr.Data.PaperbunkrDbContext> CreateContext { get; init; } = PaperbunkrDb.CreateContext;

    public IPluginFields Fields => new PluginFieldsAdapter(CreateContext, FieldSchemaFor(PluginKey), PluginKey, Log);

    public IPluginProviders Providers => ProviderRegistry.ForPlugin(PluginKey);

    public IPluginHttp Http => new PluginHttp(NetworkHostsFor(PluginKey), PluginKey, Log);

    public string CommandPath { get; set; } = string.Empty;

    public string PluginKey { get; set; } = string.Empty;

    public IEnumerable<string> LibraryPaths
    {
        get
        {
            using var context = PaperbunkrDb.CreateContext();
            return context.WatchedFolders.Select(f => f.Path).ToList();
        }
    }

    public PluginSettingsAccess SettingsAccess { get; init; } =
        new(PaperbunkrDb.CreateContext, _ => null, DpapiSecretProtector.Instance);

    public string? GetSetting(string key) => SettingsAccess.Get(PluginKey, key);

    public void SetSetting(string key, string value) => SettingsAccess.Set(PluginKey, key, value);

    public string Localize(string resourceKey, string elementKey, string text) => text;

    public object Clone() => (PaperbunkrPluginEnvironment)MemberwiseClone();
}
