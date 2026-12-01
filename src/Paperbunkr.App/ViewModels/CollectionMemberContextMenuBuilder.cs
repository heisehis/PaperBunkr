using FluentIcons.Common;
using System.Collections.Generic;
using Paperbunkr.App.ContextMenus;

namespace Paperbunkr.App.ViewModels;

public sealed class CollectionMemberContextMenuBuilder
{
    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        CollectionMemberRowViewModel row => new[]
        {
            ContextMenuEntry.Item("Remove from Collection", row.RemoveCommand, icon: Symbol.Dismiss),
        },
        _ => null,
    };
}
