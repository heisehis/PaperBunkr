using System.Collections.Generic;
using System.Linq;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class DetailIssueContextMenuBuilder
{
    private readonly DetailTabsViewModel _vm;

    public DetailIssueContextMenuBuilder(DetailTabsViewModel vm) => _vm = vm;

    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        IssueCardSample issue => ContextMenuEntry.Compact(new ContextMenuEntry?[]
        {
            ContextMenuEntry.Item("Edit Properties", _vm.EditIssuePropertiesCommand, issue, Symbol.Info),
            ContextMenuEntry.Item("Open in Reader", _vm.OpenIssueInReaderCommand, issue, Symbol.Open),
            _vm.CanScrapeIssues
                ? ContextMenuEntry.Item("Scrape…", _vm.ScrapeIssueCommand, issue, Symbol.ArrowDownload)
                : null,
            ContextMenuEntry.Item("Show in Explorer", _vm.RevealIssueCommand, issue, Symbol.FolderOpen, isEnabled: issue.HasFile),
            ContextMenuEntry.Separator,
            ContextMenuEntry.Item("Mark as Read", _vm.MarkIssueReadCommand, issue, Symbol.CheckmarkCircle),
            ContextMenuEntry.Item("Mark as Unread", _vm.MarkIssueUnreadCommand, issue, Symbol.Circle),
            ContextMenuEntry.Item("Quick Rate…", _vm.QuickRateCommand, issue, Symbol.Star),
            ContextMenuEntry.Separator,
            ContextMenuEntry.Item("Set Cover…", _vm.ChangeIssueCoverCommand, issue, Symbol.Image),
            ContextMenuEntry.Item("Reset Cover", _vm.ResetIssueCoverCommand, issue, Symbol.ArrowUndo),
            ContextMenuEntry.Separator,
            ContextMenuEntry.SubMenu(
                "Plugins",
                LibraryPluginChildren(issue),
                Symbol.Apps,
                isVisible: _vm.LibraryPluginCommands.Any(c => c.ShowsInMenu(Paperbunkr.Plugins.Command.MenuNames.Detail))),
        }),
        _ => null,
    };

    private IEnumerable<ContextMenuEntry?> LibraryPluginChildren(IssueCardSample issue) =>
        _vm.LibraryPluginCommands.Where(c => c.ShowsInMenu(Paperbunkr.Plugins.Command.MenuNames.Detail))
            .Select(c => ContextMenuEntry.Item(c.Name, _vm.RunLibraryPluginCommand, (issue, c)));
}
