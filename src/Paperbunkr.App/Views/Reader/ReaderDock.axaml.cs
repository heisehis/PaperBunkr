using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views.Reader;

public partial class ReaderDock : UserControl
{
    public static readonly StyledProperty<string?> PartLabelProperty =
        AvaloniaProperty.Register<ReaderDock, string?>(nameof(PartLabel));

    public ReaderDock() => InitializeComponent();

    public string? PartLabel
    {
        get => GetValue(PartLabelProperty);
        set => SetValue(PartLabelProperty, value);
    }
}
