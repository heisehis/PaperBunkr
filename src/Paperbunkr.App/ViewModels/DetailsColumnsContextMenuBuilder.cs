using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class DetailsColumnsContextMenuBuilder : IContextMenuProvider
{
    private readonly IReadOnlyList<DetailsColumn> _columns;

    public DetailsColumnsContextMenuBuilder(IReadOnlyList<DetailsColumn> columns) => _columns = columns;

    public IReadOnlyList<ContextMenuEntry>? BuildContextMenu(object? target) =>
        _columns.Select(column => ContextMenuEntry.Item(column.DisplayName, column.ToggleVisibleCommand, isChecked: column.IsVisible)).ToList();
}
