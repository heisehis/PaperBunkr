using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.Plugins;

public enum PluginAlertSeverity
{
    Info,
    Warning,
    Error,
}

public interface IPluginActivity
{
    IPluginActivityHandle StartJob(string title, bool cancellable = true);

    void RaiseAlert(PluginAlertSeverity severity, string title, string? detail = null, string? dedupeKey = null);
}
