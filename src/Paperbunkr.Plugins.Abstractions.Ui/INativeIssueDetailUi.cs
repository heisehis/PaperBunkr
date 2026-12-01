using Avalonia.Controls;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Abstractions.Ui;

public interface INativeIssueDetailUi
{
    Control? CreateIssueDetailView(INativePluginUiEnvironment environment, Issue issue);
}

public interface INativeInsightsWidget
{
    Control? CreateInsightsView(INativePluginUiEnvironment environment);
}
