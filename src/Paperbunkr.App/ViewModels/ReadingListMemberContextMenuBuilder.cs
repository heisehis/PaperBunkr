using System;
using System.Collections.Generic;
using System.Linq;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public sealed class ReadingListMemberContextMenuBuilder
{
    private readonly Func<IReadOnlyList<Command>> _pluginCommands;
    private readonly Func<Command, Issue, System.Threading.Tasks.Task> _runPlugin;

    private readonly Action<ReadingListItemRowViewModel>? _openDetails;

    public ReadingListMemberContextMenuBuilder(Func<IReadOnlyList<Command>>? pluginCommands = null, Func<Command, Issue, System.Threading.Tasks.Task>? runPlugin = null, Action<ReadingListItemRowViewModel>? openDetails = null)
    {
        _pluginCommands = pluginCommands ?? (() => PluginHostService.Current?.GetLibraryCommands()
            .Where(c => c.ShowsInMenu(Command.MenuNames.ReadingList)).ToList() ?? (IReadOnlyList<Command>)Array.Empty<Command>());
        _openDetails = openDetails;
        _runPlugin = runPlugin ?? ((command, issue) => PluginHostService.Current?.RunLibraryCommandAsync(command, new[] { issue }) ?? System.Threading.Tasks.Task.CompletedTask);
    }

    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        ReadingListItemRowViewModel row => BuildRowMenu(row),
        _ => null,
    };

    private IReadOnlyList<ContextMenuEntry> BuildRowMenu(ReadingListItemRowViewModel row)
    {
        var entries = BuildBaseRowMenu(row).ToList();
        int afterOpen = 1;
        if (_openDetails is { } details && row.IsOwned)
        {
            entries.Insert(afterOpen, ContextMenuEntry.Item("Open details", new CommunityToolkit.Mvvm.Input.RelayCommand(() => details(row)), icon: Symbol.Info));
        }

        if (row.IsPlaceholder)
        {
            entries.Insert(afterOpen, ContextMenuEntry.Item("Link a different comic", row.LinkCommand, icon: Symbol.Link));
            if (row.CanRequest)
            {
                entries.Insert(afterOpen + 1, ContextMenuEntry.Item("Request", row.RequestCommand, icon: Symbol.ArrowDownload));
            }
        }
        var commands = row.Item.Issue is null ? Array.Empty<Command>() : _pluginCommands();
        if (commands.Count > 0 && ContextMenuEntry.SubMenu("Plugins", commands.Select(c =>
                ContextMenuEntry.Item(c.Name, new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(() => _runPlugin(c, row.Item.Issue!)))), Symbol.PuzzlePiece) is { } plugins)
        {
            entries.Insert(entries.Count - 2, plugins);
        }

        return entries;
    }

    private static IReadOnlyList<ContextMenuEntry> BuildBaseRowMenu(ReadingListItemRowViewModel row) => new[]
    {
        ContextMenuEntry.Item("Open", row.OpenCommand, icon: Symbol.Play),
        ContextMenuEntry.Item(row.IsRead ? "Mark as Unread" : "Mark as Read", row.ToggleReadCommand, icon: Symbol.Checkmark),
        ContextMenuEntry.SubMenu("Set Role", RoleChildren(row))!,
        ContextMenuEntry.Item("Add a Note", row.BeginNoteCommand, icon: Symbol.Note),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Move Up", row.MoveUpCommand, icon: Symbol.ArrowUp),
        ContextMenuEntry.Item("Move Down", row.MoveDownCommand, icon: Symbol.ArrowDown),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Remove from List", row.RemoveCommand, isDanger: true),
    };

    private static IEnumerable<ContextMenuEntry?> RoleChildren(ReadingListItemRowViewModel row) =>
        ReadingListItemRowViewModel.RoleOptions.Select(option =>
            ContextMenuEntry.Item(option.Label, row.SetRoleCommand, option, isChecked: row.SelectedRole == option.Role));
}
