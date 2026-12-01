using System;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.App.Plugins;

internal sealed class PluginActivityAdapter : IPluginActivity
{
    private readonly IActivityService _activity;
    private readonly string _pluginKey;
    private readonly string _pluginName;

    public PluginActivityAdapter(IActivityService activity, string pluginKey, string pluginName)
    {
        _activity = activity;
        _pluginKey = pluginKey;
        _pluginName = string.IsNullOrWhiteSpace(pluginName) ? pluginKey : pluginName;
    }

    public IPluginActivityHandle StartJob(string title, bool cancellable = true)
    {
        IActivityJobHandle handle = _activity.StartJob(
            ActivityJobKind.Plugin,
            Prefixed(title),
            cancellable,
            ActivityTrigger.Plugin,
            ActivityToastPolicy.FailuresOnly);
        return new PluginActivityHandleAdapter(handle);
    }

    public void RaiseAlert(PluginAlertSeverity severity, string title, string? detail = null, string? dedupeKey = null)
    {
        _activity.RaiseAlert(new ActivityAlert
        {
            Severity = severity switch
            {
                PluginAlertSeverity.Warning => ActivityAlertSeverity.Warning,
                PluginAlertSeverity.Error => ActivityAlertSeverity.Error,
                _ => ActivityAlertSeverity.Info,
            },
            Title = Prefixed(title),
            Detail = detail,
            DedupeKey = string.IsNullOrEmpty(dedupeKey)
                ? Guid.NewGuid().ToString()
                : $"plugin:{_pluginKey}:{dedupeKey}",
        });
    }

    private string Prefixed(string title) => string.IsNullOrWhiteSpace(title) ? _pluginName : $"{_pluginName}: {title}";
}
