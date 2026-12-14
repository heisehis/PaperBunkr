using Avalonia.Controls;
using Avalonia.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Reader;

public partial class ReaderAllPages : UserControl
{
    public ReaderAllPages()
    {
        InitializeComponent();
        Scrim.PointerPressed += OnScrimPressed;
    }

    internal void FocusClose() => CloseButton.Focus(NavigationMethod.Tab);

    private void OnScrimPressed(object? sender, PointerPressedEventArgs e)
    {
        (DataContext as ReaderScreenViewModel)?.CloseAllPagesCommand.Execute(null);
        e.Handled = true;
    }
}
