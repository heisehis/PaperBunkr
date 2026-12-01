using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.Plugins;

public sealed class PluginScanAlertService
{
    private readonly PluginHostService _pluginHost;
    private readonly IActivityService _activityService;
    private readonly Dictionary<string, int> _lastKnownGroupCounts = new();

    public PluginScanAlertService(PluginHostService pluginHost, IActivityService activityService)
    {
        _pluginHost = pluginHost;
        _activityService = activityService;
    }

    public async Task CheckForNewGroupsAsync()
    {
        foreach (var command in _pluginHost.Engine.GetCommands(PluginHooks.CreateBookList))
        {
            if (command.Environment is null)
            {
                continue;
            }

            var result = await _pluginHost.RunCommandAsync(command, new CreateBookListHookGlobals { Environment = command.Environment }).ConfigureAwait(false);
            if (!result.Success || result.ReturnValue is not IEnumerable<PluginBookGroup> groups)
            {
                continue;
            }

            string key = $"{command.PluginKey}:{command.Key}";
            int count = groups.Count();
            int last = _lastKnownGroupCounts.GetValueOrDefault(key);

            if (count > last)
            {
                string dedupeKey = $"plugin-grouped:{key}";

                var existing = _activityService.Alerts.FirstOrDefault(a => a.DedupeKey == dedupeKey);
                if (existing is not null)
                {
                    _activityService.DismissAlert(existing.Id);
                }

                _activityService.RaiseAlert(new ActivityAlert
                {
                    Severity = ActivityAlertSeverity.Info,
                    Title = $"{count} possible duplicate{(count == 1 ? "" : "s")} found",
                    Detail = command.Name,
                    ActionLabel = "Review",
                    ActionLink = new ActivityLink(ActivityLinkKind.PluginGroupedReview, $"{command.PluginKey}|{command.Key}"),
                    DedupeKey = dedupeKey,
                });
            }

            _lastKnownGroupCounts[key] = count;
        }
    }
}
