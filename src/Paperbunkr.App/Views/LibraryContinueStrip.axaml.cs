using Avalonia.Controls;
using Avalonia.Interactivity;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class LibraryContinueStrip : UserControl
{
    public LibraryContinueStrip() => InitializeComponent();

    private void OnCardGotFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SeriesCardSample card } && DataContext is LibraryScreenViewModel vm)
        {
            vm.PreviewContinueCard(card);
        }
    }
}
