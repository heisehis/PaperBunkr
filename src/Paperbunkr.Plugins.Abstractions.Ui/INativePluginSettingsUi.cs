using Avalonia.Controls;
using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.Plugins.Abstractions.Ui;

public interface INativePluginSettingsUi
{
    Control? CreateSettingsView(INativePluginUiEnvironment environment);
}
