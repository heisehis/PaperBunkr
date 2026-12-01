using Avalonia.Controls;
using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Views;

/// <summary>The library grid. Its only code: tell the view model how wide the grid is, so it can choose the column count.</summary>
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
