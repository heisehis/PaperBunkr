using FluentIcons.Common;
using System.Collections.Generic;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class EventsCardContextMenuBuilder
{
    private readonly MainViewModel _vm;

    public EventsCardContextMenuBuilder(MainViewModel vm) => _vm = vm;

    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        StoryEventSummary row => BuildEventMenu(row),
        ContinuitySummary row => BuildContinuityMenu(row),
        _ => null,
    };

    private IReadOnlyList<ContextMenuEntry> BuildEventMenu(StoryEventSummary row)
    {
        var entries = new List<ContextMenuEntry>
        {
            ContextMenuEntry.Item("Open", _vm.Events.SelectEventCommand, row, Symbol.Open),
            ContextMenuEntry.Item("Edit details", _vm.EditEventFromContextMenuCommand, row, Symbol.Edit),
            ContextMenuEntry.Item("Smart fill / compare sources", new CommunityToolkit.Mvvm.Input.RelayCommand(() => _vm.Events.SmartFill.Open(row.Id)), icon: Symbol.ArrowClockwise),
            ContextMenuEntry.Item("Smart fill selected events…", _vm.Events.SmartFill.OpenBatchCommand, icon: Symbol.ArrowClockwise),
        };

        entries.Add(ContextMenuEntry.Separator);
        entries.Add(ContextMenuEntry.Item(row.DeleteConfirm.Label, row.DeleteConfirm.TriggerCommand, isDanger: true));
        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> BuildContinuityMenu(ContinuitySummary row)
    {
        var entries = new List<ContextMenuEntry>
        {
            ContextMenuEntry.Item("Open", _vm.Events.SelectContinuityCommand, row, Symbol.Open),
            ContextMenuEntry.Item("Edit details", _vm.EditContinuityFromContextMenuCommand, row, Symbol.Edit),
        };

        if (row.DeleteConfirm is { } deleteConfirm)
        {
            entries.Add(ContextMenuEntry.Separator);
            entries.Add(ContextMenuEntry.Item(deleteConfirm.Label, deleteConfirm.TriggerCommand, isDanger: true));
        }

        return entries;
    }
}
