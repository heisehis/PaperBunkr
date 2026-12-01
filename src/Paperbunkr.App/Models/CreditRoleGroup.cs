using System.Collections.ObjectModel;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Models;

public sealed class CreditRoleGroup
{
    public CreditRoleGroup(string label, ObservableCollection<TagPillViewModel> chips)
    {
        Label = label;
        Chips = chips;
    }

    public string Label { get; }

    public ObservableCollection<TagPillViewModel> Chips { get; }
}
