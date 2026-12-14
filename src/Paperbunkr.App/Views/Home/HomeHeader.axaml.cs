using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views.Home;

public partial class HomeHeader : UserControl
{
    private const double ShedSublineBelow = 1000;
    private const double ShedLabelBelow = 1180;

    public HomeHeader()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Fit(e.NewSize.Width);
    }

    private void Fit(double width)
    {
        SublineText.IsVisible = width >= ShedSublineBelow;
        CustomizeLabel.IsVisible = width >= ShedLabelBelow;
        SearchBox.Width = width >= ShedSublineBelow ? 260 : 180;
    }
}
