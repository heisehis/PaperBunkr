using Avalonia.Controls;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.Plugins.Abstractions.Ui;

public interface INativeSeriesDetailUi
{
    Control? CreateSeriesDetailView(INativePluginUiEnvironment environment, Series series);
}
