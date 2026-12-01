using System.Collections.Generic;

namespace Paperbunkr.App.ContextMenus;

public interface IContextMenuProvider
{
    IReadOnlyList<ContextMenuEntry>? BuildContextMenu(object? target);
}
