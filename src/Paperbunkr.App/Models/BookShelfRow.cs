using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Models;

public sealed partial class BookShelfRow : ObservableObject
{
    public BookShelfRow(BookShelf shelf) => Shelf = shelf;

    public BookShelf Shelf { get; }

    public string Name => Shelf.Name;

    [ObservableProperty]
    private bool _isActive;
}
