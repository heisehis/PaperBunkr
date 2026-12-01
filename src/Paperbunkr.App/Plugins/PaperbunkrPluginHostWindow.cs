using Avalonia.Controls;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrPluginHostWindow : IPluginHostWindow
{
    public PaperbunkrPluginHostWindow(Window mainWindow) => Owner = mainWindow;

    public object Owner { get; }
}
