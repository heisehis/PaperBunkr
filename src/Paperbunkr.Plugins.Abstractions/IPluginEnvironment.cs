using Paperbunkr.Plugins.Automation;
using Paperbunkr.Plugins.Theme;

namespace Paperbunkr.Plugins;

public interface IPluginEnvironment : IPluginConfig, ICloneable
{
    IPluginHostWindow MainWindow { get; }

    IApplication App { get; }

    IOpenBooksManager OpenBooks { get; }

    IBrowser Browser { get; }

    IComicDisplay ComicDisplay { get; }

    IMetadataGraph Metadata { get; }

    IRulesEngine Rules { get; }

    IMetadataWriter Writer { get; }

    IPluginActivity Activity { get; }

    IPluginLogger Log { get; }

    string CommandPath { get; set; }

    string PluginKey { get; set; }

    IThemePlugin ThemePlugin { get; }

    IPluginFields Fields => UnavailablePluginFields.Instance;

    IPluginProviders Providers => UnavailablePluginProviders.Instance;

    IPluginHttp Http => UnavailablePluginHttp.Instance;

    string Localize(string resourceKey, string elementKey, string text);
}
