using System.Collections.Generic;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed class TagPillContextMenuBuilder
{
    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        TagPillViewModel { EntityKind: not null } entity => EntityMenu(entity),
        TagPillViewModel { CanReweight: true } pill => new[]
        {
            Weight(pill, IssueTagWeight.Incidental, "Incidental"),
            Weight(pill, IssueTagWeight.Recurrent, "Recurrent"),
            Weight(pill, IssueTagWeight.Defining, "Defining"),
            Weight(pill, IssueTagWeight.Core, "Core"),
        },
        _ => null,
    };

    private static IReadOnlyList<ContextMenuEntry> EntityMenu(TagPillViewModel pill)
    {
        var entries = new List<ContextMenuEntry> { ContextMenuEntry.Item($"Open {pill.Value}", pill.SearchCommand) };
        if (pill.CanSearchLibrary) entries.Add(ContextMenuEntry.Item("Search library", pill.SearchInLibraryCommand));
        if (pill.CanReweight)
        {
            entries.Add(ContextMenuEntry.Separator);
            entries.AddRange(new[] { Weight(pill, IssueTagWeight.Incidental, "Incidental"), Weight(pill, IssueTagWeight.Recurrent, "Recurrent"),
                Weight(pill, IssueTagWeight.Defining, "Defining"), Weight(pill, IssueTagWeight.Core, "Core") });
        }
        return entries;
    }

    private static ContextMenuEntry Weight(TagPillViewModel pill, IssueTagWeight weight, string header) =>
        ContextMenuEntry.Item(header, pill.SetWeightCommand, weight, isChecked: pill.Weight == weight);
}
