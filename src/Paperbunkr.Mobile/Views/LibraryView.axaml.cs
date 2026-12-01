using Avalonia.Controls;
using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Views;

public partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
        RowsList.SizeChanged += (_, e) => UpdateColumns(e.NewSize.Width);
        DataContextChanged += (_, _) => UpdateColumns(RowsList.Bounds.Width);
    }

    private void UpdateColumns(double width)
    {
        if (DataContext is LibraryViewModel vm && width > 0)
            vm.SetAvailableWidth(width);
    }
}
