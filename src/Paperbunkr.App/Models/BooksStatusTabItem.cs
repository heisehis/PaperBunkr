using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class BooksStatusTabItem : ObservableObject
{
    public BooksStatusTabItem(BooksStatusTab tab, string label)
    {
        Tab = tab;
        Label = label;
    }

    public BooksStatusTab Tab { get; }

    public string Label { get; }

    [ObservableProperty]
    private int _count;

    [ObservableProperty]
    private bool _isActive;
}
