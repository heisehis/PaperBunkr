using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Models;

public sealed partial class BookShelfRow : ObservableObject
{
    public BookShelfRow(BookShelf shelf) => Shelf = shelf;

    public BookShelf Shelf { get; }

    public string Name => Shelf.Name;

    public int Count { get; init; }

    public IReadOnlyList<BookCardSample> Fan { get; init; } = [];

    public bool HasFan => Fan.Count > 0;

    [ObservableProperty]
    private bool _isActive;
}
